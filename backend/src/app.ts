import Fastify from "fastify";
import cors from "@fastify/cors";
import cookie from "@fastify/cookie";
import { Server } from "socket.io";
import { auth } from "./auth.ts";
import { weather } from "./weather.ts";
import { client } from "./db/index.ts";

export function createApp() {
  const origin = new URL(process.env.APP_ORIGIN ?? "http://localhost:3000")
    .origin;
  const app = Fastify({
    logger: true,
    logController: new Fastify.LogController({ disableRequestLogging: true }),
  });
  const corsOptions = { origin, credentials: true };
  app.register(cors, corsOptions);
  app.register(cookie);
  const io = new Server(app.server, {
    cors: corsOptions,
    allowRequest: (req, done) =>
      done(null, !req.headers.origin || req.headers.origin === origin),
  });
  app.addHook("preClose", async () => {
    io.disconnectSockets(true);
    io.engine.close();
  });
  app.addHook("onClose", async () => {
    await client.end();
  });
  auth(app, origin);
  weather(app, io);
  return app;
}
