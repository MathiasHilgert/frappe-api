// A store with the files a test put in it, and what the Worker wrote. It listens on this machine, as SeaweedFS does.
import { createServer } from "node:http";
import { once } from "node:events";

export async function openStore() {
  const files = new Map();
  const written = new Map();
  const server = createServer((request, response) => {
    const name = request.url.slice(1);
    if (request.method === "GET") {
      const file = files.get(name);
      if (typeof file === "number") return response.writeHead(file).end();
      return file ? response.writeHead(200, { "Content-Length": file.length }).end(file) : response.writeHead(404).end();
    }

    const parts = [];
    request.on("data", (part) => parts.push(part));
    request.on("end", () => {
      if (name.startsWith("closed")) return response.writeHead(403).end();
      written.set(name, { type: request.headers["content-type"], bytes: Buffer.concat(parts) });
      response.writeHead(200).end();
    });
  });
  server.listen(0, "127.0.0.1");
  await once(server, "listening");
  const origin = `http://127.0.0.1:${server.address().port}`;
  return { origin, files, written, at: (name) => `${origin}/${name}`, close: () => server.close() };
}
