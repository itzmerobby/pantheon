# Pantheon.ErrorReporting

`Pantheon.ErrorReporting` provides provider-neutral contracts for capturing
exceptions and messages. It does not initialize or send reports to a monitoring
service.

```shell
dotnet add package Pantheon.ErrorReporting
```

## Report errors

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

Use `CaptureMessageAsync` for provider-visible events that do not have an
exception. `FlushAsync` requests delivery of pending reports before shutdown
or a process-sensitive boundary.

## No-op implementation

`NullErrorReporter` discards reports. Provider packages can replace it with an
implementation that registers `IErrorReporter` in dependency injection.
