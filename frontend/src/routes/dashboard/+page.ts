import { redirect } from '@sveltejs/kit';
import { resolve } from '$app/paths';
import { getSession } from '../../lib/api';
import type { PageLoad } from './$types';

export const load: PageLoad = async ({ url }) => {
	const home = resolve('/');
	if (url.searchParams.has('error')) redirect(303, home + '?error=login');
	const session = await getSession().catch(() => null);
	if (!session) redirect(303, home + '?error=account');
	if (!session.user) redirect(303, home);
	return { user: session.user };
};
