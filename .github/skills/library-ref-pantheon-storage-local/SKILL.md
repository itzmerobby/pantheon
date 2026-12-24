---
name: library-ref-pantheon-storage-local
description: User's guide on using the Pantheon.Storage.Local NuGet package. Use when working with Pantheon.Storage.Local.
---

# Pantheon.Storage.Local

`Pantheon.Storage.Local` registers a local filesystem blob provider. It targets
`net10.0` and depends on `Pantheon.Storage` and `Pantheon` (no external packages).

```shell
dotnet add package Pantheon.Storage.Local
```

## Public API

Namespace `Pantheon.Storage.Local`:

```csharp
public sealed class LocalStorageFluentConfiguration
{
    public string? RootDirectory { get; }
    public string? Name { get; }
    public LocalStorageFluentConfiguration UseRootDirectory(string path);
    public LocalStorageFluentConfiguration UseName(string name);
}

public sealed class LocalStorageModule :
    IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, LocalStorageFluentConfiguration>
{
    public LocalStorageFluentConfiguration FluentConfiguration { get; }
    public Type[] Dependencies { get; } // [typeof(StorageModule)]
    public void ConfigureBuilder(IApplicationBuilder<IApplication> builder);
    public void ConfigureApplication(IApplication app);
}

public sealed class LocalStorageProvider : IStorageProvider
{
    public const string ProviderType = "Local";
    public LocalStorageProvider(string rootDirectory, string? name = null, ILogger<LocalStorageProvider>? logger = null);
    public string Name { get; }
}
```

`UseRootDirectory` is required; `ConfigureBuilder` resolves it to a full path
and creates the directory. `UseName` overrides `Name` (default `Local`).
`LocalStorageModule` declares `typeof(StorageModule)` as a dependency, so add
`StorageModule` first.

## Behavior and error mapping

- Keys map to nested directories beneath the root using `/` separators.
  `ContentType` and custom metadata are stored in a `.pantheon-metadata`
  sidecar directory under the root; that directory, absolute/traversal paths,
  and keys containing filesystem-invalid characters return `Rejected`.
- `PutAsync` writes to a temporary file and moves it into place atomically.
  `Overwrite = false` returns `Rejected` when the blob already exists.
  Overwriting without new options clears stale sidecar metadata.
- `ListAsync` excludes `.pantheon-metadata` and temporary files; prefix matching
  is a raw string prefix on relative keys.

| Condition | `BlobStatus` |
| --- | --- |
| Successful read/write/delete/list | `Succeeded` |
| Missing blob | `NotFound` |
| Invalid or unsafe key, blob already exists with `Overwrite = false` | `Rejected` |
| Access denied to the root | `Unavailable` |
| Other I/O failure | `Unknown` |

Caller-requested cancellation is rethrown. The module does not inspect the
hosting environment or guard registration; the application controls when it is
registered.
