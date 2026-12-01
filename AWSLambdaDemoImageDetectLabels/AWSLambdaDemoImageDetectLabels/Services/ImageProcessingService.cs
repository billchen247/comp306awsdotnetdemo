using System.Security.Cryptography;
using System.Text;
using AWSLambdaDemoImageDetectLabels.Models;
using AWSLambdaDemoImageDetectLabels.Utilities;

namespace AWSLambdaDemoImageDetectLabels.Services;

public sealed class ImageProcessingService(
    IImageAnalyzer imageAnalyzer,
    IS3TaggingService s3TaggingService,
    IImageAnalysisRepository repository,
    IAnalysisOutputWriter outputWriter,
    Action<string> log) : IImageProcessingService
{
    public async Task ProcessAsync(ImageProcessingRequest request, CancellationToken cancellationToken)
    {
        var imageId = GenerateImageId(request.Bucket, request.ObjectKey);
        var existing = await repository.GetAsync(imageId, cancellationToken);

        if (existing is not null
            && existing.Status == ProcessingStatuses.Completed
            && string.Equals(existing.ETag, request.ETag, StringComparison.Ordinal))
        {
            log($"Skipping duplicate completed event for imageId={imageId}");
            return;
        }

        var contentType = await s3TaggingService.GetContentTypeAsync(request.Bucket, request.ObjectKey, cancellationToken);

        var record = new ImageAnalysisRecord
        {
            ImageId = imageId,
            Bucket = request.Bucket,
            ObjectKey = request.ObjectKey,
            FileName = S3ObjectKeyHelper.GetFileName(request.ObjectKey),
            ContentType = contentType,
            CreatedAt = existing?.CreatedAt ?? DateTime.UtcNow.ToString("O"),
            ETag = request.ETag,
            ObjectSize = request.ObjectSize
        };

        await repository.UpsertProcessingAsync(record, cancellationToken);

        try
        {
            var analysis = await imageAnalyzer.AnalyzeAsync(request.Bucket, request.ObjectKey, cancellationToken);
            record.Labels = analysis.Labels;
            record.Faces = analysis.Faces;
            record.FaceCount = analysis.FaceCount;

            await s3TaggingService.UpdateAnalysisTagsAsync(request.Bucket, request.ObjectKey, analysis, cancellationToken);
            await repository.UpsertCompletedAsync(record, cancellationToken);
            await outputWriter.WriteAsync(record, cancellationToken);
        }
        catch (Exception ex)
        {
            log($"Processing failed for imageId={imageId}, key={request.ObjectKey}: {ex.Message}");
            record.ErrorMessage = BuildSafeErrorMessage(ex);

            try
            {
                await repository.UpsertFailedAsync(record, cancellationToken);
            }
            catch (Exception updateException)
            {
                log($"Failed to update failure status for imageId={imageId}: {updateException.Message}");
            }

            throw;
        }
    }

    public static string GenerateImageId(string bucket, string key)
    {
        var input = $"{bucket}:{key}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string BuildSafeErrorMessage(Exception exception)
    {
        var message = exception.Message;
        if (string.IsNullOrWhiteSpace(message))
        {
            return "Unexpected processing error.";
        }

        return message.Length <= 500 ? message : message[..500];
    }
}
