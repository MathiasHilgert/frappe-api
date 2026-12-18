# Pull requests and releases

Open a pull request against `main`; when its checks pass and a code owner approves it, add it to the merge queue. The
title becomes the commit, so it is a Conventional Commit. Run `just check` before you open it.

## What each check wants

| Check | Fails when | What to do |
| --- | --- | --- |
| `metadata` | The title, a commit or the description breaks the format | Follow the message; the template of the description says what each section is for |
| `contracts` | An endpoint, a message, a subject or a permission stops working for who uses it | Publish a new version beside the old one |
| `contracts` | The description does not tell what changed | Add the Endpoints, Events or Metrics section; the digest comment lists the changes |
| `migrations` | A new migration drops, renames or locks | [Change the schema](../recipes/change-the-schema.md) |
| `checks` | Any test, build, security or image job fails | Open the job that failed |

`checks` runs every unit and architecture test, and the integration tests of the modules the change can reach through
project references. A change of the platform, the hosts or `eng/` reaches all of them. The merge queue and the nightly
run always execute everything.

A pull request into the branch of another one is a layer of a stack. Its `checks` build it and run its tests and its
mutation, and leave the images, the scaffold and the checks of the scripts for the moment it goes into `main`. When its
base becomes `main`, by a push or by changing the base, everything runs before it can be merged.

## Break a contract on purpose

Sometimes nobody uses it any more. Ask the owner for the `status: breaking-approved` label: the findings are still listed, and
no longer fail. The code owners approve the changed files as always.

## A flaky test

There is no retry. Open an issue, and mark the test with its number:

```csharp
[Test]
[Quarantine(123)]
public async Task Order_IsServed_Once()
```

It no longer blocks anybody and still runs in the quarantine job. Once the issue is closed, CI fails until the mark is
removed. `just test quarantine` runs the marked tests.

## The mutation score

Stryker changes the code and expects a unit test to fail. Every Domain and Platform project with unit tests has a
minimum in `eng/mutation-scores.json`, and a pull request runs the projects it touches:

```sh
just mutation --project Frappe.Platform.Domain
```

The report in `artifacts/mutation` shows each change nobody noticed. Write the test that notices it. A minimum is only
ever raised. The low ones belong to projects that mostly talk to PostgreSQL, NATS or HTTP, which the integration tests
cover and Stryker does not run.

## Release

release-please keeps a pull request open with the next version and its [changelog](../CHANGELOG.md). Merge it like any
other: that tags the version and publishes the four images, each with its SBOM and provenance.

## Set up the repository once

An administrator does this after the first push:

1. Add the repository-wide owner to `.github/CODEOWNERS`. Until then no file has an owner to approve it.
2. Create the secret `RELEASE_TOKEN`, a token that can write contents, issues and pull requests. GitHub runs no checks
   on what its own token opens, so without this one the release pull request can never be merged.
3. Run `eng/scripts/apply-repository-settings.sh <owner>/<repository>`, which creates the merge queue and its required
   checks. GitHub offers merge queues to public repositories of an organization, and to private ones only with
   Enterprise Cloud.
4. Run the workflow "Labels sync" by hand.

