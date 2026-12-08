# Contract: Exported Logs And Traces

Destination and resource: `OTEL_EXPORTER_OTLP_ENDPOINT`, `OTEL_SERVICE_NAME` (existing settings). Signals: metrics (unchanged), traces, logs.

## Request Span (FR-002, FR-005)

One server span per API request, from ASP.NET Core instrumentation. Name: `{method} {route}`.

Allowed attributes; every other attribute is removed before export:

| Attribute | Value |
|---|---|
| `http.request.method` | Request method |
| `http.route` | Route template, never the concrete path |
| `http.response.status_code` | Status code |
| `url.scheme` | `http` / `https` |
| `server.address`, `server.port` | Host and port |
| `network.protocol.version` | HTTP version |
| `error.type` | Exception type name or status code, on failure |

Removed in particular: `url.path`, `url.query`, `user_agent.original`, `client.address`, request and response headers.

Duration: span start and end. Status: `Error` on 5xx.

Events: only `exception`, added by `ApiExceptionHandler` on an unhandled exception, with `exception.type` (full type name) and `exception.stacktrace` (redacted, below). No `exception.message`.
An Activity's events cannot be removed, so a span carrying any other event is not exported.

## Log Record (FR-001, FR-003, FR-005, FR-008)

| Field | Value |
|---|---|
| Severity | The call's level; levels from `appsettings*.json` |
| Body | Formatted message |
| Attributes | The template's named values and `{OriginalFormat}`; no scopes |
| Trace and span ids | The current request span's, when written during a request |
| `exception.type` | Full name of the original exception type |
| `exception.stacktrace` | Redacted stack trace |

No record carries `exception.message`. A named value that is an exception is exported as its type name, with the template as the body. Records from `Microsoft.AspNetCore.Hosting.Diagnostics` and `System.Net.Http.HttpClient` are not exported (they carry full URLs). Records from `Microsoft.EntityFrameworkCore.Update` and `Microsoft.EntityFrameworkCore.Query` are not exported (their error messages embed the full exception text).

## Redacted Stack Trace (FR-008)

For the exception and each inner exception, outermost first: its full type name on one line, then the frames of its `StackTrace` property. Inner exceptions are introduced by ` ---> `. Never contains `Exception.Message` or `Exception.ToString()` output. `RedactedException.ToString()` returns the same text, so non-exported log providers receive no message either.
