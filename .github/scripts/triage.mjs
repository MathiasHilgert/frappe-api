// What the "Assignee and labels set" check decides, apart from the GitHub calls: who is assigned, the size, type and
// breaking labels a pull request wants, and which of them to remove. The area labels are actions/labeler's (.github/labeler.yml).
// Every label it can set is in .github/labels.json; the tests next to this file keep the three in step.
import { checkHeader } from './conventions.mjs';

/** The size labels, each with the authored lines it stays under; the last one has no limit. */
export const SIZES = [
  { size: 'XS', under: 10 },
  { size: 'S', under: 100 },
  { size: 'M', under: 400 },
  { size: 'L', under: 1000 },
  { size: 'XL', under: Infinity },
];

// Files a tool writes: their lines are not authored, so they do not count towards the size.
const GENERATED = [/(^|\/)packages\.lock\.json$/];

/**
 * Who to assign the pull request to: its author, when nobody is assigned and the author is not a bot.
 * @param {{ assignees: unknown[], user: { login: string, type: string } }} pullRequest
 * @returns {string | undefined}
 */
export function assigneeFor(pullRequest) {
  return pullRequest.assignees.length === 0 && pullRequest.user.type !== 'Bot' ? pullRequest.user.login : undefined;
}

/**
 * The lines added and deleted in the files a person wrote.
 * @param {{ filename: string, additions: number, deletions: number }[]} files
 */
export function authoredLines(files) {
  return files
    .filter((file) => !GENERATED.some((pattern) => pattern.test(file.filename)))
    .reduce((sum, file) => sum + file.additions + file.deletions, 0);
}

/**
 * The size of a change of that many authored lines.
 * @param {number} lines
 */
export function sizeOf(lines) {
  return SIZES.find(({ under }) => lines < under).size;
}

/**
 * The size, type and breaking labels a pull request wants. A title that does not parse gives no type.
 * @param {string} title
 * @param {number} lines the authored lines changed
 */
export function wantedLabels(title, lines) {
  const { type, breaking } = checkHeader(title);
  const wanted = [`size: ${sizeOf(lines)}`];
  if (type) {
    wanted.push(`type: ${type}`);
  }

  if (breaking) {
    wanted.push('breaking change');
  }

  return wanted;
}

/**
 * The labels this check manages that are on the pull request and no longer apply.
 * @param {string[]} current the names of the labels on the pull request
 * @param {string[]} wanted
 */
export function labelsToRemove(current, wanted) {
  const managed = (name) => name.startsWith('size: ') || name.startsWith('type: ') || name === 'breaking change';
  return current.filter((name) => managed(name) && !wanted.includes(name));
}
