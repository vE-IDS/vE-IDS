<script lang="ts">
	import { SvelteMap } from 'svelte/reactivity';
	import { mount, onMount, unmount } from 'svelte';
	import { createDockview, themeDark, type DockviewApi, type IDockviewPanel } from 'dockview';
	import 'dockview/dist/styles/dockview.css';
	import Plus from '@lucide/svelte/icons/plus';
	import Pencil from '@lucide/svelte/icons/pencil';
	import Maximize from '@lucide/svelte/icons/maximize';
	import PanelsTopLeft from '@lucide/svelte/icons/panels-top-left';
	import Copy from '@lucide/svelte/icons/copy';
	import { loadDashboard } from '../actions/dashboard';
	import { loadWorkspace, saveWorkspace } from '../actions/workstation';
	import { PANEL_TYPES } from '../lib/dashboard';
	import { panels } from '../lib/grid';
	import type { DashboardPanel, PanelType } from '../types/dashboard.type';
	import Content from './Content.svelte';
	import { Save } from '@lucide/svelte';

	let { cid }: { cid: string } = $props();
	let host: HTMLDivElement;
	let dock: DockviewApi;
	let active = $state.raw<IDockviewPanel>();
	let maximized = $state(false);
	let status = $state('');
	let dialog: HTMLDialogElement;
	let title = $state('');
	let editing: IDockviewPanel;
	const models = new SvelteMap<string, DashboardPanel>();
	let pending: ReturnType<typeof setTimeout> | undefined;

	function persist() {
		clearTimeout(pending);
		pending = undefined;
		try {
			const layout = dock.toJSON();
			const items = Object.keys(layout.panels).map((id) => {
				const model = models.get(id);
				if (!model) throw Error('Missing panel');
				return model;
			});
			saveWorkspace(cid, { version: 1, layout, panels: items });
			for (const id of models.keys()) if (!Object.hasOwn(layout.panels, id)) models.delete(id);
			status = 'Saved locally';
		} catch {
			status = 'Unable to save layout';
		}
	}
	function schedule() {
		clearTimeout(pending);
		pending = setTimeout(persist, 200);
	}
	function insert(panel: DashboardPanel, split = false) {
		models.set(panel.id, panel);
		const referencePanel = dock.activePanel;
		dock.addPanel({
			id: panel.id,
			component: panel.type,
			title: panels[panel.type].title,
			position: referencePanel
				? { referencePanel, direction: split ? 'right' : 'within' }
				: undefined
		});
	}
	function add(type: PanelType) {
		insert({ id: crypto.randomUUID(), type });
	}
	function rename(panel: IDockviewPanel) {
		editing = panel;
		title = panel.title ?? '';
		dialog.showModal();
		dialog.querySelector('input')?.select();
	}
	function arrange() {
		if (dock.hasMaximizedGroup()) dock.exitMaximizedGroup();
		const items = [...dock.panels];
		const first = items[0];
		if (!first) return;
		for (const item of items.slice(1)) {
			item.api.moveTo({ group: first.group, position: 'center' });
		}
		if (items[1]) items[1].api.moveTo({ group: first.group, position: 'right' });
		if (items[2]) items[2].api.moveTo({ group: items[1].group, position: 'bottom' });
		first.api.setActive();
		schedule();
	}

	onMount(() => {
		dock = createDockview(host, {
			theme: themeDark,
			createComponent({ id }) {
				const source = models.get(id);
				if (!source) throw Error('Unknown panel');
				const panel = $state(source);
				const element = document.createElement('div');
				element.className = 'h-full overflow-auto bg-mid-gray p-3 text-sm';
				const instance = mount(Content, {
					target: element,
					props: {
						panel,
						save(patch: Record<string, unknown>) {
							panel.settings = { ...panel.settings, ...patch };
							schedule();
						}
					}
				});
				models.set(id, panel);
				return {
					element,
					init() {},
					dispose() {
						void unmount(instance);
					}
				};
			}
		});
		let restored = false;
		try {
			const saved = loadWorkspace(cid);
			if (saved) {
				for (const item of saved.panels) models.set(item.id, item);
				dock.fromJSON(saved.layout);
				restored = true;
				status = 'Saved locally';
			}
		} catch {
			dock.clear();
			models.clear();
			status = 'Could not restore layout';
		}
		if (!restored) {
			const items = loadDashboard().panels;
			if (!items.some((item) => item.type === 'airport'))
				items.unshift({ id: 'airport-1', type: 'airport' });
			for (const item of items) insert(item, dock.panels.length === 1);
			if (items[2])
				dock
					.getPanel(items[2].id)
					?.api.moveTo({ group: dock.getPanel(items[1].id)?.group, position: 'bottom' });
			dock.getPanel(items[0].id)?.api.setActive();
		}
		function sync() {
			active = dock.activePanel;
			maximized = dock.hasMaximizedGroup();
		}
		sync();
		const subscriptions = [
			dock.onDidLayoutChange(schedule),
			dock.onDidActivePanelChange(sync),
			dock.onDidMaximizedGroupChange(sync)
		];
		function flush() {
			if (pending !== undefined) persist();
		}
		window.addEventListener('pagehide', flush);
		return () => {
			window.removeEventListener('pagehide', flush);
			for (const sub of subscriptions) sub.dispose();
			flush();
			dock.dispose();
		};
	});
</script>

<div class="tools">
	<span class="text-muted-foreground">Add tab</span>
	{#each PANEL_TYPES as type (type)}
		<button onclick={() => add(type)}><Plus size={13} />{panels[type].title}</button>
	{/each}
	<span class="mx-1 h-4 border-l"></span>
	<button disabled={!active} onclick={() => active && rename(active)}>
		<Pencil size={13} /> Rename
	</button>
	<button disabled={!active} onclick={() => active && dock.addFloatingGroup(active)}>
		<Copy size={13} /> Float
	</button>
	<button
		disabled={!active}
		onclick={() => (maximized ? dock.exitMaximizedGroup() : active && dock.maximizeGroup(active))}
	>
		<Maximize size={13} />{maximized ? 'Restore' : 'Maximize'}
	</button>
	<button disabled={!active} onclick={arrange} title="Rearrange tabs into a standard split layout">
		<PanelsTopLeft size={13} /> Reset layout
	</button>
	<button disabled={!active} onclick={arrange} title="Rearrange tabs into a standard split layout">
		<Save size={13} /> Save layout
	</button>

	<span class="ml-auto text-muted-foreground" role="status">{status}</span>
</div>
<div class="relative min-h-0 flex-1">
	<div class="absolute inset-0" bind:this={host}></div>
	{#if !active}<p
			class="pointer-events-none absolute inset-0 grid place-items-center text-sm text-muted-foreground"
		>
			Add a tab above to begin.
		</p>{/if}
</div>
<dialog
	bind:this={dialog}
	class="m-auto rounded-lg border bg-mid-gray p-4 text-white backdrop:bg-black/60"
>
	<form
		onsubmit={(event) => {
			event.preventDefault();
			if (!title.trim()) return;
			editing.api.setTitle(title.trim());
			dialog.close();
			schedule();
		}}
	>
		<label class="text-sm">
			Panel name
			<input
				class="mt-2 block rounded border bg-dark-gray px-3 py-2"
				maxlength="60"
				required
				bind:value={title}
			/>
		</label>
		<div class="mt-4 flex justify-end gap-3 text-sm">
			<button type="button" onclick={() => dialog.close()}>Cancel</button>
			<button class="rounded bg-primary px-3 py-1" disabled={!title.trim()}>Rename</button>
		</div>
	</form>
</dialog>

<style>
	.tools {
		display: flex;
		align-items: center;
		gap: 0.3rem;
		padding: 0.4rem 0.75rem;
		overflow-x: auto;
		white-space: nowrap;
		font-size: 0.75rem;
		background: #101010;
	}
	.tools button {
		display: flex;
		align-items: center;
		gap: 0.35rem;
		padding: 0.35rem 0.55rem;
		border-radius: 0.3rem;
		background: #242424;
	}
	.tools button:hover {
		background: #383838;
	}
	.tools button:disabled {
		opacity: 0.45;
	}
	:global(.dockview-theme-dark) {
		--dv-group-view-background-color: #141414;
		--dv-tabs-and-actions-container-background-color: #101010;
		--dv-activegroup-visiblepanel-tab-background-color: #25374c;
		--dv-activegroup-visiblepanel-tab-color: #e0f2fe;
		--dv-separator-border: #404040;
	}
</style>
