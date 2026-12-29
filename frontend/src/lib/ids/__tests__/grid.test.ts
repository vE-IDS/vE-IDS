import { describe, it, expect } from 'vitest';
import { getDefaultDashboard, addPanel, mergeLayoutChange } from '../lib/dashboard';
import { compact, layoutFor, panels } from '../lib/grid';

describe('Svelte dashboard grid', () => {
	it('reflows onto four columns without changing desktop positions', () => {
		const config = getDefaultDashboard();
		expect(layoutFor(config, 'sm')).toMatchObject([
			{ x: 0, y: 0, w: 3 },
			{ x: 0, y: 4, w: 4 }
		]);
		expect(layoutFor(config, 'lg')).toMatchObject([
			{ x: 0, y: 0 },
			{ x: 3, y: 0 }
		]);
	});
	it('pushes a colliding panel below the resized panel', () => {
		const cells = layoutFor(getDefaultDashboard(), 'lg');
		const resized = compact(cells, { ...cells[0], w: 5, h: 6 });
		expect(resized[1].y).toBe(6);
		expect(compact(resized, { ...resized[0], w: 3 })[1].y).toBe(0);
	});
	it('includes a newly added airport on an existing mobile layout', () => {
		const seed = getDefaultDashboard();
		const mobile = mergeLayoutChange(seed, 'sm', layoutFor(seed, 'sm'));
		const config = addPanel(mobile, 'airport', panels.airport);
		expect(layoutFor(config, 'sm')).toContainEqual(
			expect.objectContaining({ i: 'airport-1', x: 0, y: 8 })
		);
	});
});
