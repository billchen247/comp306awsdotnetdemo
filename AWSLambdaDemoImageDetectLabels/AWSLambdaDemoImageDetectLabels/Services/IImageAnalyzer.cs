using AWSLambdaDemoImageDetectLabels.Models;

namespace AWSLambdaDemoImageDetectLabels.Services;

public interface IImageAnalyzer
{
    Task<ImageAnalysisResult> AnalyzeAsync(string bucket, string objectKey, CancellationToken cancellationToken);
}
