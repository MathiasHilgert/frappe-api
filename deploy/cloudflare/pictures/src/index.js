import { clean } from "./clean.js";

// Prepares one picture: reads the original, and writes it smaller where it is told. Every address it reads or writes was
// signed for that one file by Media, so this Worker holds no key of the store and knows no business.

// What a picture says of itself in its first bytes. The type a client declared is worth nothing.
const signatures = [
  [{ at: 0, bytes: [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a] }],
  [{ at: 0, bytes: [0xff, 0xd8, 0xff] }],
  [
    { at: 0, bytes: [0x52, 0x49, 0x46, 0x46] },
    { at: 8, bytes: [0x57, 0x45, 0x42, 0x50] },
  ],
];

// And what Cloudflare has to agree that it is. It would give an SVG back as it came, whatever it was asked for.
const taken = ["image/png", "image/jpeg", "image/webp"];

// Nobody uploads more by accident, and a small file may open into a picture that fills the memory.
const mostPixels = 50_000_000;

// What Cloudflare answers when the file is to blame, and not itself. Anything else is tried again later.
// https://developers.cloudflare.com/images/transform-images/troubleshooting/
const reasons = new Map([
  [9402, "too_big"],
  [9413, "too_big"],
  [9412, "unreadable"],
  [9520, "unreadable"],
]);

// One point, in PNG. When it cannot be made smaller, nothing can.
const sample = Uint8Array.fromBase64(
  "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==",
);

export default {
  async fetch(request, env) {
    if (!(await isAllowed(request, env.SECRET))) return new Response(null, { status: 401 });
    if (request.method !== "POST") return new Response(null, { status: 405 });

    const order = await request.json().catch(() => null);
    if (!isOrder(order, env.STORE)) return new Response(null, { status: 400 });

    try {
      return await prepare(order, env.IMAGES);
    } catch (failure) {
      const reason = failure instanceof Refusal ? failure.reason : reasons.get(failure?.code);
      if (reason) return refused(reason);

      // The number says what happened. The message may quote an address, and whoever has one can use it.
      console.error("The picture was not prepared.", failure?.code ?? failure?.name);
      return new Response(null, { status: 503 });
    }
  },
};

async function prepare(order, images) {
  // A redirect is not followed: it would lead out of the store, and it is no success.
  const original = await fetch(order.source, { redirect: "manual" });
  if (original.status === 404) return refused("missing");
  if (!original.ok) throw new Failure(`source_${original.status}`);
  if (Number(original.headers.get("Content-Length")) > order.maxBytes) {
    await original.body?.cancel();
    return refused("too_big");
  }

  const bytes = await original.arrayBuffer();
  if (bytes.byteLength > order.maxBytes) return refused("too_big");
  if (!isPicture(new Uint8Array(bytes))) return refused("not_a_picture");

  try {
    return await make(order, images, bytes);
  } catch (failure) {
    if (await isBroken(images, bytes, failure)) return refused("unreadable");
    throw failure;
  }
}

async function make(order, images, bytes) {
  const { format, width, height } = await images.info(streamOf(bytes));
  if (!taken.includes(format)) return refused("not_a_picture");
  if (!(width * height <= mostPixels)) return refused("too_big");

  const [inline] = await Promise.all([
    order.inline ? resized(images, bytes, order.inline.width, "image/png") : null,
    ...order.outputs.map(async (output) => write(output.url, await resized(images, bytes, output.width, "image/webp"))),
  ]);
  return Response.json({ status: "ready", inline: inline && base64(inline) });
}

// Some answers do not say who is to blame. It is the file when another one goes well and this one fails again; if not,
// whoever sent it would wait for twenty minutes to be told nothing.
async function isBroken(images, bytes, failure) {
  if (failure instanceof Refusal || typeof failure?.code !== "number" || reasons.has(failure.code)) return false;
  const goesWell = (file) => resized(images, file, 1, "image/png").then(() => true, () => false);
  return (await goesWell(sample)) && !(await goesWell(bytes));
}

// It fits in a square and is never made bigger: whoever shows it decides what goes around. What cannot be made smaller, such
// as an animation of too many frames, is given back as it came, so what came back is looked at too.
async function resized(images, original, width, format) {
  const result = await images
    .input(streamOf(original))
    .transform({ width, height: width, fit: "scale-down" })
    .output({ format, anim: false });
  const bytes = await result.response().arrayBuffer();
  const is = await images.info(streamOf(bytes));
  const made = is.format === format && is.width <= width && is.height <= width && clean(format, new Uint8Array(bytes));
  if (!made) throw new Refusal("unreadable");
  return made;
}

async function write(url, bytes) {
  const kept = await fetch(url, {
    method: "PUT",
    body: bytes,
    headers: { "Content-Type": "image/webp" },
    redirect: "manual",
  });
  if (!kept.ok) throw new Failure(`output_${kept.status}`);
}

const isPicture = (file) =>
  signatures.some((parts) => parts.every(({ at, bytes }) => bytes.every((byte, index) => file[at + index] === byte)));

// Both sides are hashed first, so how long it takes says nothing of the secret, not even its length.
async function isAllowed(request, secret) {
  if (!secret) return false;
  const [given, expected] = await Promise.all(
    [request.headers.get("Authorization") ?? "", `Bearer ${secret}`].map((text) =>
      crypto.subtle.digest("SHA-256", new TextEncoder().encode(text)),
    ),
  );
  return crypto.subtle.timingSafeEqual(given, expected);
}

// Only files of our store: a secret that leaks is not a way to make requests to anybody else.
function isOrder(order, store) {
  const isOurs = (url) => typeof url === "string" && URL.canParse(url) && new URL(url).origin === store;
  const isWidth = (width) => Number.isInteger(width) && width >= 1 && width <= 2048;
  return (
    isOurs(order?.source) &&
    Number.isInteger(order.maxBytes) &&
    Array.isArray(order.outputs) &&
    order.outputs.length >= 1 &&
    order.outputs.length <= 4 &&
    order.outputs.every((output) => isOurs(output?.url) && isWidth(output.width)) &&
    (order.inline == null || isWidth(order.inline.width))
  );
}

const refused = (reason) => Response.json({ status: "refused", reason });

const streamOf = (bytes) => new Response(bytes).body;

const base64 = (bytes) => bytes.toBase64();

class Failure extends Error {
  constructor(code) {
    super(code);
    this.code = code;
  }
}

class Refusal extends Error {
  constructor(reason) {
    super(reason);
    this.reason = reason;
  }
}
