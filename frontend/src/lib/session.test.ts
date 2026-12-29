import { afterEach, expect, it, vi } from 'vitest';
import { getSession } from './api';

afterEach(() => vi.unstubAllGlobals());
it.each([null, {}, { configured: true, user: {} }, { configured: true, user: undefined }])(
	'rejects incomplete session responses %j',
	async (body) => {
		vi.stubGlobal('fetch', vi.fn().mockResolvedValue(Response.json(body)));
		await expect(getSession()).rejects.toThrow();
	}
);
it('rejects service failures', async () => {
	vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(null, { status: 503 })));
	await expect(getSession()).rejects.toThrow();
});
it('recognizes signed-out sessions', async () => {
	const body = { user: null, configured: true };
	vi.stubGlobal('fetch', vi.fn().mockResolvedValue(Response.json(body)));
	await expect(getSession()).resolves.toEqual(body);
});
