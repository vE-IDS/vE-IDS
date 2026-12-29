import type { FeedATIS } from '../types/vatsim.type';
import type { AirportWeather, AirportWind } from '../types/weather.type';
import { parseAtis } from './atisParser';

/**
 * Concatenate the ATIS body across all matching positions for an airport.
 * An airport can run split arrival (`_A_`) / departure (`_D_`) ATIS positions, so
 * the feed may contain more than one entry; we join their `text_atis` lines into
 * a single string (deduping exact-duplicate lines that split positions repeat).
 */
export function mergeAtisText(entries: FeedATIS[]): string {
	const seen = new Set<string>();
	const lines: string[] = [];
	for (const entry of entries) {
		for (const line of entry.text_atis ?? []) {
			const trimmed = line.trim();
			if (!trimmed || seen.has(trimmed)) continue;
			seen.add(trimmed);
			lines.push(trimmed);
		}
	}
	return lines.join(' ');
}

/**
 * Build the {@link AirportWeather} DTO from the API response.
 * Wind / altimeter / flight category are taken from the METAR (its coded format
 * parses reliably), falling back to the ATIS text when the METAR is empty.
 */
export function buildAirportWeather(input: {
	icao: string;
	atisEntries: FeedATIS[];
	metar: string;
	airportName?: string;
}): AirportWeather {
	const { icao, atisEntries, metar, airportName } = input;

	const atisAvailable = atisEntries.length > 0;
	const atisText = atisAvailable ? mergeAtisText(atisEntries) : undefined;
	const atisLetter = atisEntries.find((e) => e.atis_code)?.atis_code || undefined;

	// Prefer the METAR for wind/altimeter/category; fall back to ATIS text.
	const metarParse = metar ? parseAtis(metar) : undefined;
	const atisParse = atisText ? parseAtis(atisText) : undefined;

	const wind = metarParse?.weather.wind ?? atisParse?.weather.wind;
	const altimeter = metarParse?.weather.altimeter ?? atisParse?.weather.altimeter;
	const flightCategory = metarParse?.flightCategory ?? atisParse?.flightCategory ?? 'VFR';

	return {
		icao: icao.toUpperCase(),
		airportName,
		atisAvailable,
		atisLetter,
		atisText,
		metar,
		flightCategory,
		wind,
		altimeter
	};
}

/** Format wind for display, e.g. `"270@15G25KT"`, `"Calm"`, or `"—"` when absent. */
export function formatWind(wind?: AirportWind): string {
	if (!wind) return '—';
	if (wind.direction !== 'VRB' && wind.speed === 0) return 'Calm';
	const gust = wind.gust ? `G${wind.gust}` : '';
	return `${wind.direction}@${wind.speed}${gust}KT`;
}

/** Format an inHg altimeter as a METAR-style group, e.g. `"A2992"`, or `"—"`. */
export function formatAltimeter(altimeter?: number): string {
	if (altimeter === undefined) return '—';
	return (
		'A' +
		Math.round(altimeter * 100)
			.toString()
			.padStart(4, '0')
	);
}
