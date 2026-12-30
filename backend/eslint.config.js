import stylistic from '@stylistic/eslint-plugin';
import parser from '@typescript-eslint/parser';
import { defineConfig } from 'eslint/config';

export default defineConfig({
  files: ['**/*.{js,ts}'],
  languageOptions: { parser },
  plugins: { '@stylistic': stylistic },
  rules: {
    '@stylistic/quotes': ['error', 'single', { avoidEscape: true }]
  }
});
