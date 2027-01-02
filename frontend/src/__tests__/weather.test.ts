import { describe, it, expect } from 'vitest';
import { buildAirportWeather, formatAltimeter, formatWind, mergeAtisText } from '../lib/weather';
import { getFlightCategoryTextColor } from '../lib/atisParser';
import type { FeedATIS } from '../types/vatsim.type';

/** Minimal FeedATIS factory for tests. */
function atisEntry(partial: Partial<FeedATIS>): FeedATIS {
	return {
		callsign: 'KATL_ATIS',
		atis_code: 'A',
		text_atis: [],
		...partial
	};
}

describe('weather helpers', () => {
	describe('mergeAtisText', () => {
		it('joins and dedupes lines across split arr/dep positions', () => {
			const entries = [
				atisEntry({ callsign: 'KATL_A_ATIS', text_atis: ['KATL ATIS INFO A', 'WIND 090 AT 10'] }),
				atisEntry({ callsign: 'KATL_D_ATIS', text_atis: ['WIND 090 AT 10', 'DEPG RWY 27'] })
			];
			expect(mergeAtisText(entries)).toBe('KATL ATIS INFO A WIND 090 AT 10 DEPG RWY 27');
		});

		it('returns empty string for no entries', () => {
			expect(mergeAtisText([])).toBe('');
		});
	});

	describe('buildAirportWeather', () => {
		it('builds a full DTO when an ATIS is present, using METAR for wind/altimeter', () => {
			const result = buildAirportWeather({
				icao: 'katl',
				atisEntries: [atisEntry({ atis_code: 'B', text_atis: ['KATL ATIS INFO B'] })],
				metar: 'KATL 201853Z 27015G25KT 10SM FEW250 A2992',
				airportName: 'Hartsfield-Jackson Atlanta Intl'
			});
			expect(result.icao).toBe('KATL');
			expect(result.atisAvailable).toBe(true);
			expect(result.atisLetter).toBe('B');
			expect(result.atisText).toContain('INFO B');
			expect(result.wind).toEqual({ direction: '270', speed: 15, gust: 25 });
			expect(result.altimeter).toBe(29.92);
			expect(result.airportName).toBe('Hartsfield-Jackson Atlanta Intl');
		});

		it('falls back to METAR-only when no ATIS is online', () => {
			const result = buildAirportWeather({
				icao: 'KJFK',
				atisEntries: [],
				metar: 'KJFK 201851Z 18008KT 10SM CLR A3001'
			});
			expect(result.atisAvailable).toBe(false);
			expect(result.atisLetter).toBeUndefined();
			expect(result.atisText).toBeUndefined();
			expect(result.metar).toContain('KJFK');
			expect(result.wind).toEqual({ direction: '180', speed: 8, gust: undefined });
			expect(result.altimeter).toBe(30.01);
		});

		it('derives IFR from low visibility + ceiling', () => {
			const result = buildAirportWeather({
				icao: 'KSFO',
				atisEntries: [],
				metar: 'KSFO 201856Z 25012KT 2SM BR OVC008 A2989'
			});
			expect(result.flightCategory).toBe('IFR');
		});

		it('handles a totally empty airport (no atis, no metar)', () => {
			const result = buildAirportWeather({ icao: 'ZZZZ', atisEntries: [], metar: '' });
			expect(result.atisAvailable).toBe(false);
			expect(result.metar).toBe('');
			expect(result.flightCategory).toBeUndefined();
			expect(result.wind).toBeUndefined();
		});
	});

	describe('formatWind', () => {
		it('formats direction/speed/gust', () => {
			expect(formatWind({ direction: '270', speed: 15, gust: 25 })).toBe('270@15G25KT');
			expect(formatWind({ direction: '180', speed: 8 })).toBe('180@8KT');
		});
		it('shows Calm for 0kt and — for missing', () => {
			expect(formatWind({ direction: '000', speed: 0 })).toBe('Calm');
			expect(formatWind(undefined)).toBe('—');
		});
	});

	describe('formatAltimeter', () => {
		it('formats inHg as a METAR group', () => {
			expect(formatAltimeter(29.92)).toBe('A2992');
			expect(formatAltimeter(30.01)).toBe('A3001');
		});
		it('shows — for missing', () => {
			expect(formatAltimeter(undefined)).toBe('—');
		});
	});

	describe('getFlightCategoryTextColor', () => {
		it('maps categories to text tokens', () => {
			expect(getFlightCategoryTextColor('VFR')).toBe('text-vfr');
			expect(getFlightCategoryTextColor('MVFR')).toBe('text-mvfr');
			expect(getFlightCategoryTextColor('IFR')).toBe('text-ifr');
			expect(getFlightCategoryTextColor('LIFR')).toBe('text-lifr');
		});
	});
});
