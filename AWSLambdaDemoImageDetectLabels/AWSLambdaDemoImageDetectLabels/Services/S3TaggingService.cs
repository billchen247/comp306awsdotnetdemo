using Amazon.S3;
using Amazon.S3.Model;
using AWSLambdaDemoImageDetectLabels.Models;

namespace AWSLambdaDemoImageDetectLabels.Services;

public sealed class S3TaggingService(IAmazonS3 s3Client) : IS3TaggingService
{
    private const string AiPrefix = "AI:";

    public async Task<string?> GetContentTypeAsync(string bucket, string objectKey, CancellationToken cancellationToken)
    {
        var response = await s3Client.GetObjectMetadataAsync(new GetObjectMetadataRequest
        {
            BucketName = bucket,
            Key = objectKey
        }, cancellationToken);

        return response.Headers.ContentType;
    }

    public async Task UpdateAnalysisTagsAsync(string bucket, string objectKey, ImageAnalysisResult result, CancellationToken cancellationToken)
    {
        var existing = await s3Client.GetObjectTaggingAsync(new GetObjectTaggingRequest
        {
            BucketName = bucket,
            Key = objectKey
        }, cancellationToken);

        var mergedTags = BuildMergedTags(existing.Tagging, result);

        await s3Client.PutObjectTaggingAsync(new PutObjectTaggingRequest
        {
            BucketName = bucket,
            Key = objectKey,
            Tagging = new Tagging { TagSet = mergedTags }
        }, cancellationToken);
    }

    public static List<Tag> BuildMergedTags(List<Tag> existingTags, ImageAnalysisResult result)
    {
        var nonAiTags = existingTags
            .Where(tag => !tag.Key.StartsWith(AiPrefix, StringComparison.OrdinalIgnoreCase))
            .Select(tag => new Tag
            {
                Key = tag.Key,
                Value = tag.Value
            })
            .ToList();

        var aiTags = BuildAiTags(result);

        var merged = new List<Tag>(nonAiTags);
        foreach (var tag in aiTags)
        {
            if (merged.Count >= 10)
            {
                break;
            }

            merged.Add(tag);
        }

        return merged;
    }

    public static List<Tag> BuildAiTags(ImageAnalysisResult result)
    {
        var tags = new List<Tag>
        {
            CreateTag("AI:Status", ProcessingStatuses.Completed),
            CreateTag("AI:FaceCount", result.FaceCount.ToString())
        };

        for (var i = 0; i < Math.Min(3, result.Labels.Count); i++)
        {
            tags.Add(CreateTag($"AI:Label{i + 1}", result.Labels[i].Name));
        }

        return tags;
    }

    private static Tag CreateTag(string key, string value)
        => new()
        {
            Key = TrimForTag(key, 128),
            Value = TrimForTag(value, 256)
        };

    private static string TrimForTag(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];
}
