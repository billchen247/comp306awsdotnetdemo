using AWSStepFunctionImageDetect.Helpers;
using Xunit;

namespace AWSStepFunctionImageDetect.Tests;

public class S3ObjectKeyHelperTests
{
    [Fact]
    public void DecodeKey_HandlesPlusAndEncoding()
    {
        var decoded = S3ObjectKeyHelper.DecodeKey("uploads%2Fmy+photo%20(1).JPG");
        Assert.Equal("uploads/my photo (1).JPG", decoded);
    }

    [Theory]
    [InlineData("uploads/a.jpg", true)]
    [InlineData("Uploads/a.jpeg", true)]
    [InlineData("uploads/a.png", true)]
    [InlineData("uploads/a.gif", false)]
    public void IsSupportedImage_IsCaseInsensitive(string key, bool expected)
    {
        Assert.Equal(expected, S3ObjectKeyHelper.IsSupportedImage(key));
    }

    [Theory]
    [InlineData("uploads/a.jpg", "uploads/", true)]
    [InlineData("Uploads/a.jpg", "uploads/", true)]
    [InlineData("other/a.jpg", "uploads/", false)]
    public void IsInPrefix_WorksCaseInsensitive(string key, string prefix, bool expected)
    {
        Assert.Equal(expected, S3ObjectKeyHelper.IsInPrefix(key, prefix));
    }

    [Fact]
    public void GenerateImageId_IsDeterministic()
    {
        var one = S3ObjectKeyHelper.GenerateImageId("b", "uploads/a.jpg");
        var two = S3ObjectKeyHelper.GenerateImageId("b", "uploads/a.jpg");

        Assert.Equal(one, two);
        Assert.Equal(64, one.Length);
    }
}
