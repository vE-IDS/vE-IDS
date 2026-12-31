import type { components } from './api.types';

type Schema = components['schemas'];
export type AtisResponse = Schema['AtisResponse'];
export type SessionResponse = Schema['SessionResponse'];

// Public build-time configuration. No backend secrets belong in the Worker.
export const apiOrigin = new URL(import.meta.env.PUBLIC_API_URL || 'http://localhost:3001').origin;
export function api(path: string, options?: RequestInit) {
	return fetch(apiOrigin + '/api/' + path, { ...options, credentials: 'include' });
}

export async function getSession(): Promise<SessionResponse> {
	const response = await api('auth/session', {
		cache: 'no-store',
		signal: AbortSignal.timeout(8000)
	});
	if (!response.ok) throw Error('Session check failed');
	const session = (await response.json()) as SessionResponse;
	if (typeof session?.configured !== 'boolean' || (session.user !== null && !session.user?.cid))
		throw Error('Invalid session response');
	return session;
}
