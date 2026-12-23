---
name: library-ref-pantheon-error-reporting
description: User's guide on using the Pantheon.ErrorReporting NuGet package. Use when working with Pantheon.ErrorReporting.
---

# Pantheon.ErrorReporting

`Pantheon.ErrorReporting` provides provider-neutral contracts for capturing exceptions and messages. It does not initialize or send reports to a monitoring service.

```shell
dotnet add package Pantheon.ErrorReporting
```

## Public API

Namespace `Pantheon.ErrorReporting` (no external package dependencies).

- `public enum ErrorSeverity { Debug, Information, Warning, Error, Fatal }` — describes the severity of an error report.

- `public sealed class ErrorReportContext`
  - `public IReadOnlyDictionary<string, string> Tags { get; init; } = new Dictionary<string, string>();`
  - `public IReadOnlyDictionary<string, object?> Properties { get; init; } = new Dictionary<string, object?>();`
  - `public string? UserId { get; init; }`
  - `public string? UserName { get; init; }`

- `public interface IErrorReporter`
  - `Task CaptureExceptionAsync(Exception exception, ErrorReportContext? context = null, CancellationToken cancellationToken = default);`
  - `Task CaptureMessageAsync(string message, ErrorSeverity severity = ErrorSeverity.Error, ErrorReportContext? context = null, CancellationToken cancellationToken = default);`
  - `Task FlushAsync(CancellationToken cancellationToken = default);`

- `public sealed class NullErrorReporter : IErrorReporter` — discards reports. `CaptureExceptionAsync` throws `ArgumentNullException.ThrowIfNull(exception)`; `CaptureMessageAsync` throws `ArgumentException.ThrowIfNullOrWhiteSpace(message)`; all three methods call `cancellationToken.ThrowIfCancellationRequested()` and return `Task.CompletedTask`.

## Usage

Inject `IErrorReporter` and await its capture methods:

```csharp
using Pantheon.ErrorReporting;

public sealed class OrderService
{
    private readonly IErrorReporter errorReporter;

    public OrderService(IErrorReporter errorReporter)
    {
        this.errorReporter = errorReporter;
    }

    public async Task PlaceOrderAsync()
    {
        try
        {
            // Application operation.
        }
        catch (Exception exception)
        {
            await errorReporter.CaptureExceptionAsync(
                exception,
                new ErrorReportContext
                {
                    Tags =
                    {
                        ["operation"] = "place-order"
                    },
                    Properties =
                    {
                        ["orderId"] = 42
                    },
                    UserId = "customer-123"
                });
            throw;
        }
    }
}
```

Use `CaptureMessageAsync` for provider-visible events without an exception, and `FlushAsync` to request delivery of pending reports before shutdown or a process-sensitive boundary.

## Behavior and constraints

- `Tags` and `Properties` are read-only dictionary references initialized to empty dictionaries; use collection initializers as shown above to add entries (assigning a new dictionary is also possible via `init`).
- `ErrorSeverity.Error` is the default for `CaptureMessageAsync`; `context` and `cancellationToken` are optional on capture calls.
- This package registers nothing in DI by itself. `NullErrorReporter` discards reports; provider packages replace it with an implementation that registers `IErrorReporter` in dependency injection.
- Capture and flush are asynchronous — await them. Application services should depend on `IErrorReporter` rather than on a specific provider.

## Related packages

- `Pantheon.ErrorReporting.Sentry` — registers Sentry as `IErrorReporter` for Generic Host and ASP.NET Core applications.
