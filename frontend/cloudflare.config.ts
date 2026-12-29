import { defineConfig } from 'cf/config';

export default defineConfig(() => ({
	worker: { name: 've-ids', compatibilityDate: '2026-09-01', compatibilityFlags: ['nodejs_compat'] }
}));
