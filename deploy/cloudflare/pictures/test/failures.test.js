import assert from "node:assert/strict";
import { timingSafeEqual } from "node:crypto";
import { after, before, test } from "node:test";
import sharp from "sharp";
import worker from "../src/index.js";
import { openStore } from "./store.js";

// The simulator answers 9523 to whatever it cannot read. What Cloudflare answers is on its page of troubleshooting:
// https://developers.cloudflare.com/images/transform-images/troubleshooting/
crypto.subtle.timingSafeEqual ??= (one, other) => timingSafeEqual(new Uint8Array(one), new Uint8Array(other));

let store;

before(async () => {
  store = await openStore();
  const background = { r: 200, g: 30, b: 30 };
  store.files.set("file", await sharp({ create: { width: 9, height: 9, channels: 3, background } }).png().toBuffer());
});

after(() => store.close());

const ask = (images) =>
  worker.fetch(
    new Request("http://worker/", {
      method: "POST",
      headers: { Authorization: "Bearer secret" },
      body: JSON.stringify({
        source: store.at("file"),
        maxBytes: 1000,
        outputs: [{ url: store.at("file/9"), width: 9 }],
      }),
    }),
    { SECRET: "secret", STORE: store.origin, IMAGES: images },
  );

for (const [code, status, reason] of [
  [9412, 200, "unreadable"],
  [9520, 200, "unreadable"],
  [9402, 200, "too_big"],
  [9413, 200, "too_big"],
  // The free pictures of the month are over, Cloudflare failed, or something nobody has seen.
  [9422, 503],
  [9523, 503],
  [undefined, 503],
])
  test(`${code} of Cloudflare ends in ${reason ?? "another try"}`, async () => {
    const fails = () => Promise.reject(Object.assign(new Error("no"), { code }));
    const response = await ask({ info: fails });

    assert.equal(response.status, status);
    if (reason) assert.deepEqual(await response.json(), { status: "refused", reason });
  });

// It failed once, and now it goes well: nobody is to blame.
test("a failure that does not come back ends in another try", async () => {
  let failed = false;
  const images = {
    info: () => {
      failed = true;
      return Promise.reject(Object.assign(new Error("no"), { code: 9523 }));
    },
    input: () => ({
      transform: () => ({ output: () => Promise.resolve({ response: () => new Response("made") }) }),
    }),
  };

  const response = await ask(images);

  assert.equal(failed, true);
  assert.equal(response.status, 503);
});

// Cloudflare gives back as it came what it cannot make smaller, and says nothing.
for (const [name, given] of [
  ["a drawing", { format: "image/svg+xml" }],
  ["something bigger than what was asked for", { format: "image/webp", width: 900, height: 9 }],
  ["another format", { format: "image/png", width: 9, height: 9 }],
])
  test(`${name} that comes back is not published`, async () => {
    const asked = [{ format: "image/webp", width: 900, height: 900 }, given];
    const images = {
      info: () => Promise.resolve(asked.shift()),
      input: () => ({
        transform: () => ({ output: () => Promise.resolve({ response: () => new Response("made") }) }),
      }),
    };
    store.written.clear();

    const response = await ask(images);

    assert.deepEqual(await response.json(), { status: "refused", reason: "unreadable" });
    assert.equal(store.written.size, 0);
  });
