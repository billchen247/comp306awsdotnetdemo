using AWSLambdaDemoImageDetectLabels.Models;

namespace AWSLambdaDemoImageDetectLabels.Services;

public interface IAnalysisOutputWriter
{
    Task WriteAsync(ImageAnalysisRecord record, CancellationToken cancellationToken);
}
