using System.Text;
using System.Text.Json;
using Amazon.S3;
using Amazon.S3.Model;
using AWSLambdaDemoImageDetectLabels.Configuration;
using AWSLambdaDemoImageDetectLabels.Models;

namespace AWSLambdaDemoImageDetectLabels.Services;

public sealed class S3AnalysisOutputWriter(IAmazonS3 s3Client, AppConfig config) : IAnalysisOutputWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    public Task WriteAsync(ImageAnalysisRecord record, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(config.AnalysisOutputPrefix))
        {
            return Task.CompletedTask;
        }

        var fileName = record.ObjectKey.StartsWith(config.UploadPrefix, StringComparison.OrdinalIgnoreCase)
            ? record.ObjectKey[config.UploadPrefix.Length..]
            : record.ObjectKey;

        var outputKey = $"{config.AnalysisOutputPrefix}{fileName}.json";
        var payload = JsonSerializer.Serialize(record, JsonOptions);

        return s3Client.PutObjectAsync(new PutObjectRequest
        {
            BucketName = record.Bucket,
            Key = outputKey,
            ContentType = "application/json",
            InputStream = new MemoryStream(Encoding.UTF8.GetBytes(payload))
        }, cancellationToken);
    }
}
