import { HubConnectionBuilder } from '@microsoft/signalr';
import { api, apiOrigin, type AtisResponse } from '../../api';
import { buildAirportWeather } from '../../weather';
import { writable } from 'svelte/store';

export const feed = writable({ connected: false, updated: null as Date | null });
const changes = new EventTarget();
export function subscribe(icao: string, load: () => void) {
	changes.addEventListener(icao, load);
	changes.addEventListener('*', load);
	return () => {
		changes.removeEventListener(icao, load);
		changes.removeEventListener('*', load);
	};
}
export function connect() {
	const hub = new HubConnectionBuilder()
		.withUrl(apiOrigin + '/hubs/atis', { withCredentials: true })
		.withAutomaticReconnect()
		.build();
	const online = () => {
		feed.update((state) => ({ ...state, connected: true }));
		changes.dispatchEvent(new Event('*'));
	};
	const offline = () => feed.update((state) => ({ ...state, connected: false }));
	hub.on('atis:changed', (ids: string[]) => {
		for (const id of ids) changes.dispatchEvent(new Event(id));
	});
	hub.onreconnecting(offline);
	hub.onreconnected(online);
	hub.onclose(offline);
	void hub.start().then(online).catch(offline);
	return () => {
		void hub.stop();
	};
}
export async function getAirportWeather(icao: string) {
	const res = await api('atis/' + encodeURIComponent(icao));
	if (!res.ok) throw Error('Weather unavailable');
	const raw = (await res.json()) as AtisResponse;
	if (raw.feedAvailable) feed.update((state) => ({ ...state, updated: new Date() }));
	return {
		...buildAirportWeather({ ...raw, airportName: raw.airportName ?? undefined }),
		feedAvailable: raw.feedAvailable
	};
}
