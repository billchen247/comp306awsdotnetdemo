using AWSLambdaDemoImageDetectLabels.Utilities;

namespace AWSLambdaDemoImageDetectLabels.Tests;

public class S3ObjectKeyHelperTests
{
    [Fact]
    public void DecodeKey_Decodes_UrlEncoded_And_Spaces()
    {
        var decoded = S3ObjectKeyHelper.DecodeKey("uploads%2Fmy+cat%20photo.JPG");

        Assert.Equal("uploads/my cat photo.JPG", decoded);
    }

    [Theory]
    [InlineData("uploads/cat.jpg", true)]
    [InlineData("uploads/cat.JPEG", true)]
    [InlineData("uploads/cat.png", true)]
    [InlineData("uploads/cat.gif", false)]
    public void IsSupportedImage_Validates_Extensions(string key, bool expected)
    {
        Assert.Equal(expected, S3ObjectKeyHelper.IsSupportedImage(key));
    }

    [Theory]
    [InlineData("uploads/a.jpg", "uploads/", true)]
    [InlineData("Uploads/a.jpg", "uploads/", true)]
    [InlineData("analysis/a.jpg", "uploads/", false)]
    public void IsInPrefix_Filters_ByUploadPrefix(string key, string prefix, bool expected)
    {
        Assert.Equal(expected, S3ObjectKeyHelper.IsInPrefix(key, prefix));
    }
}
