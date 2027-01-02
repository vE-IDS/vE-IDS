import { expect, it } from 'vitest';
import { mount, unmount, tick } from 'svelte';
import Workstation from '../components/Workstation.svelte';
import { loadWorkspace } from '../actions/workstation';

it('restores a renamed notes tab and its contents for the same controller', async () => {
	const cid = crypto.randomUUID();
	const target = document.createElement('div');
	target.style.cssText = 'display:flex;flex-direction:column;width:900px;height:600px';
	document.body.append(target);
	const open = () => mount(Workstation, { target, props: { cid } });
	let app = open();
	try {
		await tick();
		const click = (label: string) => {
			const button = [...target.querySelectorAll<HTMLButtonElement>('.tools button')].find(
				(item) => item.textContent.trim() === label
			);
			if (!button) throw Error('Missing button ' + label);
			button.click();
		};
		click('Notes');
		await tick();
		const note = [...target.querySelectorAll('textarea')].findLast((item) =>
			item.checkVisibility()
		);
		if (!note) throw Error('Missing notes panel');
		note.value = 'Runway change';
		note.dispatchEvent(new Event('input', { bubbles: true }));
		click('Rename');
		await tick();
		const input = target.querySelector<HTMLInputElement>('dialog input')!;
		input.value = 'Handoff';
		input.dispatchEvent(new Event('input', { bubbles: true }));
		await tick();
		input.form?.requestSubmit();
		await unmount(app);
		expect(loadWorkspace(cid)?.panels).toHaveLength(4);
		expect(loadWorkspace(cid + '-other')).toBeNull();
		app = open();
		await tick();
		expect(target.textContent).toContain('Handoff');
		expect([...target.querySelectorAll('textarea')].map((item) => item.value)).toContain(
			'Runway change'
		);
	} finally {
		await unmount(app);
		target.remove();
		localStorage.removeItem('veids.workspace.v1.' + cid);
	}
});

it('saves the layout without rearranging it', async () => {
	const cid = crypto.randomUUID();
	const target = document.createElement('div');
	target.style.cssText = 'display:flex;flex-direction:column;width:900px;height:600px';
	document.body.append(target);
	const app = mount(Workstation, { target, props: { cid } });
	try {
		await tick();
		const click = (label: string) =>
			[...target.querySelectorAll<HTMLButtonElement>('.tools button')]
				.find((item) => item.textContent.trim() === label)!
				.click();
		// Resetting the layout would dock the floating panel again.
		click('Float');
		click('Save layout');
		const saved = loadWorkspace(cid);
		expect(saved?.layout.floatingGroups).toHaveLength(1);
		await new Promise((done) => setTimeout(done, 300));
		expect(loadWorkspace(cid)?.layout.floatingGroups).toHaveLength(1);
	} finally {
		await unmount(app);
		target.remove();
		localStorage.removeItem('veids.workspace.v1.' + cid);
	}
});
