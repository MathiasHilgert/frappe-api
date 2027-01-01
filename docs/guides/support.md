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
| Lift that | `reinstate-business --tenant <id>` | Get a mail, which says so when it is still closed. One that is archived gets none until it is recovered |
| Bring back one whose thirty days ended | `recover-business --tenant <id>` | Get a mail |
| Delete everything of one that is closed | `erase-business --tenant <id>` | Get nothing: whoever asked is told by hand |
| Give back what a stolen account lost | `undo-takeover --tenant <id> --person <id>` | Whoever is back, whoever is out, whoever had it and whoever has it now get a mail |
| Let somebody have more than ten businesses, or correct what they were let, down to ten again | `raise-business-limit --person <id> --limit <number>` | Get nothing |
| See how one of its branches is, and what has it closed now | `show-branch --tenant <id> --branch <id>` | Find in their audit that support looked |
| Let a business have more than fifty branches, or correct what it was let, down to fifty again | `raise-branch-limit --tenant <id> --limit <number>` | Find it in their audit |

The id of a business is in the address of its page in the console, and so is the one of a branch.

## A branch that shows as closed

`show-branch` says it in `opening`. `decidedBy` is what closes it: `business`, `life`, `live`, `date`, `period`, `week` or
`stop`; and `reason`, what its owner chose. `notOffered` is a way of serving that it does not have. Support changes nothing of
it: an owner does. `specialDates`, `periods` and `live` say the reason of each closure, `needsReview` marks a day loaded for a
holiday that moved, or that is not kept where the branch is now, and `pendingHolidays` are the ones that nobody answered. Its address, its contact and the places of its
stops are not shown, since they may be of a person.

## Suspending

The mail gives one text of a short list, `--category`, and never the reason:

| Category | When |
| --- | --- |
| `identity` | Its name or its logo may be of another business. Look at both first: `show-business` gives them while it is open |
| `misuse` | A use that the terms do not allow |
| `security` | Something odd happens in it, and it is stopped to protect it |
| `review` | None of the others |

The invitations and the offer that waited for an answer are cancelled. A business may be closed while it is suspended, and it is
not opened again until the suspension is lifted.

## A stolen account

1. `give-account-back --email <the address they had>`. The invitations and the offer that were sent in their name are cut short
   within seconds.
2. `show-business` for each of their businesses. It says who the owners are, when each one was invited and came in, and the last
   transfers, with when each was offered.
3. `undo-takeover`, for each one where somebody came in or that was handed over. The business is theirs again, unless they
   passed it on themselves since, and whoever was let in from their account is out, however late they accepted. When it had been
   handed over, so is whoever came in since.
4. `show-audit` for each one, when an owner is missing. Whoever was removed from the stolen account does not come back on their
   own: whoever has the business invites them again.

Who had the business when somebody was let in decides it, and not the day alone. What it undoes is what was sent or offered from
the account between the moment its address was changed and the moment it was given back, every time that this happened; and
whoever was let in by somebody who had the business because of that, until it came back to its owner, also when they gave it
back by themselves. Whoever another primary owner let in meanwhile stays. What was done before or after is taken for theirs,
and so is a business that came back to them since and that they passed on later: it stays with whoever has it now, also when that
is somebody who came in meanwhile. The rest of whoever was let in is out all the same, and the one who has it gets a mail.

## Erasing

Only one that is closed: its primary owner closes it first. It does not come back.

Whoever has a stolen account can close a business and ask for this the same day. Look at it with `show-business` first: when it
was closed or handed over in the last days, or the account of its primary owner changed its address, wait until the thirty days
end. Nobody but its owners uses it meanwhile.

Who owned it goes at once, and the rest within ten minutes, module by module. `show-business` says in `erasure.missing` who still
keeps something, and `erasure.isOver` that it was done twice: what was on its way that day goes three days later. A module that
stays there for an hour failed: look at the log of the job `platform.empty_erased_tenants`, or of `audit.erase_tenants` for
`audit_log`.

What the business had sent already, like a description to translate, stays in the messages for a week, and for 28 days in the
ones that failed. Never replay one of a business that was erased: it would write it again, and nobody would delete it.

What stays is the id of the business, when it was erased, and in the audit who did what, by their ids.
