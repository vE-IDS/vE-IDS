import { describe, it, expect } from 'vitest';
import {
	addPanel,
	DEFAULT_DASHBOARD,
	getDefaultDashboard,
	mergeLayoutChange,
	removePanel,
	updatePanelSettings,
	validateConfig
} from '../lib/dashboard';
import type { DashboardConfig } from '../types/dashboard.type';

describe('dashboard config helpers', () => {
	describe('validateConfig', () => {
		it('accepts a valid config unchanged', () => {
			const cfg = getDefaultDashboard();
			expect(validateConfig(cfg)).toEqual(cfg);
		});

		it('falls back to the default for null / non-objects', () => {
			expect(validateConfig(null)).toEqual(DEFAULT_DASHBOARD);
			expect(validateConfig('nope')).toEqual(DEFAULT_DASHBOARD);
			expect(validateConfig(undefined)).toEqual(DEFAULT_DASHBOARD);
		});

		it('falls back for malformed shapes (missing layouts, bad types)', () => {
			expect(validateConfig({ version: 1, panels: [] })).toEqual(DEFAULT_DASHBOARD);
			expect(
				validateConfig({
					version: 1,
					panels: [{ id: 'x', type: 'timer' }],
					layouts: { lg: [{ i: 'x', x: 'a', y: 0, w: 1, h: 1 }] }
				})
			).toEqual(DEFAULT_DASHBOARD);
		});

		it('falls back for a legacy/unknown panel type', () => {
			const legacy = {
				version: 1,
				panels: [{ id: 'old-1', type: 'weather-radar' }],
				layouts: { lg: [{ i: 'old-1', x: 0, y: 0, w: 2, h: 2 }] }
			};
			expect(validateConfig(legacy)).toEqual(DEFAULT_DASHBOARD);
		});

		it('rejects an unsupported version', () => {
			const future = { ...getDefaultDashboard(), version: 2 };
			expect(validateConfig(future)).toEqual(DEFAULT_DASHBOARD);
		});
	});

	describe('DEFAULT_DASHBOARD', () => {
		it('passes its own validator', () => {
			expect(validateConfig(DEFAULT_DASHBOARD)).toEqual(DEFAULT_DASHBOARD);
		});

		it('getDefaultDashboard returns independent copies', () => {
			const a = getDefaultDashboard();
			const b = getDefaultDashboard();
			a.panels.push({ id: 'z', type: 'notes' });
			expect(b.panels).toHaveLength(2);
		});
	});

	describe('mergeLayoutChange', () => {
		it('replaces only the given breakpoint and strips extra fields', () => {
			const cfg = getDefaultDashboard();
			const next = mergeLayoutChange(cfg, 'lg', [
				{ i: 'timer-1', x: 5, y: 5, w: 4, h: 4, moved: true } as never
			]);
			expect(next.layouts.lg).toEqual([{ i: 'timer-1', x: 5, y: 5, w: 4, h: 4 }]);
			// original is untouched (pure)
			expect(cfg.layouts.lg).not.toEqual(next.layouts.lg);
			// panels preserved
			expect(next.panels).toEqual(cfg.panels);
		});
	});

	describe('addPanel / removePanel', () => {
		it('adds a panel with a unique id and a grid item', () => {
			const cfg = getDefaultDashboard();
			const next = addPanel(cfg, 'notes', { w: 4, h: 4 });
			expect(next.panels).toHaveLength(3);
			const added = next.panels[next.panels.length - 1];
			expect(added.type).toBe('notes');
			expect(added.id).toBe('notes-2'); // notes-1 already exists in default
			expect(next.layouts.lg.some((it) => it.i === added.id)).toBe(true);
		});

		it('removes a panel and its grid items', () => {
			const cfg = getDefaultDashboard();
			const next = removePanel(cfg, 'timer-1');
			expect(next.panels.some((p) => p.id === 'timer-1')).toBe(false);
			expect(next.layouts.lg.some((it) => it.i === 'timer-1')).toBe(false);
		});
	});

	describe('updatePanelSettings', () => {
		it('shallow-merges settings for the target panel only', () => {
			const cfg: DashboardConfig = getDefaultDashboard();
			const next = updatePanelSettings(cfg, 'notes-1', { text: 'hello' });
			expect(next.panels.find((p) => p.id === 'notes-1')?.settings).toEqual({ text: 'hello' });
			expect(next.panels.find((p) => p.id === 'timer-1')?.settings).toBeUndefined();
		});
	});
});
