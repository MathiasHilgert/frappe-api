import assert from "node:assert/strict";
import { after, before, test } from "node:test";
import sharp from "sharp";
import { simulate } from "../simulator.js";
import { openStore } from "./store.js";

const secret = "a-secret-of-the-tests";
let store, worker;

before(async () => {
  store = await openStore();
  worker = simulate({ secret, store: store.origin });
  await worker.ready;
});

after(async () => {
  store?.close();
  await worker?.dispose();
});

const picture = (width, height, format = "png", channels = 4) =>
  sharp({ create: { width, height, channels, background: { r: 200, g: 30, b: 30, alpha: 0.5 } } })
    .toFormat(format)
    .toBuffer();

async function send(name, changes = {}, headers = { Authorization: `Bearer ${secret}` }) {
  const response = await worker.dispatchFetch("http://worker/", {
    method: "POST",
    headers,
    body: JSON.stringify({
      source: store.at(name),
      maxBytes: 10_000_000,
      outputs: [
        { url: store.at(`${name}/512`), width: 512 },
        { url: store.at(`${name}/128`), width: 128 },
      ],
      inline: { width: 128 },
      ...changes,
    }),
  });
  return { status: response.status, body: response.headers.get("Content-Type") ? await response.json() : null };
}

for (const format of ["png", "jpeg", "webp"])
  test(`a ${format} is written in WebP in each size, and given back in PNG for a mail`, async () => {
    store.files.set(format, await picture(1200, 600, format));

    const { status, body } = await send(format);

    assert.equal(status, 200);
    assert.equal(body.status, "ready");
    for (const width of [512, 128]) {
      const { type, bytes } = store.written.get(`${format}/${width}`);
      const made = await sharp(bytes).metadata();
      assert.equal(type, "image/webp");
      assert.deepEqual([made.format, made.width, made.height], ["webp", width, width / 2]);
    }
    const inline = await sharp(Buffer.from(body.inline, "base64")).metadata();
    assert.deepEqual([inline.format, inline.width, inline.height], ["png", 128, 64]);
  });

test("a small one is not made bigger, and what was see-through still is", async () => {
  store.files.set("small", await picture(60, 40));

  await send("small");

  const made = await sharp(store.written.get("small/512").bytes).metadata();
  assert.deepEqual([made.width, made.height, made.hasAlpha], [60, 40, true]);
});

test("nothing that the file says of whoever made it is left", async () => {
  const told = await sharp(await picture(300, 300, "jpeg", 3))
    .jpeg()
    .withExif({ IFD0: { Artist: "Juana" }, IFD3: { GPSLatitude: "34/1 36/1 0/1" } })
    .toBuffer();
  assert.ok((await sharp(told).metadata()).exif);
  store.files.set("told", told);

  await send("told");

  assert.equal((await sharp(store.written.get("told/512").bytes).metadata()).exif, undefined);
});

test("one that was not asked for is not given back", async () => {
  store.files.set("plain", await picture(300, 300));

  const { body } = await send("plain", { inline: null });

  assert.deepEqual(body, { status: "ready", inline: null });
});

for (const [reason, name, file] of [
  ["missing", "nobody-uploaded-it", () => undefined],
  ["not_a_picture", "svg", () => Buffer.from('<svg xmlns="http://www.w3.org/2000/svg"><script>alert(1)</script></svg>')],
  ["not_a_picture", "svg-that-says-webp", () => Buffer.from("<svg a='WEBP' xmlns='http://www.w3.org/2000/svg'/>")],
  ["unreadable", "svg-inside-a-riff", () => Buffer.from("RIFF    WEBP<svg xmlns='http://www.w3.org/2000/svg'/>")],
  ["not_a_picture", "empty", () => Buffer.from(" ")],
  ["not_a_picture", "gif", () => picture(20, 20, "gif")],
  ["unreadable", "cut-short", async () => (await picture(1200, 600)).subarray(0, 900)],
  ["unreadable", "cut-short-jpeg", async () => (await picture(1200, 600, "jpeg", 3)).subarray(0, 200)],
  ["too_big", "wide", () => picture(8000, 8000, "png", 3)],
])
  test(`${name} is refused: ${reason}`, async () => {
    const bytes = await file();
    if (bytes) store.files.set(name, bytes);

    const { status, body } = await send(name);

    assert.deepEqual([status, body], [200, { status: "refused", reason }]);
    assert.equal(store.written.has(`${name}/512`), false);
  });

test("a file of more bytes than were allowed is refused", async () => {
  store.files.set("heavy", await picture(300, 300));

  assert.deepEqual((await send("heavy", { maxBytes: 100 })).body, { status: "refused", reason: "too_big" });
});

test("a store that does not answer, or does not keep, is tried again later", async () => {
  store.files.set("broken", 500);
  store.files.set("closed", await picture(300, 300));

  assert.equal((await send("broken")).status, 503);
  assert.equal((await send("closed")).status, 503);

  store.files.set("broken", await picture(300, 300));
  assert.equal((await send("broken")).body.status, "ready");
});

test("nobody without the secret is answered", async () => {
  store.files.set("private", await picture(300, 300));

  for (const headers of [{}, { Authorization: "Bearer another" }, { Authorization: secret }])
    assert.equal((await send("private", {}, headers)).status, 401);
  assert.equal(store.written.has("private/512"), false);
});

test("an address of anybody else is neither read nor written", async () => {
  store.files.set("ours", await picture(300, 300));
  const other = "http://127.0.0.1:1/file";

  assert.equal((await send("ours", { source: other })).status, 400);
  assert.equal((await send("ours", { outputs: [{ url: other, width: 128 }] })).status, 400);
  assert.equal((await send("ours", { outputs: [] })).status, 400);
  assert.equal((await send("ours", { outputs: [{ url: store.at("x"), width: 100_000 }] })).status, 400);
});
