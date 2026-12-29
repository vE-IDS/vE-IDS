<script lang="ts">
	import Plus from '@lucide/svelte/icons/plus';
	import Timer from './Timer.svelte';
	import Airport from './Airport.svelte';
	import { readAirports } from '../types/airport';
	import type { DashboardPanel } from '../types/dashboard.type';
	let { panel, save }: { panel: DashboardPanel; save: (patch: Record<string, unknown>) => void } =
		$props();
	let input = $state('');
	const raw = $derived(panel.settings?.timers);
	const timers = $derived(
		Array.isArray(raw)
			? raw.filter((t): t is number => Number.isSafeInteger(t) && t > 0)
			: [120, 60, 45, 30]
	);
	const airports = $derived(readAirports(panel.settings));
	function add(event: SubmitEvent) {
		event.preventDefault();
		const value = input.trim().toUpperCase();
		if (panel.type === 'airport') {
			if (!/^[A-Z0-9]{3,4}$/.test(value)) return;
			if (!airports.some((a) => a.icao === value))
				save({ airports: [...airports, { icao: value, compact: false }] });
		} else {
			const parts = value.match(/^(\d+)(?::([0-5]?\d))?$/);
			if (!parts) return;
			const seconds = parts[2] ? Number(parts[1]) * 60 + Number(parts[2]) : Number(parts[1]);
			if (!Number.isSafeInteger(seconds) || !seconds) return;
			save({ timers: [...timers, seconds] });
		}
		input = '';
	}
</script>

{#if panel.type === 'notes'}
	<textarea
		class="no-scrollbar h-full w-full resize-none bg-transparent text-xs text-white outline-none"
		placeholder="Scratchpad…"
		value={typeof panel.settings?.text === 'string' ? panel.settings.text : ''}
		oninput={(e) => save({ text: e.currentTarget.value })}></textarea>
{:else}
	<div class="flex h-full flex-col gap-2">
		<form class="flex gap-1" onsubmit={add}>
			<input
				bind:value={input}
				maxlength={panel.type === 'airport' ? 4 : undefined}
				placeholder={panel.type === 'airport' ? 'Add ICAO…' : 'm:ss or sec'}
				class={[
					'h-8 min-w-0 flex-1 rounded-lg border bg-input/30 px-2.5 text-xs placeholder:text-muted-foreground',
					panel.type === 'airport' && 'uppercase'
				]}
			/>
			<button
				class="grid h-7 w-8 place-items-center rounded-lg bg-secondary hover:bg-accent"
				aria-label={'Add ' + panel.type}
			>
				<Plus size={14} />
			</button>
		</form>
		{#if panel.type === 'timer'}
			<div
				class="grid flex-1 gap-2"
				style="grid-template-columns:repeat(auto-fit,minmax(70px,1fr));grid-auto-rows:minmax(0,1fr);container-type:size"
			>
				{#each timers as seconds, i (seconds + '-' + i)}
					<Timer {seconds} remove={() => save({ timers: timers.filter((_, j) => j !== i) })} />
				{/each}
			</div>
		{:else}
			<div class="flex flex-col gap-1">
				{#each airports as entry (entry.icao)}
					<Airport
						{entry}
						toggle={() =>
							save({
								airports: airports.map((a) =>
									a.icao === entry.icao ? { ...a, compact: !entry.compact } : a
								)
							})}
						remove={() => save({ airports: airports.filter((a) => a.icao !== entry.icao) })}
					/>
				{:else}<p class="text-muted-foreground">Add an airport to see its ATIS &amp; weather.</p>
				{/each}
			</div>
		{/if}
	</div>
{/if}
