// The Worker on this machine, with the simulator of Cloudflare: it resizes with no network and no account. It listens
// where the hosts expect it, and is never deployed.
import { convertV4MiniflareOptions, Miniflare } from "miniflare";
import { fileURLToPath } from "node:url";

export function simulate({ secret, store, port = 0, host = "127.0.0.1" }) {
  return new Miniflare(
    convertV4MiniflareOptions({
    modules: ["index", "clean"].map((name) => ({
      type: "ESModule",
      path: fileURLToPath(new URL(`src/${name}.js`, import.meta.url)),
    })),
    compatibilityDate: "2026-12-01",
    images: { binding: "IMAGES" },
    bindings: { SECRET: secret, STORE: store },
    host,
    port,
    }),
  );
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const worker = simulate({ secret: process.env.SECRET, store: process.env.STORE, port: 8787, host: "0.0.0.0" });
  await worker.ready;
  for (const signal of ["SIGINT", "SIGTERM"]) process.once(signal, () => worker.dispose().then(() => process.exit(0)));
}
