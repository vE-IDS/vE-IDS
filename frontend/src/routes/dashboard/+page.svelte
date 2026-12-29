<script lang="ts">
	import { SvelteSet } from 'svelte/reactivity';
	import { onMount } from 'svelte';
	import { api, apiOrigin } from '../../lib/api.js';
	import { io } from 'socket.io-client';
	import { buildAirportWeather, formatWind, formatAltimeter } from '../../lib/weather.js';
	import {
		getFlightCategoryColor,
		getFlightCategoryTextColor,
		parseAtis
	} from '../../lib/atisParser.js';

	type Entry = { icao: string; compact: boolean };
	type Session = {
		configured: boolean;
		user: { firstName: string; lastName: string; cid: string } | null;
	};
	type Report = ReturnType<typeof buildAirportWeather> & { feedAvailable: boolean };
	let airports = $state<Entry[]>([]);
	let reports = $state<Record<string, Report>>({});
	let failures = $state<Record<string, boolean>>({});
	let session = $state<Session>();
	let connected = $state(false);
	let message = $state('');
	let input = $state('');
	const pending = new SvelteSet<string>();
	const valid = /^[A-Z0-9]{3,4}$/;
	const storage = 'veids.airports';

	async function refresh(icao: string) {
		if (pending.has(icao)) return;
		pending.add(icao);
		try {
			const response = await api('atis/' + icao);
			if (!response.ok) throw Error();
			const raw = (await response.json()) as Parameters<typeof buildAirportWeather>[0] & {
				feedAvailable: boolean;
			};
			reports[icao] = { ...buildAirportWeather(raw), feedAvailable: raw.feedAvailable };
			failures[icao] = false;
		} catch {
			failures[icao] = true;
		} finally {
			pending.delete(icao);
		}
	}
	function save() {
		try {
			localStorage.setItem(storage, JSON.stringify(airports));
		} catch {
			message = 'Unable to save airports on this device.';
		}
	}
	function add(event: SubmitEvent) {
		event.preventDefault();
		const icao = input.trim().toUpperCase();
		if (!valid.test(icao)) return;
		if (!airports.some((a) => a.icao === icao)) {
			airports.push({ icao, compact: false });
			save();
			void refresh(icao);
		}
		input = '';
	}
	async function logout() {
		try {
			const res = await api('auth/logout', { method: 'POST' });
			if (!res.ok) throw Error();
			session = { user: null, configured: true };
		} catch {
			message = 'Sign out failed. Try again.';
		}
	}
	onMount(() => {
		if (new URLSearchParams(location.search).has('error'))
			message = 'VATSIM sign-in failed or was cancelled.';
		api('auth/session')
			.then((res) => {
				if (!res.ok) throw Error();
				return res.json() as Promise<Session>;
			})
			.then((data) => (session = data))
			.catch(() => (message = 'Account service unavailable.'));
		try {
			const saved = JSON.parse(localStorage.getItem(storage) ?? '[]') as Entry[];
			airports = saved.filter(
				(a, i) => valid.test(a.icao) && saved.findIndex((b) => b.icao === a.icao) === i
			);
		} catch {
			airports = [];
		}
		const update = (ids?: string[]) =>
			airports.forEach((a) => {
				if (!ids || ids.includes(a.icao)) void refresh(a.icao);
			});
		update();
		const socket = io(apiOrigin, { withCredentials: true });
		socket.on('connect', () => {
			connected = true;
			update();
		});
		socket.on('disconnect', () => (connected = false));
		socket.on('atis:changed', update);
		const timer = setInterval(update, 60000);
		return () => {
			clearInterval(timer);
			socket.disconnect();
		};
	});
</script>

<svelte:head><title>Airports · vE-IDS</title></svelte:head>
<header class="border-b bg-card">
	<div class="mx-auto flex max-w-3xl flex-wrap items-center gap-4 p-4 text-sm">
		<strong class="text-xl tracking-tight">vE-IDS</strong>
		<span class="text-xs text-muted-foreground" role="status">
			<span class={connected ? 'text-green-400' : 'text-amber-400'}>●</span>
			{connected ? 'Connected' : 'Polling'}
		</span>
		<div class="ml-auto flex items-center gap-3">
			{#if session?.user}
				<span>{session.user.firstName} {session.user.lastName} · {session.user.cid}</span><button
					onclick={logout}
				>
					Sign out
				</button>
			{:else if session?.configured}
				<form action={apiOrigin + '/api/auth/login'} method="get" data-sveltekit-reload>
					<button class="rounded bg-primary px-3 py-2"> Sign in with VATSIM </button>
				</form>
			{:else if session}<span class="text-xs text-muted-foreground">
					VATSIM sign-in unconfigured
				</span>{/if}
		</div>
	</div>
</header>
<main class="mx-auto max-w-3xl p-4">
	{#if message}<p role="alert" class="mb-4 text-amber-300">{message}</p>{/if}
	<div class="my-5 flex flex-wrap items-center justify-between gap-3">
		<h1 class="text-xl">ATIS &amp; weather</h1>
		<form onsubmit={add} class="flex gap-2">
			<input
				class="w-32 rounded border bg-card px-3 py-2 text-sm uppercase"
				aria-label="Airport identifier"
				required
				pattern={'[a-zA-Z0-9]{3,4}'}
				maxlength="4"
				placeholder="ICAO"
				bind:value={input}
			/>
			<button class="rounded bg-primary px-4 text-sm font-semibold">Add airport</button>
		</form>
	</div>
	{#each airports as entry (entry.icao)}
		{const id = $derived(entry.icao)}
		{const data = $derived(reports[id])}
		<section class="mb-2 rounded bg-secondary p-3">
			<div class="mb-2 flex items-center gap-3">
				<h2 class="text-sm font-bold">{id}</h2>
				<label class="ml-auto text-xs text-muted-foreground">
					<input
						type="checkbox"
						checked={entry.compact}
						onchange={(event) => {
							entry.compact = event.currentTarget.checked;
							save();
						}}
					/> Compact
				</label>
				<button
					class="px-1"
					aria-label={'Remove ' + id}
					onclick={() => {
						airports = airports.filter((a) => a.icao !== id);
						save();
					}}
				>
					×
				</button>
			</div>
			{#if failures[id]}<p role="alert" class="text-amber-300">
					Refresh failed. {data ? 'Showing the last report.' : ''}
				</p>{/if}
			{#if data}
				{#if !data.feedAvailable}<p class="text-amber-300">VATSIM feed unavailable</p>{/if}
				{#if entry.compact}
					<div class="flex gap-3 text-xs">
						{#if data.atisLetter}<strong class={getFlightCategoryTextColor(data.flightCategory)}>
								{data.atisLetter}
							</strong>{/if}
						{formatWind(data.wind)} · {formatAltimeter(data.altimeter)}
					</div>
				{:else}
					{const runways = $derived(data.atisText ? parseAtis(data.atisText).runways : null)}
					<div class="flex gap-3">
						<div
							class={[
								'grid size-16 shrink-0 place-items-center text-4xl drop-shadow-md',
								data.atisAvailable ? getFlightCategoryColor(data.flightCategory) : 'bg-gray'
							]}
						>
							{data.atisLetter ?? '—'}
						</div>
						<div class="min-w-0 text-xs break-words">
							<div class="text-muted-foreground">
								{data.airportName ?? ''}
								{data.metar ? data.flightCategory : ''}
							</div>
							{#if !data.atisAvailable && data.feedAvailable}<div class="text-muted-foreground">
									No ATIS on VATSIM
								</div>{/if}
							<p>{data.metar || 'METAR unavailable'}</p>
							{#if runways}
								<div class="mt-2 flex flex-wrap gap-10">
									{#each [runways.departureRunways, runways.landingRunways] as list, i (i)}
										{#if list.length}<div>
												<strong>{i ? 'Arriving' : 'Departing'}</strong>
												<div class="flex gap-2">
													{#each list as runway (runway)}<span class="bg-primary px-1 py-0.5">
															{runway}
														</span>{/each}
												</div>
											</div>{/if}
									{/each}
								</div>
								<details class="mt-2">
									<summary class="cursor-pointer text-muted-foreground">
										Full ATIS
									</summary>{data.atisText}
								</details>
							{/if}
						</div>
					</div>
				{/if}
			{:else if !failures[id]}<p>Loading…</p>{/if}
		</section>
	{:else}
		<p class="rounded border border-dashed p-8 text-center text-sm text-muted-foreground">
			Enter an airport code such as KJFK to see its ATIS and weather.
		</p>
	{/each}
	<p class="mt-5 text-muted-foreground">
		For flight simulation only · VATSIM and Aviation Weather Center
	</p>
</main>

<style>
	button {
		cursor: pointer;
	}
	button:hover {
		filter: brightness(1.25);
	}
</style>
