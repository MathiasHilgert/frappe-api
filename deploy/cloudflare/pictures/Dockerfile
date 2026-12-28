# The Worker in the simulator of Cloudflare, for this machine and the smoke run. It is never published.
FROM node:26.15.1-bookworm-slim
# The simulator does not start with no certificate of anybody, though it calls nothing outside.
RUN apt-get update && apt-get install --yes --no-install-recommends ca-certificates && rm --recursive /var/lib/apt/lists/*
WORKDIR /pictures
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . .
USER node
# With no shell in between, so that it hears that it has to stop.
ENTRYPOINT ["node", "simulator.js"]
