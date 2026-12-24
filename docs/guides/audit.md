# The audit

Who did what, when and to what. The platform writes it by itself, in the transaction of each change: a module only says what
must not be kept, and why ([Change the schema](../recipes/change-the-schema.md#what-the-audit-will-keep-of-it)). Nobody edits
it: the application adds entries, and only the role `frappe_auditor`, whose connection the Jobs host alone has, reads those of
everybody.

## Who sees what

| Who | How | Sees |
| --- | --- | --- |
| Somebody of a business | `GET /v1/businesses/{id}/audit-entries` | What their permissions show, of that business |
| Whoever runs the platform | The commands below | Everything, also the address and what is of no business |

| Permission | Shows |
| --- | --- |
| `audit.entry.view` | Who changed what, and when |
| `audit.entry.view_changes` | From what to what, and why. Each kind of thing also asks for the permission that shows it |
| `audit.entry.view_access` | Sessions, delicate reads and refusals |

What somebody may not see of an entry is hidden and never missing: the entry is there. Reading it leaves an entry too, one for
each list whatever its pages are. Each run of a command is one look, also when it goes on from another.

## What whoever runs the platform does with it

They run in the Jobs host ([how](../recipes/add-an-operator-command.md)). Every one says who and why, and is in the audit.

| To | Run |
| --- | --- |
| See the audit of a business | `show-audit --tenant <id>` |
| See what is of none: accounts, sessions, these commands | `show-platform-audit` |
| Empty it of what is personal of somebody | `erase-from-audit --actor-type person --actor-id <id>` |

- The two that show take `--from`, `--to`, `--actor-type`, `--actor-id`, `--target-type`, `--target-id`, `--action`, `--kind`
  (`change`, `read`, `denied`, `session`), `--result` (`success`, `failure`, `denied`), `--operation` and `--limit`. Each
  entry is a line of JSON, and the last line says how to go on when there is more. It shows twenty things of each at most, and
  `targetCount` says how many there were: `--entry <id>` shows up to a thousand.
- A business finds in its audit that the support of the platform looked, and is told with `audit.trail.inspected`. It is not
  told who, nor why.
- Erasing somebody takes their name, their reasons and where they were from. What they did stays, with their id, and so does
  what somebody nobody knew tried on their account, without where it was from. What each module keeps of them is for that
  module.
- Erase somebody once their account can do nothing more, or what they do meanwhile stays. The reasons others wrote stay too: name
  nobody in `--reason`, but with an id.
- What a command shows goes to the standard output, and the logs to the other one: `show-audit ... | jq .action`.
