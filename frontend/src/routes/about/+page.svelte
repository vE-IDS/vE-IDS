<script lang="ts">
	import { resolve } from '$app/paths';
</script>

<svelte:head><title>About · vE-IDS</title></svelte:head>

<main class="mx-auto max-w-2xl px-6 py-16">
	<a class="text-sm text-blue-300 hover:underline" href={resolve('/')}>← Home</a>
	<h1 class="mt-10">About vE-IDS</h1>
	<p class="mt-5 text-base leading-relaxed text-white/80">
		The Virtual Enterprise Information Display System brings airport weather and ATIS updates
		together for VATSIM controllers.
	</p>
	<p class="mt-4 text-base leading-relaxed text-white/80">
		Add airports by ICAO code to follow runway assignments and read full ATIS reports. Switch
		individual airports to compact mode to keep wind and altimeter settings in view.
	</p>
	<p class="mt-4 text-sm text-muted-foreground">For flight simulation only.</p>
	<a
		class="mt-8 inline-block rounded bg-primary px-6 py-3 font-semibold hover:brightness-125"
		href={resolve('/dashboard')}
	>
		Launch Application
	</a>
</main>
