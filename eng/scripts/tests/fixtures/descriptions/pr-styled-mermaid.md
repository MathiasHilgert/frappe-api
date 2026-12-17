## TL;DR

A reviewer opens a pull request and the fast gate now tells them within a minute whether its title, commits and
description follow the repository rules. Nothing about the product changes.

## The story

Reviewers were checking titles and descriptions by hand. That does not scale to several teams, so this pull request
moves those checks into scripts that run in the fast gate.

## What changed

```mermaid
flowchart LR
    PullRequest --> FastGate
    FastGate --> MetadataChecks
    style FastGate fill:#f96
```

- eng: the description and attribution checks.
- ci: the fast gate workflow.

## How to review

Read the scripts first, then the workflow. Feedback wanted on the error messages.
