# Add an alert

There is no generator: an alert is one attribute on the class that owns the metric it watches. Copy
`WidgetsTelemetry`, in `tests/Reference/Widgets`.

```csharp
[Alert(
    "FrappeOrdersLate",
    "Orders of {{ $labels.frappe_orders_kitchen }} are late.",
    Grows = "frappe.orders.late",
    By = ["frappe.orders.kitchen"],
    Window = "1h"
)]
internal static class OrdersTelemetry
```

`just alerts` prints the rules of Prometheus: the platform's, and a group per module with what it declares.

## Then

1. Say what fires it. A counter that `Grows`, or a PromQL `Expression` for anything else.
2. Add a case to `alerts.tests.yaml`, in `tests/Tools/Frappe.Cli.IntegrationTests`: when it fires and when it does not.
   One that takes days goes in `alerts.days.tests.yaml`, which looks every ten minutes: every minute of days is slow.
3. Read the snapshot of the alerts before `just accept-snapshots`.
4. Run `just check`.

## Rules

- The name starts with `Frappe` and the module, and no other alert of the platform or of a module has it: a
  notification carries the name and nothing else.
- `Grows` and `By` take the counter and its labels as the code names them, with dots, for a counter with no unit. The
  summary and an `Expression` take the names Prometheus gives them: `frappe_orders_kitchen`,
  `frappe_orders_late_total`.
- No metric has `total` or `seconds` as a word of its name: Prometheus adds them, once and at the end.
- A test checks that the code makes the metric, and not that it has the labels the alert names: the case in
  `alerts.tests.yaml` and a look at the running stack do.
- Each start of a host is another series, and `increase` does not see what a series had when it appeared, nor what
  happened while nobody read the metrics. `Grows` counts both, and takes nothing old for new after such a pause. An
  `Expression` of a counter does the same as `FrappeBranchesOddClosures`: what it has over the last it had before.
- What runs more than once for a request, as authorization does, counts each try: an `Expression` that compares with the
  good ones multiplies them.
- An alert tells a person to do something. What nobody would act on is a metric, and not an alert.
- `Page` wakes someone up. Use it when waiting until the morning costs data or money; everything else is a `Ticket`.
- An objective of a command is not an alert of the module: declare it with `[Slo]`.
