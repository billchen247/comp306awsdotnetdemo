using AWSLambdaDemoImageDetectLabels.Models;

namespace AWSLambdaDemoImageDetectLabels.Services;

public interface IImageAnalysisRepository
{
    Task<ImageAnalysisRecord?> GetAsync(string imageId, CancellationToken cancellationToken);
    Task UpsertProcessingAsync(ImageAnalysisRecord record, CancellationToken cancellationToken);
    Task UpsertCompletedAsync(ImageAnalysisRecord record, CancellationToken cancellationToken);
    Task UpsertFailedAsync(ImageAnalysisRecord record, CancellationToken cancellationToken);
}
