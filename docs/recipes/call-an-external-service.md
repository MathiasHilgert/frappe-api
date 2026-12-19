# Call an external service

There is no generator: what a provider looks like is different every time. Copy the calibrator of
`tests/Reference/Widgets`.

| Piece | Where | Example |
| --- | --- | --- |
| The port, in the words of the module | Application, `Ports` | `ICalibrationGateway` |
| The adapter, its options and their validator | Infrastructure, a folder per provider | `CalibratorGateway`, `CalibratorOptions` |
| The registration | The module class | `module.AddGateway<...>()` in `WidgetsModule` |
| The provider in tests | Integration tests | `CalibratorServer` |

## Rules

- Never call it inside a transaction that changes data. Record the intention, commit, and call from a command that is an
  `[ExternalEffect]`.
- Send a key that makes a repeated call harmless, the same on every attempt.
- Not knowing whether it worked is its own outcome. It is neither success nor failure.
- Every outside call is retried by default. A service whose calls are counted or paid, or that has a fallback of its
  own, is asked once: `module.AskOnce<TPort>()` takes the retries off and keeps the breaker.
- A path that carries a value nobody should find in telemetry, such as an id that stands for a person or an address,
  is named by its template: `request.RecordedAs("v1/people/{person}")`. Logs and traces then say the template. A query
  is never recorded.
- A new package needs approval before it is added.
