import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { TYPES } from './conventions.mjs';
import { SIZES, assigneeFor, authoredLines, labelsToRemove, sizeOf, wantedLabels } from './triage.mjs';

const github = fileURLToPath(new URL('..', import.meta.url));
const labels = JSON.parse(readFileSync(`${github}labels.json`, 'utf8'));
const labeler = readFileSync(`${github}labeler.yml`, 'utf8');
const areas = [...labeler.matchAll(/^"([^"]+)":$/gm)].map(([, name]) => name);

test('the author is assigned when nobody is, and a bot never is', () => {
  assert.equal(assigneeFor({ assignees: [], user: { login: 'ana', type: 'User' } }), 'ana');
  assert.equal(assigneeFor({ assignees: [{ login: 'ben' }], user: { login: 'ana', type: 'User' } }), undefined);
  assert.equal(assigneeFor({ assignees: [], user: { login: 'renovate[bot]', type: 'Bot' } }), undefined);
});

test('the size counts added and deleted lines, but not those of lock files', () => {
  const files = [
    { filename: 'src/Hosts/Frappe.Api/Program.cs', additions: 7, deletions: 2 },
    { filename: 'src/Hosts/Frappe.Api/packages.lock.json', additions: 500, deletions: 300 },
    { filename: 'tests/Hosts/Frappe.Api.IntegrationTests/packages.lock.json', additions: 40, deletions: 0 },
    { filename: '.github/labels.json', additions: 1, deletions: 0 },
  ];
  assert.equal(authoredLines(files), 10);
});

test('the size is XS under 10 lines, S under 100, M under 400, L under 1000, else XL', () => {
  const cases = [[0, 'XS'], [9, 'XS'], [10, 'S'], [99, 'S'], [100, 'M'], [399, 'M'], [400, 'L'], [999, 'L'], [1000, 'XL'], [25000, 'XL']];
  for (const [lines, size] of cases) {
    assert.equal(sizeOf(lines), size, `${lines} lines`);
  }
});

test('the title gives one type label, and "!" adds the breaking change label', () => {
  assert.deepEqual(wantedLabels('feat(api): add the health route', 12), ['size: S', 'type: feat']);
  assert.deepEqual(wantedLabels('fix(http)!: return 404 for unknown routes', 3), ['size: XS', 'type: fix', 'breaking change']);
});

test('a title that is not a Conventional Commit gives the size label only', () => {
  assert.deepEqual(wantedLabels('Add the health route', 120), ['size: M']);
});

test('the type, size and breaking labels that no longer apply are removed; other labels are kept', () => {
  const current = ['type: feat', 'size: L', 'breaking change', 'size: S', 'area: ci', 'area: tests', 'good first issue'];
  assert.deepEqual(labelsToRemove(current, ['size: S', 'type: ci']), ['type: feat', 'size: L', 'breaking change']);
});

// Labels of issues, which no pull request check sets: an issue gets them from its template.
const ISSUE_LABELS = ['follow-up'];

test('labels.json holds exactly the labels the check can set and those of issues, each with a color and a description', () => {
  const settable = [...TYPES.map((type) => `type: ${type}`), 'breaking change', ...SIZES.map(({ size }) => `size: ${size}`), ...areas];
  assert.deepEqual(labels.map(({ name }) => name).toSorted(), [...settable, ...ISSUE_LABELS].toSorted());
  for (const { name, color, description } of labels) {
    assert.match(color, /^[0-9a-f]{6}$/, name);
    assert.ok(description.length > 0 && description.length <= 100, name);
  }
});

test('every area of labeler.yml is a label of its own and each of its globs matches a file of the repository', () => {
  assert.ok(areas.length > 0);
  assert.ok(areas.every((area) => area.startsWith('area: ')), areas.join(', '));
  const files = execFileSync('git', ['ls-files'], { cwd: fileURLToPath(new URL('../..', import.meta.url)), encoding: 'utf8' }).split('\n');
  const globs = [...labeler.matchAll(/any-glob-to-any-file: \[(.*)\]/g)].flatMap(([, list]) => JSON.parse(`[${list}]`));
  assert.ok(globs.length >= areas.length);
  for (const glob of globs) {
    const pattern = new RegExp(`^${glob.replace(/[.+^${}()|]/g, '\\$&').replace(/\*\*\/|\*\*|\*/g, (star) =>
      ({ '**/': '(.*/)?', '**': '.*', '*': '[^/]*' })[star])}$`);
    assert.ok(files.some((file) => pattern.test(file)), `${glob} matches no file`);
  }
});
