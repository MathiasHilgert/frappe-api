# Support

What whoever runs the platform does with a business when its owners cannot. They are commands of the Jobs host
([how](../recipes/add-an-operator-command.md)), and each one takes `--by`, who runs it, and `--reason`, why. Both are in the
audit and in no mail. Name nobody in a reason, but with an id.

```sh
docker compose --file deploy/compose.yaml --profile apps run --rm jobs \
  show-business --tenant <business> --reason "Called on Monday" --by Eva | jq
```

| To | Run | Its owners |
| --- | --- | --- |
| See how a business is and who owns it, by their ids | `show-business --tenant <id>` | Find in their audit that support looked |
| Stop it | `suspend-business --tenant <id> --category <why>` | Only look at it, and get a mail |
| Lift that | `reinstate-business --tenant <id>` | Get a mail, which says so when it is still closed |
| Bring back one whose thirty days ended | `recover-business --tenant <id>` | Get a mail |
| Delete everything of one that is closed | `erase-business --tenant <id>` | Get nothing: whoever asked is told by hand |
| Give back what a stolen account lost | `undo-takeover --tenant <id> --person <id>` | Whoever is back, whoever is out and whoever had it get a mail |
| Let somebody have more than ten businesses | `raise-business-limit --person <id> --limit <number>` | Get nothing |

The id of a business is in the address of its page in the console.

## Suspending

The mail gives one text of a short list, `--category`, and never the reason:

| Category | When |
| --- | --- |
| `identity` | Its name or its logo may be of another business |
| `misuse` | A use that the terms do not allow |
| `security` | Something odd happens in it, and it is stopped to protect it |
| `review` | None of the others |

The invitations and the offer that waited for an answer are cancelled. A business may be closed while it is suspended, and it is
not opened again until the suspension is lifted.

## A stolen account

1. `give-account-back --email <the address they had>`. From that moment nobody comes in by an invitation or an offer that was
   sent in their name.
2. `show-business` for each of their businesses. It says who the owners are and since when, and the last transfers.
3. `undo-takeover`, for each one where somebody came in or that was handed over. The business is theirs again, and whoever came in
   since the account was taken is out.

It undoes only what happened between the moment the address of the account was changed and the moment it was given back. What was
done before is taken for theirs, and the command says that there is nothing to undo.

## Erasing

Only one that is closed: its primary owner closes it first. It does not come back.

Who owned it goes at once, and the rest within ten minutes, module by module. `show-business` says in `erasure.missing` who still
keeps something, and `erasure.isOver` that it was done twice: what was on its way that day goes three days later. A module that
stays there for an hour failed: look at the log of the job `platform.empty_erased_tenants`, or of `audit.erase_tenants` for
`audit_log`.

What stays is the id of the business, when it was erased, and in the audit who did what, by their ids.
