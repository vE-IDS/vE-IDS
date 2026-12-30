import type { SerializedDockview } from 'dockview';
import { z } from 'zod';
import { panelSchema } from '../lib/dashboard';

const schema = z.object({
	version: z.literal(1),
	panels: z.array(panelSchema),
	layout: z.custom<SerializedDockview>((value) =>
		Boolean(value && typeof value === 'object' && 'grid' in value && 'panels' in value)
	)
});

export type Workspace = z.infer<typeof schema>;

export function loadWorkspace(cid: string): Workspace | null {
	const raw = localStorage.getItem('veids.workspace.v1.' + cid);
	if (!raw) return null;
	const workspace = schema.parse(JSON.parse(raw));
	const ids = new Set(workspace.panels.map((panel) => panel.id));
	const layoutIds = Object.keys(workspace.layout.panels);
	if (
		ids.size !== workspace.panels.length ||
		ids.size !== layoutIds.length ||
		layoutIds.some((id) => !ids.has(id))
	)
		throw Error('Inconsistent workspace');
	return workspace;
}

export function saveWorkspace(cid: string, workspace: Workspace) {
	localStorage.setItem('veids.workspace.v1.' + cid, JSON.stringify(workspace));
}
