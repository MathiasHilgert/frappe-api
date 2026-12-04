# Follow-ups

A follow-up is work or a decision a change leaves open on purpose: a deferred decision, a part scoped out, a rule proven by hand, an advisory
nobody applied. Left only in the ODD document (git-ignored), in Engram or in a merged pull request, nobody finds it again. Every follow-up ends
as code on main, as an issue, or dropped by the user: never as a line in a report.

## When

After the last merge of the feature and before the final report. Also when the user stops a feature midway.

## Gather

- the non-goals of the ODD document that are deferred rather than rejected;
- `followups[]` and unapplied advisories of the Workflow results;
- convention proposals the user has not decided;
- rules or checks proven by hand, with no automated test;
- anything the orchestrator wrote under "left for later" or "pending decisions" in a pull request.

Drop what the code already settles. Merge the ones that are the same work.

## Ask

One `AskUserQuestion` per follow-up, written as a decision card (`references/communication.md`); up to four independent follow-ups share one
call. The options, in this order unless the change says otherwise:

| Option | When to recommend it | What happens |
|---|---|---|
| Take it now | It is small and understood, or the next feature would trip on it | Classify it and run it through forge as its own change |
| Create an issue | It depends on something that does not exist yet (a first module, a second host) | Open one issue in the format below |
| Drop it | It is a nice-to-have nobody will need | Record the user's words in the ODD Log; nothing else |

Recommend one option and say why in the option's description. Never decide for the user, and never open an issue the user did not choose.

## The issue

The body follows `.github/ISSUE_TEMPLATE/follow-up.md` section by section; sections that do not apply are deleted.

- **Title**: `<area>: <what must be decided or done>`, plain words, no rule ids. `<area>` is the module or part (`modules`, `api`, `ci`).
- **Labels**: `follow-up` and the `area:` label of the paths it will touch.
- **Context**: what exists on main and why it was left open, for someone who never saw the change; link the pull request that left it.
- **What is open**: its kind (`decision`, `work` or `missing proof`) and one sentence.
- **Pick it up when**: the event that makes it due, never a date.
- **Options known**: only for a decision; each option with its consequence and today's recommendation.
- **Done when**: what must be true to close it.
- **Where to look**: repository paths, rule ids and pull requests.

No AI attribution. Write the body to a file and pass it with `--body-file`.

## After

Write each follow-up and its outcome (issue number, the change that took it, or dropped) in the ODD `## Log` and in Engram
`forge/<feature>/delivery`. The final report's "Left for later" lists the issues by number; it never holds a follow-up that has no issue.

## Recall

Every run reviews the repository's open issues at step 0, before the grill and before any research: never skip it, however small the change.

1. List them all: `gh issue list --state open --limit 200 --json number,title,labels`. Every open issue counts, not only `follow-up`.
2. Read in full (`gh issue view <n>`) each one that touches the area of the request, or whose "Pick it up when" the request fulfils.
3. Sort what you read: **due** (this feature makes it due or is the work it asks for), **related** (same area, not due) or unrelated.
4. In the grill's scope question, name every due issue and ask whether it is part of this feature; recommend including it when leaving
   it out would make the feature decide the same thing twice. Mention the related ones in one line.
5. Write the issues read and what was decided about each in the ODD `## Log`. An issue taken in becomes a spec, and the pull request
   that delivers it carries `Closes #<n>`.

If `gh` fails, say so to the user and continue; never report that there are no open issues without having listed them.
