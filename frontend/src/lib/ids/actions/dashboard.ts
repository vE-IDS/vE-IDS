import { getDefaultDashboard, addPanel, validateConfig } from '../lib/dashboard';
import type { DashboardConfig } from '../types/dashboard.type';
import { readAirports } from '../types/airport';
const key = 'veids.dashboard.v1';
export function saveDashboard(config: DashboardConfig) {
	localStorage.setItem(key, JSON.stringify(config));
}
export function loadDashboard() {
	const defaults = getDefaultDashboard();
	try {
		const saved = localStorage.getItem(key);
		if (saved) return validateConfig(JSON.parse(saved));
		const airports = readAirports({
			airports: JSON.parse(localStorage.getItem('veids.airports') ?? '[]') as unknown
		});
		if (airports.length) {
			const migrated = addPanel(defaults, 'airport', { w: 4, h: 6, minW: 3, minH: 3 });
			migrated.panels[migrated.panels.length - 1].settings = { airports };
			return migrated;
		}
	} catch {
		return defaults;
	}
	return defaults;
}
