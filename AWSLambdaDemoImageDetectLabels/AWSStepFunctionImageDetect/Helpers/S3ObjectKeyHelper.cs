using System.Security.Cryptography;
using System.Text;
using System.Web;

namespace AWSStepFunctionImageDetect.Helpers;

public static class S3ObjectKeyHelper
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png"
    };

    public static string DecodeKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return string.Empty;
        }

        return HttpUtility.UrlDecode(key.Replace('+', ' ')) ?? string.Empty;
    }

    public static bool IsInPrefix(string key, string uploadPrefix)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(uploadPrefix))
        {
            return true;
        }

        return key.StartsWith(uploadPrefix, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsSupportedImage(string key)
    {
        var extension = Path.GetExtension(key);
        return SupportedExtensions.Contains(extension);
    }

    public static string GetFileName(string key) => Path.GetFileName(key);

    public static string GenerateImageId(string bucket, string key)
    {
        var input = $"{bucket}:{key}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static string BuildExecutionName(string bucket, string key, string? etag)
    {
        var raw = $"{bucket}:{key}:{etag ?? string.Empty}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hash).ToLowerInvariant()[..52];
    }
}
