export type PanelType = 'timer' | 'notes' | 'airport';

export type Breakpoint = 'lg' | 'md' | 'sm';

export interface DashboardPanel {
	id: string;
	type: PanelType;
	settings?: Record<string, unknown>;
}

export interface GridItem {
	i: string;
	x: number;
	y: number;
	w: number;
	h: number;
	minW?: number;
	minH?: number;
}

export interface ResponsiveLayout {
	lg: GridItem[];
	md?: GridItem[];
	sm?: GridItem[];
}

export interface DashboardConfig {
	version: 1;
	panels: DashboardPanel[];
	layouts: ResponsiveLayout;
}
