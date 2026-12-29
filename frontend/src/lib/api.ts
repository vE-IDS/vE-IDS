// Public build-time configuration. No backend secrets belong in the Worker.
export const apiOrigin = new URL(import.meta.env.PUBLIC_API_URL || 'http://localhost:3001').origin;
export function api(path: string, options?: RequestInit) {
	return fetch(apiOrigin + '/api/' + path, { ...options, credentials: 'include' });
}
