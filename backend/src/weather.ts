import type { FastifyInstance } from 'fastify';
import type { Server } from 'socket.io';

type Entry = {
  callsign: string;
  atis_code: string | null;
  text_atis: string[] | null;
};
async function read(url: string) {
  const response = await fetch(url, { signal: AbortSignal.timeout(8000) });
  if (!response.ok) throw Error('Weather source unavailable');
  return response;
}

// Share pending requests as well as successful responses across clients.
function cached<T>(ttl: number, load: (id: string) => Promise<T>) {
  const cache = new Map<
    string,
    { expires: number; value: Promise<T | null> }
  >();
  return (id: string) => {
    const hit = cache.get(id);
    if (hit && hit.expires > Date.now()) return hit.value;
    if (cache.size >= 1000) cache.delete(cache.keys().next().value!);
    const value = load(id).catch(() => null);
    cache.set(id, { expires: Date.now() + ttl, value });
    return value;
  };
}

export function weather(app: FastifyInstance, io: Server) {
  const metar = cached(120000, async (id) => {
    const res = await read(
      'https://aviationweather.gov/api/data/metar?ids=' + id,
    );
    return (await res.text()).trim();
  });
  const airport = cached(86400000, async (id) => {
    const res = await read(
      'https://api-v2.aviationapi.com/v2/charts?airport=' + id,
    );
    return (await res.json()).airport_data?.airport_name as string | undefined;
  });
  let previous = new Map<string, Entry[]>();
  const feed = cached(29000, async () => {
    const res = await read('https://data.vatsim.net/v3/vatsim-data.json');
    const next = new Map<string, Entry[]>();
    for (const { callsign, atis_code, text_atis } of (await res.json())
      .atis as Entry[]) {
      const id = callsign.split('_')[0];
      if (!next.has(id)) next.set(id, []);
      next.get(id)!.push({ callsign, atis_code, text_atis });
    }
    const changed = [...new Set([...previous.keys(), ...next.keys()])].filter(
      (id) => JSON.stringify(previous.get(id)) !== JSON.stringify(next.get(id)),
    );
    previous = next;
    if (changed.length) io.emit('atis:changed', changed);
    return next;
  });
  const timer = setInterval(() => {
    if (io.engine.clientsCount) void feed('all');
  }, 30000);
  app.addHook('onClose', async () => {
    clearInterval(timer);
  });
  app.get<{ Params: { icao: string } }>('/api/atis/:icao', async (req, res) => {
    const icao = req.params.icao.toUpperCase();
    if (!/^[A-Z0-9]{3,4}$/.test(icao))
      return res.code(400).send({ error: 'Invalid airport' });
    const [entries, report, airportName] = await Promise.all([
      feed('all'),
      metar(icao),
      airport(icao),
    ]);
    return {
      icao,
      atisEntries: entries?.get(icao) ?? [],
      feedAvailable: !!entries,
      metar: report ?? '',
      airportName,
    };
  });
}
