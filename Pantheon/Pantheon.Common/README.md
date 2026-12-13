# Pantheon.Common

`Pantheon.Common` contains shared error types used by Pantheon packages. It
does not provide an application host or module system.

```shell
dotnet add package Pantheon.Common
```

## PantheonPackageException

Pantheon uses `PantheonPackageException` when a package detects a configuration
or lifecycle error. Its `Code` property is a stable identifier suitable for
programmatic handling and support diagnostics. The human-readable `Message`
may be more specific to the failure.

Codes consist of a 3-to-12-letter ASCII prefix followed by a number from 1
through 999999. An optional `InnerException` preserves the underlying error
when user-provided code throws.

```csharp
catch (PantheonPackageException exception)
{
    logger.LogError(
        exception,
        "Pantheon operation failed with code {ErrorCode}",
        exception.Code);
    throw;
}
```

The exception constructor validates that the message and code are non-empty
and that the code follows the format above.
