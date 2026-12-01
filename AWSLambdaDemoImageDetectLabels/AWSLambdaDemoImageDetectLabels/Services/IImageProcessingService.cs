using AWSLambdaDemoImageDetectLabels.Models;

namespace AWSLambdaDemoImageDetectLabels.Services;

public interface IImageProcessingService
{
    Task ProcessAsync(ImageProcessingRequest request, CancellationToken cancellationToken);
}
