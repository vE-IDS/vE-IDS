import type { FastifyInstance } from "fastify";
import { randomBytes, createHash } from "node:crypto";
import { SignJWT, jwtVerify } from "jose";
import { eq, and, gt, lte } from "drizzle-orm";
import { db } from "./db/index.ts";
import { users, sessions } from "./db/schema.ts";

const random = () => randomBytes(32).toString("base64url");
const digest = (value: string) =>
  createHash("sha256").update(value).digest("hex");
const callback = "/api/auth/callback/vatsim";
const lifetime = 7 * 86400;

export function auth(app: FastifyInstance, origin: string) {
  const {
    JWT_SECRET,
    VATSIM_CLIENT_ID: client_id,
    VATSIM_CLIENT_SECRET: client_secret,
    VATSIM_AUTH_URL: provider,
  } = process.env;
  const apiOrigin = new URL(process.env.API_ORIGIN ?? "http://localhost:3001")
    .origin;
  const dashboard = origin + "/dashboard";
  const key = new TextEncoder().encode(JWT_SECRET);
  if (key.length < 32)
    throw Error("Set JWT_SECRET to at least 32 random bytes");
  const cookie = {
    httpOnly: true,
    secure: apiOrigin.startsWith("https://"),
    sameSite: "lax" as const,
    path: "/",
  };
  const redirect_uri = apiOrigin + callback;
  const configured = !!(client_id && client_secret && provider);
  const claims = { issuer: apiOrigin, audience: "veids-api" };
  app.addHook("onRequest", async (req, res) => {
    if (req.url.startsWith("/api/auth/"))
      res
        .header("Cache-Control", "no-store")
        .header("Referrer-Policy", "no-referrer");
  });

  app.get("/api/auth/login", async (_, res) => {
    if (!configured)
      return res.code(503).send({ error: "VATSIM Connect is not configured" });
    const state = random();
    res.setCookie("oauth_state", state, {
      ...cookie,
      maxAge: 600,
      path: callback,
    });
    const query = new URLSearchParams({
      client_id: client_id!,
      redirect_uri,
      state,
      response_type: "code",
      scope: "full_name email vatsim_details country",
    });
    return res.redirect(provider + "/oauth/authorize?" + query);
  });

  app.get<{ Querystring: { code?: string; state?: string } }>(
    callback,
    async (req, res) => {
      const { code, state } = req.query;
      res.clearCookie("oauth_state", { ...cookie, path: callback });
      if (
        !configured ||
        !state ||
        state !== req.cookies.oauth_state ||
        typeof code !== "string" ||
        !code
      )
        return res.redirect(dashboard + "?error=login");
      try {
        const token = await fetch(provider + "/oauth/token", {
          method: "POST",
          body: new URLSearchParams({
            client_id: client_id!,
            client_secret: client_secret!,
            redirect_uri,
            code,
            grant_type: "authorization_code",
          }),
          signal: AbortSignal.timeout(10000),
        });
        if (!token.ok) throw Error();
        const { access_token } = await token.json();
        if (!access_token) throw Error();
        const profile = await fetch(provider + "/api/user", {
          headers: { Authorization: "Bearer " + access_token },
          signal: AbortSignal.timeout(10000),
        });
        if (!profile.ok) throw Error();
        const { data } = await profile.json();
        if (!/^\d+$/.test(data.cid)) throw Error();
        const values = {
          cid: String(data.cid),
          firstName: data.personal.name_first,
          lastName: data.personal.name_last,
          email: data.personal.email,
          rating: data.vatsim.rating.id,
        };
        const [user] = await db
          .insert(users)
          .values(values)
          .onConflictDoUpdate({ target: users.cid, set: values })
          .returning();
        const expires = new Date(Date.now() + lifetime * 1000);
        const jwt = await new SignJWT({ cid: user.cid })
          .setProtectedHeader({ alg: "HS256" })
          .setSubject(String(user.id))
          .setIssuer(apiOrigin)
          .setAudience(claims.audience)
          .setJti(random())
          .setIssuedAt()
          .setExpirationTime(expires)
          .sign(key);
        await db.delete(sessions).where(lte(sessions.expires, new Date()));
        await db
          .insert(sessions)
          .values({ hash: digest(jwt), userId: user.id, expires });
        return res
          .setCookie("session", jwt, { ...cookie, maxAge: lifetime })
          .redirect(dashboard);
      } catch {
        app.log.warn("VATSIM sign-in failed");
        return res.redirect(dashboard + "?error=login");
      }
    },
  );

  app.get("/api/auth/session", async (req) => {
    const jwt = req.cookies.session;
    const anonymous = { user: null, configured };
    if (!jwt) return anonymous;
    const verified = await jwtVerify(jwt, key, {
      ...claims,
      algorithms: ["HS256"],
      requiredClaims: ["sub", "exp", "jti"],
    }).catch(() => null);
    if (!verified) return anonymous;
    const [row] = await db
      .select({ user: users })
      .from(sessions)
      .innerJoin(users, eq(users.id, sessions.userId))
      .where(
        and(
          eq(sessions.hash, digest(jwt)),
          eq(users.id, Number(verified.payload.sub)),
          gt(sessions.expires, new Date()),
        ),
      );
    return { user: row?.user ?? null, configured };
  });

  app.post("/api/auth/logout", async (req, res) => {
    if (req.headers.origin !== origin) return res.code(403).send();
    if (req.cookies.session)
      await db
        .delete(sessions)
        .where(eq(sessions.hash, digest(req.cookies.session)));
    return res.clearCookie("session", cookie).code(204).send();
  });
}
