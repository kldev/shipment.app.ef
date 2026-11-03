# libs

Code shared by Shipment's processes (the host `apps/Shipment.Web` and the runner `apps/Shipment.Runner`). The
libraries are added to projects by `ProjectReference`, not NuGet. Package versions are in `Directory.Packages.props`.

| Project | What is in it |
|---|---|
| `Shipment.Domain/` | entities and rules per bounded context, `Result`/`Error`, the operator's time, distances (ADR 0013) |
| `Shipment.Persistence/` | `ShipmentDbContext`, entity configurations, the EF Core migrations - the only source of the schema |
| `Shipment.Application/` | vertical slices per bounded context: one file per operation with its input, endpoint and handler (ADR 0014) |
| `Shipment.Messaging.Contracts/` | outbox messages (`messaging.outbox_messages`) and the runner's queue (ADR 0007) |
| `Shipment.Geo/` | geometry helpers for routes on the map |
| `Shipment.Emails/` | SMTP sending (MailKit) and the customer's order e-mails as Liquid templates (Fluid), embedded |
| `Shipment.Observability/` | Serilog and OpenTelemetry (OTLP only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set), Npgsql and HTTP instrumentation |
| `Shipment.Observability.AspNetCore/` | the same for ASP.NET Core: request instrumentation, one log line per request |

`Shipment.Emails` and the two `Shipment.Observability*` projects are general-purpose infrastructure;
`scripts/inspect-code.sh` skips them.
