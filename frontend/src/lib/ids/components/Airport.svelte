<script lang="ts">
	import { onMount } from 'svelte';
	import X from '@lucide/svelte/icons/x';
	import Info from '@lucide/svelte/icons/info';
	import { subscribe, getAirportWeather } from '../actions/weather';
	import { getFlightCategoryColor, getFlightCategoryTextColor, parseAtis } from '../../atisParser';
	import { formatWind, formatAltimeter } from '../../weather';
	import type { AirportEntry } from '../types/airport';
	let { entry, toggle, remove }: { entry: AirportEntry; toggle: () => void; remove: () => void } =
		$props();
	let data = $state<Awaited<ReturnType<typeof getAirportWeather>>>();
	let error = $state('');
	const runways = $derived(data?.atisText ? parseAtis(data.atisText).runways : null);
	onMount(() => {
		let request = 0;
		async function load() {
			const current = ++request;
			try {
				const result = await getAirportWeather(entry.icao);
				if (current !== request) return;
				data = result;
				error = result.feedAvailable ? '' : 'VATSIM feed unavailable';
			} catch {
				if (current === request) error = 'Refresh failed.';
			}
		}
		void load();
		const timer = setInterval(() => void load(), 60000);
		const unsubscribe = subscribe(entry.icao, () => void load());
		return () => {
			request++;
			unsubscribe();
			clearInterval(timer);
		};
	});
</script>

<div class="flex flex-col gap-1 bg-secondary p-2">
	<div class="flex items-center gap-2">
		<span class="text-sm font-semibold">{entry.icao}</span>
		<button
			class="ml-auto flex items-center gap-1 text-[11px] text-muted-foreground"
			role="switch"
			aria-checked={entry.compact}
			onclick={toggle}
		>
			Compact
			<span
				class={[
					'flex h-3.5 w-6 rounded-full p-px',
					entry.compact ? 'justify-end bg-primary' : 'bg-gray'
				]}
			>
				<span class="size-3 rounded-full bg-white"></span>
			</span>
		</button>
		<button
			aria-label={'Remove ' + entry.icao}
			onclick={remove}
			class="rounded p-0.5 text-white/60 hover:bg-black/40 hover:text-white"
		>
			<X size={14} />
		</button>
	</div>
	{#if error}<p role="alert" class="text-amber-300">{error}</p>{/if}
	{#if entry.compact}
		<div class="flex items-center gap-3 text-xs text-muted-foreground">
			{#if data?.atisLetter}<strong class={getFlightCategoryTextColor(data.flightCategory)}>
					{data.atisLetter}
				</strong>{/if}
			<span>{formatWind(data?.wind)}</span><span>{formatAltimeter(data?.altimeter)}</span>
		</div>
	{:else}
		<div class="flex gap-x-2.5">
			<div
				class={[
					'flex size-16 shrink-0 items-center justify-center drop-shadow-md drop-shadow-black',
					data?.atisAvailable ? getFlightCategoryColor(data.flightCategory) : 'bg-gray'
				]}
			>
				<h3 class="text-4xl font-normal">{data?.atisLetter ?? '—'}</h3>
			</div>
			<div class="flex min-w-0 flex-1 flex-col break-words">
				{#if data}
					<span class="text-xs text-muted-foreground">{data.airportName ?? ''}</span>
					{#if !data.atisAvailable}<span class="text-xs text-muted-foreground">
							No ATIS on VATSIM — METAR only
						</span>{/if}
					<h6 class="mb-2 w-9/10">{data.metar || 'METAR unavailable'}</h6>
					{#if runways}
						<div class="flex flex-wrap gap-x-10">
							{#each [runways.departureRunways, runways.landingRunways] as list, i (i)}
								{#if list.length}<div>
										<p class="mb-0.5 font-bold">{i ? 'Arriving' : 'Departing'}</p>
										<div class="flex gap-x-2">
											{#each list as r (r)}<p class="approach-box py-0.5">{r}</p>{/each}
										</div>
									</div>{/if}
							{/each}
						</div>
					{/if}
					<details>
						<summary
							class="mt-1 flex w-max cursor-pointer items-center gap-1 text-xs text-muted-foreground hover:text-white"
						>
							<Info size={16} /> Airport info
						</summary>
						<p>{data.flightCategory ?? 'Category unknown'} {data.atisText ?? ''}</p>
					</details>
				{:else if !error}<p class="text-muted-foreground">Loading…</p>{/if}
			</div>
		</div>
	{/if}
</div>
