<script lang="ts">
	import X from '@lucide/svelte/icons/x';
	import {
		GRID_COLS,
		GRID_BREAKPOINTS,
		GRID_ROW_HEIGHT,
		mergeLayoutChange,
		removePanel,
		updatePanelSettings
	} from '../lib/dashboard';
	import { panels, layoutFor, compact } from '../lib/grid';
	import type { DashboardConfig, GridItem } from '../types/dashboard.type';
	import Content from './Content.svelte';
	let { config, save }: { config: DashboardConfig; save: (next: DashboardConfig) => void } =
		$props();
	let width = $state(0);
	let grid: HTMLDivElement;
	const bp = $derived(
		width >= GRID_BREAKPOINTS.lg ? 'lg' : width >= GRID_BREAKPOINTS.md ? 'md' : 'sm'
	);
	const cols = $derived(GRID_COLS[bp]);
	const column = $derived(width / cols);
	const row = GRID_ROW_HEIGHT + 8;
	const layout = $derived(layoutFor(config, bp));
	type Drag = {
		item: GridItem;
		resize: boolean;
		startX: number;
		startY: number;
		dx: number;
		dy: number;
		pointer: number;
	};
	let drag = $state<Drag>();
	function start(e: PointerEvent, item: GridItem, resize = false) {
		if (e.button !== 0 || drag) return;
		const target = e.currentTarget as HTMLElement;
		target.setPointerCapture(e.pointerId);
		drag = {
			item,
			resize,
			startX: e.clientX,
			startY: e.clientY + grid.scrollTop,
			dx: 0,
			dy: 0,
			pointer: e.pointerId
		};
	}
	function move(e: PointerEvent) {
		if (!drag || drag.pointer !== e.pointerId) return;
		drag.dx = e.clientX - drag.startX;
		drag.dy = e.clientY + grid.scrollTop - drag.startY;
	}
	function shift(item: GridItem, resize: boolean, x: number, y: number) {
		if (resize)
			return {
				...item,
				w: Math.min(cols - item.x, Math.max(item.minW ?? 1, item.w + x)),
				h: Math.max(item.minH ?? 1, item.h + y)
			};
		return {
			...item,
			x: Math.min(cols - item.w, Math.max(0, item.x + x)),
			y: Math.max(0, item.y + y)
		};
	}
	const preview = $derived(
		drag
			? compact(
					layout,
					shift(drag.item, drag.resize, Math.round(drag.dx / column), Math.round(drag.dy / row))
				)
			: layout
	);
	function end(e: PointerEvent) {
		if (!drag || drag.pointer !== e.pointerId) return;
		if (drag.dx || drag.dy) save(mergeLayoutChange(config, bp, preview));
		drag = undefined;
	}
	function keyboard(e: KeyboardEvent, item: GridItem, resize = false) {
		const delta: Record<string, [number, number]> = {
			ArrowLeft: [-1, 0],
			ArrowRight: [1, 0],
			ArrowUp: [0, -1],
			ArrowDown: [0, 1]
		};
		if (e.key === 'Escape') drag = undefined;
		if (!delta[e.key]) return;
		e.preventDefault();
		save(mergeLayoutChange(config, bp, compact(layout, shift(item, resize, ...delta[e.key]))));
	}
	function position(item: GridItem) {
		return (
			'left:' +
			(4 + item.x * column) +
			'px;top:' +
			(4 + item.y * row) +
			'px;width:' +
			(item.w * column - 8) +
			'px;height:' +
			(item.h * row - 8) +
			'px'
		);
	}
</script>

<div
	class="panel no-scrollbar relative min-h-0 flex-1 overflow-x-hidden"
	bind:this={grid}
	bind:clientWidth={width}
>
	{#each config.panels as panel (panel.id)}
		{const item = $derived(preview.find((cell) => cell.i === panel.id))}
		{const title = $derived(panels[panel.type].title)}
		{#if item}
			{const active = $derived(drag?.item.i === panel.id ? drag : undefined)}
			{#if active}<div class="absolute rounded-sm bg-primary/25" style={position(item)}></div>{/if}
			<section
				class={[
					'absolute flex flex-col overflow-hidden border border-gray bg-black',
					!!active && 'z-30'
				]}
				style={position(
					active ? shift(active.item, active.resize, active.dx / column, active.dy / row) : item
				)}
			>
				<div class="flex items-center justify-between bg-gray px-2 py-1">
					<button
						class="panel-drag-handle flex-1 cursor-move touch-none text-left text-sm font-semibold select-none"
						aria-label={'Move ' + title}
						onpointerdown={(e) => start(e, item)}
						onpointermove={move}
						onpointerup={end}
						onlostpointercapture={() => (drag = undefined)}
						onkeydown={(e) => keyboard(e, item)}
					>
						{title.toUpperCase()}
					</button>
					<button
						aria-label={'Remove ' + title + ' panel'}
						onclick={() => save(removePanel(config, panel.id))}
						class="rounded p-0.5 text-white/70 hover:bg-black/40 hover:text-white"
					>
						<X size={14} />
					</button>
				</div>
				<div class="min-h-0 flex-1 overflow-auto p-1">
					<Content
						{panel}
						save={(patch: Record<string, unknown>) =>
							save(updatePanelSettings(config, panel.id, patch))}
					/>
				</div>
				<button
					class="resize-handle absolute right-0 bottom-0 size-5 cursor-se-resize touch-none"
					aria-label={'Resize ' + title}
					onpointerdown={(e) => start(e, item, true)}
					onpointermove={move}
					onpointerup={end}
					onlostpointercapture={() => (drag = undefined)}
					onkeydown={(e) => keyboard(e, item, true)}
				></button>
			</section>
		{/if}
	{/each}
</div>

<style>
	.resize-handle::after {
		content: '';
		position: absolute;
		bottom: 3px;
		right: 3px;
		width: 7px;
		height: 7px;
		border: solid var(--muted-foreground);
		border-width: 0 2px 2px;
	}
</style>
