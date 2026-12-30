import { test } from 'node:test';
import assert from 'node:assert/strict';
import { randomBytes } from 'node:crypto';
import { jwtVerify } from 'jose';

const origin = 'http://localhost:3000';
const apiOrigin = 'http://localhost:3001';
const callback = '/api/auth/callback/vatsim';
const database = process.env.TEST_DATABASE_URL;
Object.assign(process.env, {
  DATABASE_URL: database ?? 'postgres://localhost/unused',
  APP_ORIGIN: origin,
  API_ORIGIN: apiOrigin,
  JWT_SECRET: randomBytes(32).toString('hex'),
  VATSIM_AUTH_URL: 'https://provider.invalid',
  VATSIM_CLIENT_ID: 'local',
  VATSIM_CLIENT_SECRET: 'test',
});
const { createApp } = await import('../src/app.ts');
const app = createApp();
test.after(async () => app.close());

test('rejects invalid OAuth state, forged tokens and cross-origin logout', async () => {
  const response = await app.inject(callback + '?state=bad&code=abc');
  assert.equal(response.headers.location, origin + '/dashboard?error=login');
  const session = await app.inject({
    url: '/api/auth/session',
    cookies: { session: 'bad' },
  });
  assert.equal(session.json().user, null);
  const logout = await app.inject({
    url: '/api/auth/logout',
    method: 'POST',
    headers: { origin: 'https://other.invalid' },
  });
  assert.equal(logout.statusCode, 403);
});

test('filters split stations and caches upstream data', async (t) => {
  const mock = t.mock.method(globalThis, 'fetch', async (url: string) => {
    if (url.includes('vatsim.net'))
      return Response.json({
        atis: ['KATL_A_ATIS', 'KATL_D_ATIS', 'KBOS_ATIS'].map((callsign) => ({
          callsign,
          text_atis: ['RWY 4'],
          atis_code: 'F',
        })),
      });
    if (url.includes('aviationapi'))
      return Response.json({ airport_data: { airport_name: 'Atlanta' } });
    return new Response('KATL 23012KT');
  });
  assert.equal((await app.inject('/api/atis/bad-id')).statusCode, 400);
  const response = await app.inject('/api/atis/katl');
  assert.equal(response.json().atisEntries.length, 2);
  assert.equal(response.json().airportName, 'Atlanta');
  await app.inject('/api/atis/KATL');
  assert.equal(mock.mock.callCount(), 3);
});

test(
  'VATSIM callback issues a local JWT that logout revokes',
  { skip: !database },
  async (t) => {
    const { db } = await import('../src/db/index.ts');
    const { migrate } = await import('drizzle-orm/postgres-js/migrator');
    await migrate(db, { migrationsFolder: './drizzle' });
    t.mock.method(
      globalThis,
      'fetch',
      async (url: string, options: RequestInit) => {
        if (url.endsWith('/oauth/token'))
          return Response.json({ access_token: 'provider-token' });
        assert.equal(
          new Headers(options.headers).get('authorization'),
          'Bearer provider-token',
        );
        return Response.json({
          data: {
            cid: 123456,
            personal: {
              name_first: 'Test',
              name_last: 'Pilot',
              email: 'test@example.org',
            },
            vatsim: { rating: { id: 3 } },
          },
        });
      },
    );
    const login = await app.inject('/api/auth/login');
    const params = new URL(String(login.headers.location)).searchParams;
    const state = login.cookies[0].value;
    assert.equal(params.get('state'), state);
    assert.equal(params.get('redirect_uri'), apiOrigin + callback);
    const result = await app.inject({
      url: callback + '?state=' + state + '&code=ok',
      cookies: { oauth_state: state },
    });
    assert.equal(result.headers.location, origin + '/dashboard');
    const cookie = result.cookies.find((c) => c.name === 'session')!;
    assert.ok(cookie.httpOnly);
    const { payload } = await jwtVerify(
      cookie.value,
      new TextEncoder().encode(process.env.JWT_SECRET),
    );
    assert.equal(payload.cid, '123456');
    const cookies = { session: cookie.value };
    const session = () => app.inject({ url: '/api/auth/session', cookies });
    assert.equal((await session()).json().user.rating, 3);
    assert.equal(
      (
        await app.inject({
          url: '/api/auth/logout',
          method: 'POST',
          headers: { origin },
          cookies,
        })
      ).statusCode,
      204,
    );
    assert.equal((await session()).json().user, null);
  },
);

test('credentialed browser reads are restricted to the frontend origin', async () => {
  for (const source of [origin, 'https://other.invalid']) {
    const response = await app.inject({
      url: '/api/auth/session',
      headers: { origin: source },
    });
    assert.equal(response.headers['access-control-allow-credentials'], 'true');
    assert.equal(response.headers['access-control-allow-origin'], origin);
  }
});
