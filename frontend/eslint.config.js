import js from '@eslint/js';
import reactHooks from 'eslint-plugin-react-hooks';
import reactRefresh from 'eslint-plugin-react-refresh';
import globals from 'globals';
import tseslint from 'typescript-eslint';

/**
 * Module boundaries (see docs/03-architecture/frontend-architecture.md):
 * - a feature module is imported only through its public index (`@/modules/<name>`), never its internals;
 * - `shared/` is business-agnostic and imports nothing from `core/`, `modules/` or `app/`;
 * - `core/` and `modules/` never import from `app/` (the composition root).
 */
const noModuleInternals = {
  group: ['@/modules/*/*'],
  message: 'Import a feature module through its public index: @/modules/<name>.',
};
const noAppImports = {
  group: ['@/app', '@/app/*'],
  message: 'app/ is the composition root; nothing imports from it.',
};

export default tseslint.config(
  { ignores: ['dist', 'coverage', 'node_modules'] },
  {
    files: ['**/*.{ts,tsx}'],
    extends: [js.configs.recommended, ...tseslint.configs.recommended],
    languageOptions: { ecmaVersion: 2023, globals: globals.browser },
    plugins: { 'react-hooks': reactHooks, 'react-refresh': reactRefresh },
    rules: {
      ...reactHooks.configs.recommended.rules,
      'react-refresh/only-export-components': ['warn', { allowConstantExport: true }],
      'no-restricted-imports': ['error', { patterns: [noModuleInternals] }],
    },
  },
  {
    files: ['src/core/**', 'src/modules/**'],
    rules: { 'no-restricted-imports': ['error', { patterns: [noModuleInternals, noAppImports] }] },
  },
  {
    files: ['src/shared/**'],
    rules: {
      'no-restricted-imports': [
        'error',
        {
          patterns: [
            noModuleInternals,
            noAppImports,
            {
              group: ['@/core', '@/core/*', '@/modules', '@/modules/*'],
              message: 'shared/ must stay business-agnostic.',
            },
          ],
        },
      ],
    },
  },
  {
    files: ['**/*.test.{ts,tsx}', 'src/test/**'],
    rules: { 'react-refresh/only-export-components': 'off' },
  },
);
