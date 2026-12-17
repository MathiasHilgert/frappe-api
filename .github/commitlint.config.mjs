import { readFileSync } from 'node:fs';

// Scopes come from the allowlist in eng/commit-scopes.txt; a scope is optional for repository-wide changes.
const scopes = readFileSync(new URL('../eng/commit-scopes.txt', import.meta.url), 'utf8')
  .split('\n')
  .map((line) => line.trim())
  .filter((line) => line !== '' && !line.startsWith('#'));

export default {
  extends: ['@commitlint/config-conventional'],
  rules: {
    'scope-enum': [2, 'always', scopes],
    'scope-case': [2, 'always', 'kebab-case'],
  },
};
