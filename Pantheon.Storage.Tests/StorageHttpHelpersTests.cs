using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Pantheon.Storage;
using Xunit;

namespace Pantheon.Storage.Tests;

public sealed class StorageHttpHelpersTests
{
    [Theory]
    [InlineData(HttpStatusCode.NotFound, BlobStatus.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests, BlobStatus.Unavailable)]
    [InlineData(HttpStatusCode.Unauthorized, BlobStatus.Unavailable)]
    [InlineData(HttpStatusCode.Forbidden, BlobStatus.Unavailable)]
    [InlineData(HttpStatusCode.BadRequest, BlobStatus.Rejected)]
    [InlineData(HttpStatusCode.InternalServerError, BlobStatus.Unknown)]
    public void MapHttpStatus_MapsStatusCodes(HttpStatusCode status, BlobStatus expected)
    {
        var result = StorageHttpHelpers.MapHttpStatus(
            status,
            "ErrorCode",
            "Provider",
            NullLogger.Instance);

        Assert.Equal(expected, result.Status);
    }
}
