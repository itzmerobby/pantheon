using Pantheon.Storage;
using Xunit;

namespace Pantheon.Storage.Tests;

public sealed class StorageKeysTests
{
    [Theory]
    [InlineData("file.txt")]
    [InlineData("avatars/user/42.png")]
    [InlineData("a/b/c")]
    [InlineData(".hidden")]
    [InlineData("file..name")]
    public void IsValid_AcceptsNormalKeys(string key)
    {
        Assert.True(StorageKeys.IsValid(key));
        Assert.Equal(key, StorageKeys.Normalize(key));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/leading")]
    [InlineData("trailing/")]
    [InlineData("empty//segment")]
    [InlineData("a/./b")]
    [InlineData("a/../b")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("back\\slash")]
    [InlineData("control\u0001char")]
    public void IsValid_RejectsInvalidKeys(string? key)
    {
        Assert.False(StorageKeys.IsValid(key));
        Assert.ThrowsAny<ArgumentException>(() => StorageKeys.Normalize(key!));
    }

    [Fact]
    public void Normalize_RejectsKeysLongerThanMaximum()
    {
        var key = new string('a', StorageKeys.MaxLength + 1);

        Assert.False(StorageKeys.IsValid(key));
        Assert.Throws<ArgumentException>(() => StorageKeys.Normalize(key));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("photos/", "photos/")]
    [InlineData("photos/user-", "photos/user-")]
    public void ValidatePrefix_PreservesValidPrefix(string? prefix, string? expected)
    {
        Assert.Equal(expected, StorageKeys.ValidatePrefix(prefix));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("../secret")]
    [InlineData("a//b")]
    public void ValidatePrefix_RejectsInvalidPrefix(string prefix)
    {
        Assert.Throws<ArgumentException>(() => StorageKeys.ValidatePrefix(prefix));
    }
}
