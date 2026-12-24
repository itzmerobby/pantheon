# Pantheon.Storage.Local

`Pantheon.Storage.Local` adds a local filesystem blob provider to `Pantheon.Storage`.

```shell
dotnet add package Pantheon.Storage.Local
```

Configure a root directory and register `LocalStorageModule` after `StorageModule`:

```csharp
application.AddModule<StorageModule>();
application.AddModule<LocalStorageModule, LocalStorageFluentConfiguration>(
    configuration => configuration.UseRootDirectory("./uploads"));
```

`UseName` overrides the provider name (default `Local`). The module creates the
root directory if it does not exist and does not inspect the hosting
environment; the application decides when to register it.

Blobs are stored as files beneath the root directory with `/` keys mapped to
nested directories. Writes go to a temporary file in the target directory and
are moved into place atomically. `ContentType` and custom metadata are persisted
in a sidecar directory (`.pantheon-metadata`) under the root; that directory and
keys containing characters invalid on the local filesystem are rejected.
`Overwrite = false` returns `Rejected` when the blob already exists.

`NotFound` is returned for missing blobs, `Unavailable` for access denied,
`Rejected` for invalid keys, and `Unknown` for other I/O failures. Caller-requested
cancellation is rethrown.
