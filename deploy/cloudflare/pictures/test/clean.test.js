import assert from "node:assert/strict";
import { test } from "node:test";
import sharp from "sharp";
import { clean } from "../src/clean.js";

// The simulator keeps nothing of what a file says, and Cloudflare keeps some: these are pictures that say it all.
const told = (format, options) =>
  sharp({ create: { width: 90, height: 60, channels: 4, background: { r: 200, g: 30, b: 30, alpha: 0.5 } } })
    .toFormat(format, options)
    .withExif({ IFD0: { Copyright: "Juana", Artist: "Juana" }, IFD3: { GPSLatitude: "34/1 36/1 0/1" } })
    .withXmp('<?xpacket begin=""?><x:xmpmeta xmlns:x="adobe:ns:meta/">Juana</x:xmpmeta><?xpacket end="w"?>')
    .withIccProfile("p3")
    .toBuffer();

for (const [type, format, options] of [
  ["image/png", "png", {}],
  ["image/webp", "webp", {}],
  ["image/webp", "webp", { lossless: true }],
])
  test(`a ${format} ${JSON.stringify(options)} is the same picture, and says nothing else`, async () => {
    const bytes = await told(format, options);
    const before = await sharp(bytes).metadata();
    assert.ok(before.exif && before.xmp && before.icc);

    const made = clean(type, new Uint8Array(bytes));

    const after = await sharp(made).metadata();
    assert.deepEqual([after.exif, after.xmp], [undefined, undefined]);
    assert.deepEqual([after.width, after.height, after.hasAlpha], [90, 60, true]);
    assert.deepEqual(after.icc, before.icc);
    assert.ok(!Buffer.from(made).includes("Juana"));
    assert.deepEqual(await sharp(made).raw().toBuffer(), await sharp(bytes).raw().toBuffer());
  });

test("what nobody knows yet goes too", async () => {
  const bytes = await told("webp", {});
  const signature = Buffer.from("C2PA\x05\0\0\0Juana\0", "latin1");

  const made = clean("image/webp", new Uint8Array(Buffer.concat([bytes, signature])));

  assert.ok(!Buffer.from(made).includes("C2PA"));
  assert.equal((await sharp(made).metadata()).width, 90);
});

test("one that moves is none", async () => {
  const frames = Buffer.alloc(20 * 40 * 3, 120).fill(10, 0, 1200);
  const moves = await sharp(frames, { raw: { width: 20, height: 40, channels: 3, pageHeight: 20 } })
    .webp({ loop: 0 })
    .toBuffer();
  assert.equal((await sharp(moves).metadata()).pages, 2);

  assert.equal(clean("image/webp", new Uint8Array(moves)), null);
});
