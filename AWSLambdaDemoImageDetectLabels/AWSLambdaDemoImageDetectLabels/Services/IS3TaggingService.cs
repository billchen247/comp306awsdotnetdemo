using AWSLambdaDemoImageDetectLabels.Models;

namespace AWSLambdaDemoImageDetectLabels.Services;

public interface IS3TaggingService
{
    Task UpdateAnalysisTagsAsync(string bucket, string objectKey, ImageAnalysisResult result, CancellationToken cancellationToken);
    Task<string?> GetContentTypeAsync(string bucket, string objectKey, CancellationToken cancellationToken);
}
