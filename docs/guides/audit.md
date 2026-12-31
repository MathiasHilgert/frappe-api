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

## How long it is kept

| Setting | Default | Keeps |
| --- | --- | --- |
| `Audit:Retention:Activity` | 730 days | Changes and delicate reads |
| `Audit:Retention:Access` | 365 days | Sessions and refusals |
| `Audit:Retention:Address` | 90 days | The address of everything: a week less than its entry, at least |
| `Audit:Retention:Device` | 365 days | The device of everything: no longer than its entry |

They are the same for every business, thirty days at least, thirty-seven for the first two, and the privacy policy says the last two. No host starts with an address
or a device that outlives its entry: only the entry says whose it is, and erasing somebody would leave it behind. What is kept ends by
whole periods, a week of addresses or a month of the rest, so it lasts up to one period more. A job does it every hour: a
period that is over is written down first, and goes in the next run, with `audit.period.purged`. A shorter setting ends what is
over by it, and nothing brings it back: an hour is what there is to put a wrong one right.

The same job makes room for three months ahead. An entry that finds no room is kept all the same, apart, and ends in
two runs as any other.

A rotated key of personal data reaches the audit too: `platform.reencrypt_personal_data` protects what is there with the
current one. The old one may be retired once that job succeeds and two days have passed: what repeats waits that long at most
to be told, encrypted with the key it was written with. The answers kept for an `Idempotency-Key` are not protected again
either, and last what `Idempotency:TimeToLive` says: a day, unless somebody sets it, and thirty at most. With more than two days there,
wait for as long as it says before the old key is retired.

## How anybody can tell that nobody changed it

Every hour a job seals what was written since the last time, also when it is nothing: it signs how many entries there were in
each month and a digest of them, with a key the database never sees. Each seal names the one before, and a copy goes to the store
of `Audit:Seals`, as `platform/audit/seals/0000000042.json`, written once and never replaced. An entry that commits late falls
in the next seal: it goes by the transactions, and never by the clock.

Only the Jobs host is told where that store is. In production it holds nothing else, it is on another machine than the database,
and its bucket keeps every file for as long as the audit is kept, with an object lock: not every S3-compatible store has one, and
R2 does not offer it through that API. Locally it is the store of the pictures. `/health/ready` of the Jobs host names it
`seal-store`, and that host refuses to start when one of its settings is missing.

Every day another job reads again what the last day of seals covers, twenty-four older ones at random, and the ones that did not
hold the last time. Three things may be missing and break nothing:

- **What was kept for long enough.** What ends a period signs it in the same transaction, in `platform.audit_ended`. A setting that
  was too short for an hour explains nothing, and neither does writing in the database that a month had ended.
- **What was personal of somebody who was erased.** Each erasure is signed with the same key, with the moment it was done: it
  explains nothing of what they did later, and one written down in the database explains nothing at all. `verify-audit` says whose
  data was missing for that: each of them is in `show-platform-audit`. An erasure of before they were signed is told as
  `emptied`: run `erase-from-audit` for that person again.
- **What a business wrote, when it was erased.** Its entries stay, with who did what and when by their ids. The names of things,
  what changed and their reasons go. Who of the platform came in and why stays, so a reason names nobody. Whoever erases the
  business signs that with the same key, and the audit empties itself of no other: a row written in the database erases nobody,
  and `erase-from-audit` refuses a business. The seal of each one was made of a proof of that text and not of the text, so it
  holds without it. An entry of before those proofs keeps its text.

`verify-audit` ends well when it could look, whatever it found: what it says is `isWhole`, in its last line. For a script,
`... | tail -1 | jq --exit-status .isWhole`. It tells twenty things of each seal at most, and says when there are more.

An entry written today with a day of before is told as `dated`. `sealedUntil` says until when everything is in a seal: a
transaction that stays open leaves what came after it for later. **What no seal can tell** is whether an entry was true when it was
written: whoever has the database can add one of right now.

- **The bucket** is one of its own in production, where nothing can be changed or deleted for as long as the audit is kept. With
  the credentials of the store and without that, somebody could take the copies away, and only that would be seen.
- **The key**, `Audit:Seals:SigningKey`, is kept where the backups of the database are not: whoever has both can write another
  history. It is never changed, or every seal of before would be taken for a forged one.
- **With nothing of the platform**, anybody checks a copy with the public key that `verify-audit` shows. Keep it from a day you
  trust: whoever changes the audit may also change what the command shows.

```sh
docker compose --profile apps run --rm jobs verify-audit --reason "Public key" --by Eva \
  | tail -1 | jq --raw-output .publicKey > public.pem
jq --join-output .text 0000000042.json > seal.json
jq --raw-output .signature 0000000042.json | base64 --decode > seal.sig
openssl dgst -sha256 -verify public.pem -signature seal.sig seal.json
```

### After a backup is restored

The transactions of a database restored from a dump count again, and one taken back to an earlier moment lost its last seals.
`pg_upgrade` makes another database too. The job stops and says so, and nothing is sealed until somebody starts again:

1. Stop every host.
2. `verify-audit --from 1`, and keep what it says. `restored` and `copy_ahead` are what is expected. After an earlier moment, so is
   `count` with fewer entries in the seals that were lost, and nothing left in the later ones. `content`, or anything in the
   other seals, was changed by somebody.
3. `start-audit-again`. It compares everything once more, and one seal covers all there is. That seal signs how many did not
   hold, lost ones too: the database cannot tell an entry that was lost from one that was taken. `verify-audit` tells it as `before`
   from then on, and wakes nobody up for it. Its copy is made by the next run of the job.
4. Start the hosts.
5. Erase again whoever was erased since the backup: it brought them back.

It is refused when nothing went back. The seals of a database that is no more cannot be compared again: `onlySigned` says how many
were checked only by their signature.

When the last seal itself was changed, nothing goes on from it. Put `text` and `signature` back in `platform.audit_seals` from its
copy, as the owner. One that has no copy and is not signed was never a seal: delete it.

## When it is not well

| Alert | Says | Do |
| --- | --- | --- |
| `FrappeAuditEntriesLost` | Something happened and its entry was lost: a refusal, a failure to come in, or how many times | Look at the log of the audit in the hosts, and at PostgreSQL and Valkey. What was lost is not written again: say it to whoever trusts the audit. When Valkey lost how many times, the entry says how many are known, one at least. One whose answer Valkey lost is both written and counted: the total may be one more for each |
| `FrappeAuditSealBroken` | The audit is not what was sealed. It is also told with `audit.seal.broken` | Run `verify-audit --from 1`: it says which seal, which month, and which entry when it is one. Compare with a backup of before. It wakes somebody up once for each seal. Nothing puts it right by itself, so `FrappeAuditUnverified` stays until somebody does |
| `FrappeAuditUnverified` | Nobody has found it whole for a day and a half: it is broken, or the job of each day does not run | Look at the job `audit.verify_audit` |
| `FrappeAuditUnsealed` | What was written in the last three hours is in no seal: the job is refused, as after a backup is restored, or a transaction stays open | Look at the job `audit.seal_audit`: what it was refused with says what to do. If it goes well, look for the oldest one in `pg_stat_activity` |
| `FrappeAuditLate` | `purge`: a period is over and has not gone for a day. `room`: there is none for the month to come | Look for a query that never ends on `platform.audit_entries`: a period waits for it |

`frappe.audit.store.size` and `frappe.audit.store.oldest` say what it takes and how far back it goes.

## What whoever runs the platform does with it

They run in the Jobs host ([how](../recipes/add-an-operator-command.md)). Every one says who and why, and is in the audit.

| To | Run |
| --- | --- |
| See the audit of a business | `show-audit --tenant <id>` |
| See what is of none: accounts, sessions, these commands | `show-platform-audit` |
| Tell whether it is what was sealed | `verify-audit`, with `--from 1` for all of it |
| Seal again after a backup is restored | `start-audit-again` |
| Empty it of what is personal of somebody | `erase-from-audit --actor-type person --actor-id <id>` |
| Empty it of a whole business | Nothing: [`erase-business`](support.md) leads to it, within ten minutes |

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
