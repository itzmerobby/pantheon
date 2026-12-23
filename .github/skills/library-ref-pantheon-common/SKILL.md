---
name: library-ref-pantheon-common
description: User's guide on using the Pantheon.Common NuGet package. Use when working with Pantheon.Common.
---

# Pantheon.Common

`Pantheon.Common` contains shared error types used by Pantheon packages. It does not provide an application host, module system, or any package dependencies. Install with:

```shell
dotnet add package Pantheon.Common
```

Requires .NET 10 (`net10.0`).

## Public API

Namespace `Pantheon.Common` contains a single public type:

```csharp
public sealed class PantheonPackageException : Exception
{
    public PantheonPackageException(
        string message,
        string code,
        Exception? innerException = null);

    public string Code { get; }
}
```

`Code` is a stable identifier suitable for programmatic handling and support diagnostics; `Message` is human-readable and may be more specific to the failure. `InnerException` preserves the underlying exception when user-provided code throws.

## Usage

```csharp
using Pantheon.Common;

catch (PantheonPackageException exception)
{
    logger.LogError(
        exception,
        "Pantheon operation failed with code {ErrorCode}",
        exception.Code);
    throw;
}
```

Constructing one yourself:

```csharp
throw new PantheonPackageException("Could not load module.", "MYMOD000001", innerException);
```

## Behavior and constraints

- The constructor validates `message` with `ArgumentException.ThrowIfNullOrWhiteSpace(message)` (throws `ArgumentNullException` for `null`, `ArgumentException` for empty/whitespace).
- `code` is validated with `ArgumentException.ThrowIfNullOrWhiteSpace(code)` and must match **3–12 ASCII letters followed by a number from 1 to 999999** (1–6 ASCII digits, parsed as an `int` in `[1, 999999]`). Prefix letters may be uppercase or lowercase; violations throw `ArgumentException` with parameter name `code`.
- Because the numeric part is parsed as an integer, leading zeros are accepted as long as the parsed value is in range (for example, `"PANTHEONMOD000001"`).
- Handle errors by switching on `exception.Code`, not on `Message` text; `Message` is not a stable contract.

## Related packages

Referenced directly by `Pantheon` and `Pantheon.AspNet` (and consumed transitively by other Pantheon packages), which throw `PantheonPackageException` with codes such as `PANTHEONMOD000001`–`PANTHEONMOD000025`. See the `library-ref-pantheon` and `library-ref-pantheon-aspnet` skills for the code tables.
