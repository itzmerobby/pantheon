# Pantheon.Storage.S3

`Pantheon.Storage.S3` adds an S3-compatible blob provider to `Pantheon.Storage`.
It works with AWS S3, MinIO, Cloudflare R2, and other S3-compatible services.

```shell
dotnet add package Pantheon.Storage.S3
```

Configure one or more buckets and register `S3StorageModule` after `StorageModule`:

```csharp
application.AddModule<StorageModule>();
application.AddModule<S3StorageModule, S3StorageFluentConfiguration>(
    configuration => configuration.AddBucket(
        bucketName: "uploads",
        region: "us-east-1",
        accessKeyId: Environment.GetEnvironmentVariable("S3_ACCESS_KEY_ID"),
        secretAccessKey: Environment.GetEnvironmentVariable("S3_SECRET_ACCESS_KEY")));
```

Omit `accessKeyId` and `secretAccessKey` to use the default AWS credential chain
(environment variables, shared credentials file, IAM role, or SSO). For MinIO or
R2, pass `serviceUrl` and `forcePathStyle: true`. `ConfigureClient` applies an
`Action<AmazonS3Config>` to every created client (timeouts, retries, proxy).

`PutAsync` requires a seekable stream because S3 needs the content length; it
does not dispose the caller's stream. `Overwrite = false` checks for an existing
object first and returns `Rejected` when found. Objects are streamed on read
without buffering the full body; the caller owns disposal of `BlobContent`.
`ListAsync` follows `ListObjectsV2` pagination.

Authentication and rate-limit failures map to `Unavailable`, missing objects and
buckets to `NotFound`, other 4xx responses to `Rejected`, and 5xx or network
failures to `Unknown`. Caller-requested cancellation is rethrown.
