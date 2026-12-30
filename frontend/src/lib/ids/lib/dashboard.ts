import { z } from 'zod';
import type {
	Breakpoint,
	DashboardConfig,
	DashboardPanel,
	GridItem,
	PanelType
} from '../types/dashboard.type';

/** Registered panel types. Keep in sync with {@link PanelType} and the registry. */
export const PANEL_TYPES = ['timer', 'notes', 'airport'] as const;

/** Grid column counts per breakpoint. */
export const GRID_COLS: Record<Breakpoint, number> = { lg: 12, md: 8, sm: 4 };

/** Breakpoint min-widths (px). */
export const GRID_BREAKPOINTS: Record<Breakpoint, number> = { lg: 1200, md: 768, sm: 0 };

/** Height of a single grid row in pixels. */
export const GRID_ROW_HEIGHT = 64;

// ---------------------------------------------------------------------------
// Validation
// ---------------------------------------------------------------------------

const gridItemSchema: z.ZodType<GridItem> = z.object({
	i: z.string(),
	x: z.number().int().nonnegative(),
	y: z.number().int().nonnegative(),
	w: z.number().int().positive(),
	h: z.number().int().positive(),
	minW: z.number().int().positive().optional(),
	minH: z.number().int().positive().optional()
});

export const panelSchema: z.ZodType<DashboardPanel> = z.object({
	id: z.string(),
	type: z.enum(PANEL_TYPES),
	settings: z.record(z.string(), z.unknown()).optional()
});

const configSchema: z.ZodType<DashboardConfig> = z.object({
	version: z.literal(1),
	panels: z.array(panelSchema),
	layouts: z.object({
		lg: z.array(gridItemSchema),
		md: z.array(gridItemSchema).optional(),
		sm: z.array(gridItemSchema).optional()
	})
});

/**
 * Validate an untrusted value (a DB row's `config` Json, or client input) into a
 * {@link DashboardConfig}. On any mismatch — malformed, legacy, or `null` — this
 * returns a fresh copy of {@link DEFAULT_DASHBOARD} rather than throwing, so a bad
 * row can never crash the dashboard.
 */
export function validateConfig(raw: unknown): DashboardConfig {
	const result = configSchema.safeParse(raw);
	if (!result.success) {
		return getDefaultDashboard();
	}
	return result.data;
}

/**
 * Strict parse used on the write path: throws on invalid
 * data so we never persist garbage to the `Json` column.
 */
export function parseConfigStrict(raw: unknown): DashboardConfig {
	return configSchema.parse(raw);
}

// ---------------------------------------------------------------------------
// Default dashboard
// ---------------------------------------------------------------------------

/**
 * The seed dashboard used for new/unauthenticated users. Mirrors the panels the
 * IDS shipped with (a Timers panel plus a scratch Notes panel). Returned as a
 * deep copy so callers can freely mutate.
 */
export function getDefaultDashboard(): DashboardConfig {
	return {
		version: 1,
		panels: [
			{ id: 'timer-1', type: 'timer' },
			{ id: 'notes-1', type: 'notes' }
		],
		layouts: {
			lg: [
				{ i: 'timer-1', x: 0, y: 0, w: 3, h: 4, minW: 2, minH: 3 },
				{ i: 'notes-1', x: 3, y: 0, w: 4, h: 4, minW: 2, minH: 2 }
			]
		}
	};
}

/** Convenience constant; prefer {@link getDefaultDashboard} when you need a mutable copy. */
export const DEFAULT_DASHBOARD: DashboardConfig = getDefaultDashboard();

// ---------------------------------------------------------------------------
// Mutations (pure — return new configs, never mutate the input)
// ---------------------------------------------------------------------------

/**
 * Fold a grid change for one breakpoint back into
 * a {@link DashboardConfig}. Only the layout for the given breakpoint is replaced;
 * panels and other breakpoints are preserved.
 */
export function mergeLayoutChange(
	config: DashboardConfig,
	breakpoint: Breakpoint,
	layout: readonly GridItem[]
): DashboardConfig {
	const cleaned: GridItem[] = layout.map((item) => ({
		i: item.i,
		x: item.x,
		y: item.y,
		w: item.w,
		h: item.h,
		...(item.minW !== undefined ? { minW: item.minW } : {}),
		...(item.minH !== undefined ? { minH: item.minH } : {})
	}));

	return {
		...config,
		layouts: { ...config.layouts, [breakpoint]: cleaned }
	};
}

/**
 * Add a new panel of the given type, placing it at the bottom of the `lg` grid.
 * Returns a new config with a freshly-generated unique instance id.
 */
export function addPanel(
	config: DashboardConfig,
	type: PanelType,
	size: { w: number; h: number; minW?: number; minH?: number }
): DashboardConfig {
	const id = generatePanelId(config, type);
	const nextY = bottomOf(config.layouts.lg);

	const panel: DashboardPanel = { id, type };
	const item: GridItem = {
		i: id,
		x: 0,
		y: nextY,
		w: size.w,
		h: size.h,
		minW: size.minW,
		minH: size.minH
	};

	return {
		...config,
		panels: [...config.panels, panel],
		layouts: { ...config.layouts, lg: [...config.layouts.lg, item] }
	};
}

/** Remove a panel (and its grid items across every breakpoint) by instance id. */
export function removePanel(config: DashboardConfig, id: string): DashboardConfig {
	const filterItems = (items?: GridItem[]) => items?.filter((it) => it.i !== id);
	return {
		...config,
		panels: config.panels.filter((p) => p.id !== id),
		layouts: {
			lg: filterItems(config.layouts.lg) ?? [],
			...(config.layouts.md ? { md: filterItems(config.layouts.md) } : {}),
			...(config.layouts.sm ? { sm: filterItems(config.layouts.sm) } : {})
		}
	};
}

/** Shallow-merge a settings patch into a single panel, returning a new config. */
export function updatePanelSettings(
	config: DashboardConfig,
	id: string,
	patch: Record<string, unknown>
): DashboardConfig {
	return {
		...config,
		panels: config.panels.map((p) =>
			p.id === id ? { ...p, settings: { ...p.settings, ...patch } } : p
		)
	};
}

// ---------------------------------------------------------------------------
// Internal helpers
// ---------------------------------------------------------------------------

/** Lowest free row (max y+h) in a layout, i.e. where a new panel should drop. */
function bottomOf(items: GridItem[]): number {
	return items.reduce((max, it) => Math.max(max, it.y + it.h), 0);
}

/** Generate a unique `type-N` id not already present in the config. */
function generatePanelId(config: DashboardConfig, type: PanelType): string {
	const existing = new Set(config.panels.map((p) => p.id));
	let n = 1;
	while (existing.has(`${type}-${n}`)) n++;
	return `${type}-${n}`;
}
