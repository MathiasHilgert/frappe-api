// Takes out of a picture we made whatever is not needed to see it: who made it, with what, and where. Cloudflare keeps the
// copyright and the signature of a camera, and gives a Worker no way to ask for less.
// https://developers.cloudflare.com/images/optimization/features/#metadata

// Only what is known to be of the picture stays, so what somebody invents tomorrow goes too.
const ofPng = new Set(["IHDR", "PLTE", "tRNS", "cHRM", "gAMA", "iCCP", "sRGB", "IDAT", "IEND"]);
const ofWebp = new Set(["VP8X", "ICCP", "ALPH", "VP8 ", "VP8L"]);

// The bits of a WebP that say what comes with it.
const animated = 0x02;
const colorAndAlpha = 0x30;

// The same picture and nothing else; none when it is not a still one.
export function clean(type, bytes) {
  return type === "image/png" ? cleanPng(bytes) : cleanWebp(bytes);
}

function cleanPng(bytes) {
  // Each part has its length, its name, what it holds and a sum.
  const parts = [bytes.subarray(0, 8)];
  for (let at = 8, size; at + 12 <= bytes.length; at += size) {
    size = viewOf(bytes).getUint32(at) + 12;
    if (ofPng.has(nameAt(bytes, at + 4))) parts.push(bytes.subarray(at, at + size));
  }
  return joined(parts);
}

function cleanWebp(bytes) {
  // Each part has its name, its length and what it holds, which takes an even number of bytes.
  const parts = [bytes.slice(0, 12)];
  for (let at = 12, size; at + 8 <= bytes.length; at += size) {
    const length = viewOf(bytes).getUint32(at + 4, true);
    size = 8 + length + (length % 2);
    const name = nameAt(bytes, at);
    if (name === "ANIM" || name === "ANMF") return null;
    if (!ofWebp.has(name)) continue;

    const part = bytes.slice(at, at + size);
    if (name === "VP8X") {
      if (part[8] & animated) return null;
      part[8] &= colorAndAlpha;
    }
    parts.push(part);
  }

  const whole = joined(parts);
  viewOf(whole).setUint32(4, whole.length - 8, true);
  return whole;
}

const viewOf = (bytes) => new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);

const nameAt = (bytes, at) => String.fromCharCode(...bytes.subarray(at, at + 4));

function joined(parts) {
  const whole = new Uint8Array(parts.reduce((length, part) => length + part.length, 0));
  let at = 0;
  for (const part of parts) {
    whole.set(part, at);
    at += part.length;
  }
  return whole;
}
