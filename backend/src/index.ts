import { createApp } from "./app.ts";
const app = createApp();
await app.listen({ host: process.env.HOST ?? "127.0.0.1", port: 3001 });
for (const signal of ["SIGTERM", "SIGINT"])
  process.once(signal, () => void app.close());
