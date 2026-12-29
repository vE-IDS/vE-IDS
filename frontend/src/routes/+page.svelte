<script lang="ts">
	import { resolve } from '$app/paths';
	import { onMount } from 'svelte';
	import { api, apiOrigin, getSession, type SessionResponse } from '../lib/api';

	let session = $state<SessionResponse>();
	let error = $state('');
	onMount(() => {
		const reason = new URLSearchParams(location.search).get('error');
		if (reason === 'login') error = 'VATSIM sign-in failed or was cancelled.';
		if (reason === 'account') {
			error = 'Unable to verify your session. Sign in again.';
			return;
		}
		void getSession()
			.then((result) => (session = result))
			.catch(() => (error = 'Unable to verify your session. Sign in again.'));
	});
	async function logout() {
		try {
			const res = await api('auth/logout', { method: 'POST' });
			if (!res.ok) throw Error();
			session = { user: null, configured: true };
		} catch {
			error = 'Sign out failed. Try again.';
		}
	}
</script>

<svelte:head>
	<title>vE-IDS - Virtual Enterprise Information Display System</title>
	<meta
		name="description"
		content="Monitor VATSIM ATIS, airport weather and active runways in one controller display."
	/>
</svelte:head>

<main
	class="flex min-h-dvh flex-col justify-between bg-cover bg-center px-4 py-5 sm:px-[9vw] sm:py-10"
>
	<nav
		aria-label="Main"
		class="flex min-h-16 items-center justify-between gap-3 rounded-xl border border-white/10 bg-mid-gray/80 px-3 py-2 shadow-lg backdrop-blur-lg sm:px-5"
	>
		<a
			href={resolve('/')}
			class="flex items-center gap-3 rounded focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-blue-400"
		>
			<span class="flex flex-col gap-0.5">
				<strong class="text-xl leading-tight tracking-tight">vE-IDS</strong>
				<span class="text-xs leading-tight text-white/65 max-sm:sr-only">
					Virtual Enterprise Information Display System
				</span>
			</span>
		</a>
		<a
			href={resolve('/about')}
			class="rounded-md px-3 py-2 text-sm font-medium text-white/85 transition-colors hover:bg-white/10 hover:text-white focus-visible:outline-2 focus-visible:outline-blue-400"
		>
			About
		</a>
	</nav>
	<div class="max-w-2xl py-16">
		<h1 class="text-5xl tracking-tight sm:text-7xl">Everything at a glance.</h1>
		<p class="mt-6 max-w-lg text-lg text-white/80">Follow ATIS changes, flow control, and more.</p>
		<div class="mt-9 flex items-center gap-5">
			{#if session?.user}
				<a class="action" data-sveltekit-reload href={resolve('/dashboard')}>Launch Application</a>
				<button class="cursor-pointer text-sm text-white/80 hover:text-white" onclick={logout}>
					Sign out
				</button>
			{:else if session?.configured === false}
				<p role="alert">VATSIM sign-in is not configured.</p>
			{:else if session || error}
				<form action={apiOrigin + '/api/auth/login'} method="get" data-sveltekit-reload>
					<button class="action">Sign in with VATSIM</button>
				</form>
			{:else}<p role="status">Checking session…</p>{/if}
		</div>
		{#if error}<p class="mt-3 text-sm text-amber-300" role="alert">{error}</p>{/if}
	</div>
	<p class="text-sm text-white/70">
		For flight simulation only. This software was designed for use with the VATSIM network.
	</p>
</main>

<style>
	.action {
		display: inline-block;
		cursor: pointer;
		background: var(--primary);
		padding: 0.75rem 1.5rem;
		font-weight: 600;
		border-radius: 0.25rem;
	}
	.action:hover {
		filter: brightness(1.25);
	}

	main {
		background-image:
			linear-gradient(90deg, rgba(8, 12, 20, 0.96), rgba(8, 12, 20, 0.42)), url('/background.jpg');
	}
</style>
