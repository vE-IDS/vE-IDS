<script lang="ts">
	import { onMount } from 'svelte';
	import { resolve } from '$app/paths';
	import House from '@lucide/svelte/icons/house';
	import Map from '@lucide/svelte/icons/map';
	import Shield from '@lucide/svelte/icons/shield';
	import Plus from '@lucide/svelte/icons/plus';
	import RotateCcw from '@lucide/svelte/icons/rotate-ccw';
	import { api } from '../../lib/api';
	import type { PageProps } from './$types';
	import { feed, connect } from '../../lib/ids/actions/weather';
	import { loadDashboard, saveDashboard } from '../../lib/ids/actions/dashboard';
	import { getDefaultDashboard, addPanel, PANEL_TYPES } from '../../lib/ids/lib/dashboard';
	import { panels } from '../../lib/ids/lib/grid';
	import { formatDateToZ, formatTimeLocal, formatTimeZulu } from '../../lib/ids/lib/date';
	import type { DashboardConfig } from '../../lib/ids/types/dashboard.type';
	import Grid from '../../lib/ids/components/Grid.svelte';
	let config = $state(loadDashboard());
	let { data }: PageProps = $props();
	let message = $state('');
	let saved = $state('');
	let now = $state(new Date());
	let menu: HTMLDivElement;
	const footer = ['Dashboard', 'Chart Viewer', 'Map', ...Array<string>(20).fill(''), 'Info Test'];
	function save(next: DashboardConfig) {
		config = next;
		try {
			saveDashboard(next);
			saved = 'Saved ' + formatTimeZulu(new Date());
		} catch {
			saved = 'Failed to save dashboard';
		}
	}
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
	<div class="flex items-center gap-2 p-1 text-xs">
		<button
			popovertarget="panels"
			class="flex h-7 items-center gap-1 rounded-lg bg-secondary px-2 font-medium hover:bg-accent"
		>
			<Plus size={14} /> Add panel
		</button>
		<div
			id="panels"
			popover="auto"
			bind:this={menu}
			class="top-24 left-1 w-48 rounded-lg border bg-popover p-1 shadow-lg"
		>
			{#each PANEL_TYPES as type (type)}
				<button
					class="block w-full rounded px-2 py-1.5 text-left text-sm hover:bg-accent"
					onclick={() => {
						save(addPanel(config, type, panels[type]));
						menu.hidePopover();
					}}
				>
					{panels[type].title}
				</button>
			{/each}
		</div>
		<button
			class="flex h-7 items-center gap-1 rounded-lg px-2 font-medium hover:bg-muted"
			onclick={() => save(getDefaultDashboard())}
		>
			<RotateCcw size={14} /> Reset
		</button>
		<span class="ml-auto text-muted-foreground">{saved}</span>
	</div>
	<Grid {config} {save} />
	<footer class="no-scrollbar shrink-0 overflow-x-auto border-t-2 border-dark-gray bg-dark-gray">
		<div class="grid w-max grid-cols-12 text-xs">
			{#each footer as label, i (i)}
				{#if i === 0}<a
						class="grid h-10 w-40 place-items-center border-r-2 border-b-2 border-mid-gray bg-primary"
						href={resolve('/dashboard')}
					>
						Dashboard
					</a>
				{:else}<button
						disabled
						title={label ? label + ' unavailable on this API' : undefined}
						class={[
							'h-10 w-40 border-r-2 border-b-2 border-mid-gray',
							label ? 'bg-primary' : 'bg-light-gray'
						]}
					>
						{label || 'DISABLED'}
					</button>{/if}
			{/each}
		</div>
	</footer>
</div>
