# Local environment

```sh
just restore
just up            # PostgreSQL, NATS and telemetry in containers
just run Migrator  # creates the schemas
just run Api       # or Worker, or Jobs
```

Grafana is at <http://localhost:3000>. `just up-all` runs the four hosts in containers instead, as production does.

| To | Run |
| --- | --- |
| Stop and keep the data | `just down` |
| Start again from nothing | `just reset`, then `just up` |
| See every recipe | `just` |

The first `just up` writes the local secrets to `deploy/.env` and `deploy/local/`. They are ignored by Git, differ on
every machine and never go into code, logs or chat.
