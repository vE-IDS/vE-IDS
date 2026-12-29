import type { DashboardConfig, GridItem, Breakpoint } from '../types/dashboard.type';
import { GRID_COLS } from './dashboard';

export const panels = {
	timer: { title: 'Timers', w: 3, h: 4, minW: 2, minH: 3 },
	notes: { title: 'Notes', w: 4, h: 4, minW: 2, minH: 2 },
	airport: { title: 'Airports', w: 4, h: 6, minW: 3, minH: 3 }
};

export function layoutFor(config: DashboardConfig, bp: Breakpoint) {
	const cols = GRID_COLS[bp];
	const layout = config.layouts[bp] ?? [];
	return compact(
		config.layouts.lg.map((base) => {
			const item = layout.find((cell) => cell.i === base.i) ?? base;
			const w = Math.min(cols, item.w);
			return { ...item, w, x: Math.min(item.x, cols - w) };
		})
	);
}

// Pack vertically. The panel under the pointer takes priority on collision.
export function compact(items: GridItem[], active?: GridItem) {
	const placed: GridItem[] = [];
	const sorted = items
		.map((item) => (item.i === active?.i ? active : item))
		.sort((a, b) => a.y - b.y || Number(b === active) - Number(a === active) || a.x - b.x);
	for (const item of sorted) {
		let y = 0;
		for (const other of placed) {
			if (other.x < item.x + item.w && item.x < other.x + other.w)
				y = Math.max(y, other.y + other.h);
		}
		placed.push({ ...item, y });
	}
	return placed;
}
