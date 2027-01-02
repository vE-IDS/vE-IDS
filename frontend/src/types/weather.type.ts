export type FlightCategory = 'VFR' | 'MVFR' | 'IFR' | 'LIFR';

/** Decoded surface wind. */
export interface AirportWind {
	/** Direction in degrees as a 3-char string, or `VRB` for variable. */
	direction: string;
	/** Speed in knots. */
	speed: number;
	/** Gust in knots, if reported. */
	gust?: number;
}

/**
 * Combined ATIS + METAR view of one airport. When no ATIS is online, the ATIS
 * fields are empty and only the METAR-derived data is present (the fallback).
 */
export interface AirportWeather {
	/** ICAO identifier, upper-cased (e.g. `KATL`). */
	icao: string;
	/** Human-readable airport name, if resolved. */
	airportName?: string;
	/** Whether a VATSIM ATIS position is online for this airport. */
	atisAvailable: boolean;
	/** The ATIS information letter (A–Z), if an ATIS is online. */
	atisLetter?: string;
	/** Full concatenated ATIS text; `undefined` in the METAR-only fallback. */
	atisText?: string;
	/** Raw METAR string (may be empty if the METAR lookup failed). */
	metar: string;
	/** Derived from the METAR, then ATIS text; `undefined` when neither is conclusive. */
	flightCategory?: FlightCategory;
	/** Surface wind, if parseable. */
	wind?: AirportWind;
	/** Altimeter setting in inHg, if parseable. */
	altimeter?: number;
}
