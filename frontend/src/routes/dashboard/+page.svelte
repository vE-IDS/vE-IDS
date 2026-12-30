<script lang="ts">
	import { onMount } from 'svelte';
	import { resolve } from '$app/paths';
	import House from '@lucide/svelte/icons/house';
	import Map from '@lucide/svelte/icons/map';
	import Shield from '@lucide/svelte/icons/shield';
	import Workstation from '../../lib/ids/components/Workstation.svelte';
	import { api } from '../../lib/api';
	import type { PageProps } from './$types';
	import { feed, connect } from '../../lib/ids/actions/weather';
	import { formatDateToZ, formatTimeLocal, formatTimeZulu } from '../../lib/ids/lib/date';
	let { data }: PageProps = $props();
	let message = $state('');
	let now = $state(new Date());
	async function logout() {
		try {
			const res = await api('auth/logout', { method: 'POST' });
			if (!res.ok) throw Error();
			location.replace(resolve('/'));
		} catch {
			message = 'Sign out failed. Try again.';
		}
	}
	onMount(() => {
		const disconnect = connect();
		const timer = setInterval(() => (now = new Date()), 1000);
		return () => {
			clearInterval(timer);
			disconnect();
		};
	});
</script>

<svelte:head><title>vE-IDS</title></svelte:head>
<div class="flex h-dvh w-full flex-col overflow-hidden">
	<header
		class="relative z-30 flex h-[60px] shrink-0 items-center justify-between gap-4 overflow-x-auto border-b bg-mid-gray px-4"
	>
		<div class="flex items-center gap-4">
			<button
				popovertarget="status"
				class="rounded-lg bg-primary px-2.5 py-1.5 text-sm font-medium hover:bg-primary/80"
			>
				Status
			</button>
			<div
				id="status"
				popover="auto"
				class="top-14 left-4 w-56 rounded-lg border bg-popover p-3 text-white shadow-lg"
			>
				<p>{$feed.connected ? 'Connected' : 'Polling'} · Update Times</p>
				<div class="flex items-center justify-between">
					<h6>ATIS</h6>
					<p class={$feed.connected ? 'text-green-500' : 'text-amber-500'}>
						{$feed.updated ? formatDateToZ($feed.updated) : '—'}
					</p>
				</div>
			</div>
			<a href={resolve('/dashboard')} class="whitespace-nowrap">
				<h3>vE-IDS</h3>
				<h6>ZJX ARTCC</h6>
			</a>
		</div>
		<div class="flex h-10 items-center gap-4 rounded-md bg-light-gray px-4">
			<div class="text-center leading-none">
				<h4 class="tabular-nums">{formatTimeZulu(now)}</h4>
				<h6 class="text-muted-foreground">ZULU</h6>
			</div>
			<div class="h-6 w-px bg-border"></div>
			<div class="text-center leading-none">
				<h4 class="tabular-nums">{formatTimeLocal(now)}</h4>
				<h6 class="text-muted-foreground">LOCAL</h6>
			</div>
		</div>
		<div class="flex items-center gap-3">
			<a
				href={resolve('/dashboard')}
				aria-label="Dashboard"
				class="grid size-8 place-items-center rounded-lg bg-primary hover:bg-primary/80"
			>
				<House size={16} />
			</a>
			<button
				disabled
				title="Chart Viewer unavailable on this API"
				class="grid size-8 place-items-center rounded-lg bg-sky-600"
			>
				<Map size={16} />
			</button>
			<button
				disabled
				title="Administration unavailable on this API"
				class="grid size-8 place-items-center rounded-lg bg-amber-600"
			>
				<Shield size={16} />
			</button>
			<div class="ml-2 flex flex-col items-end whitespace-nowrap">
				<button onclick={logout} title="Sign out" class="text-right">
					<span class="block text-xl">{data.user.firstName} {data.user.lastName}</span><span
						class="block text-xs font-light"
					>
						{data.user.cid}
					</span>
				</button>
			</div>
		</div>
	</header>
	{#if message}<p role="alert" class="px-4 text-amber-300">{message}</p>{/if}
	{#key data.user.cid}
		<Workstation cid={data.user.cid} />
	{/key}
</div>
