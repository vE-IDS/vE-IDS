<script lang="ts">
	import { onDestroy } from 'svelte';
	import X from '@lucide/svelte/icons/x';
	let { seconds, remove }: { seconds: number; remove: () => void } = $props();
	let remaining = $state<number>();
	const time = $derived(remaining ?? seconds);
	let interval: ReturnType<typeof setInterval> | undefined;
	function stop() {
		clearInterval(interval);
		interval = undefined;
	}
	onDestroy(stop);
	function toggle() {
		if (interval) {
			stop();
			remaining = seconds;
			return;
		}
		const end = Date.now() + seconds * 1000;
		remaining = seconds;
		interval = setInterval(() => {
			remaining = Math.max(0, Math.ceil((end - Date.now()) / 1000));
			if (!remaining) stop();
		}, 250);
	}
</script>

<div class="relative h-full w-full">
	<button
		onclick={toggle}
		class={[
			'flex h-full w-full items-center justify-center rounded border bg-card font-medium tabular-nums transition hover:bg-accent',
			time ? 'text-amber-500' : 'text-destructive'
		]}
		style="font-size:clamp(.9rem,18cqmin,3rem)"
	>
		{Math.floor(time / 60)}:{String(time % 60).padStart(2, '0')}
	</button>
	<button
		aria-label="Remove timer"
		onclick={remove}
		class="absolute top-0.5 right-0.5 rounded p-0.5 text-white/50 hover:bg-black/40 hover:text-white"
	>
		<X size={12} />
	</button>
</div>
