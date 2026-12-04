# CI

The workflows under `.github/` decide what may reach `main`, and one job writes to pull requests. No tool here checks these rules, so review
does. The scripts under `.github/scripts` have their own tests (`node --test .github/scripts/*.test.mjs`).

- CI-01 · Actions are pinned by commit SHA
- CI-02 · A token gets write access per job, never per workflow
- CI-03 · Pull request text never reaches a shell or a script as code
- CI-04 · Jobs that report the same check name run the same steps
- CI-05 · A check that found nothing to check fails
- CI-06 · A file brought from elsewhere keeps only what this repository uses

## CI-01 · Actions are pinned by commit SHA

- **Rule:** every `uses:` of an action outside this repository names a full commit SHA, with the version in a trailing comment.
- **Why:** a tag can be moved to different code after it was reviewed; a SHA cannot.
- **Good:** `uses: actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90b1 # v7.0.1`.

## CI-02 · A token gets write access per job, never per workflow

- **Rule:** a workflow declares `permissions: contents: read` or `{}` at the top; a job that must write declares only the scopes it needs,
  and checks out with `persist-credentials: false`.
- **Why:** every step of every job would otherwise run with a token that can change the repository.
- **Bad:** `permissions: write-all` at the top of a workflow because one job sets labels.

## CI-03 · Pull request text never reaches a shell or a script as code

- **Rule:** a title, description, branch name or commit message is read from the event payload or the API inside the script; it is never
  written into a `run:` line or a script body through `${{ }}`.
- **Why:** whoever opens a pull request chooses that text; interpolated, it runs as a command with the job's token.
- **Bad:** `run: echo "${{ github.event.pull_request.title }}"`.

## CI-04 · Jobs that report the same check name run the same steps

- **Rule:** when two workflows report a check under one name (a job re-run when a title or a label is edited), both jobs run identical steps.
- **Why:** branch protection reads the latest run with that name, so a lighter job can replace a red verdict with a green one.

## CI-05 · A check that found nothing to check fails

- **Rule:** a step that discovers its inputs (test projects, changed files, packages) fails when it finds none, and one that could not get
  an answer (a source that did not respond) fails instead of passing.
- **Why:** a rename or an outage would otherwise leave a required check green while it verifies nothing.
- **Bad:** a `for` loop over `find` that runs zero times and exits 0.

## CI-06 · A file brought from elsewhere keeps only what this repository uses

- **Rule:** a configuration or script copied from another repository loses every entry, exclusion, category and comment that refers to
  something absent here; each entry kept is one whose removal makes a check fail.
- **Why:** an entry nothing uses reads as a decision someone made, and the next reader has to find out it was not.
