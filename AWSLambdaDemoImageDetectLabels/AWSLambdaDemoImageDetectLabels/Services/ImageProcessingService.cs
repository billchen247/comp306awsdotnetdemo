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
        var stage = "start";
        ImageAnalysisRecord? record = null;

        log($"[Trace] ProcessAsync started for imageId={imageId}, bucket={request.Bucket}, key={request.ObjectKey}");

        try
        {
            stage = "repository-get-existing";
            log($"[Trace] Loading existing record for imageId={imageId}");
            var existing = await repository.GetAsync(imageId, cancellationToken);
            log($"[Trace] Existing record lookup completed for imageId={imageId}. Found={(existing is not null)}");

            if (existing is not null
                && existing.Status == ProcessingStatuses.Completed
                && string.Equals(existing.ETag, request.ETag, StringComparison.Ordinal))
            {
                log($"found duplicate completed event for imageId={imageId}");
                //return;
            }

            stage = "s3-get-content-type";
            log($"[Trace] Resolving content type for key={request.ObjectKey}");
            var contentType = await s3TaggingService.GetContentTypeAsync(request.Bucket, request.ObjectKey, cancellationToken);
            log($"[Trace] Content type resolved for key={request.ObjectKey}: {contentType}");

            record = existing ?? new ImageAnalysisRecord { ImageId = imageId };
            record.ImageId = imageId;
            record.Bucket = request.Bucket;
            record.ObjectKey = request.ObjectKey;
            record.FileName = "at s3: " + S3ObjectKeyHelper.GetFileName(request.ObjectKey);
            record.ContentType = contentType;
            record.CreatedAt = string.IsNullOrWhiteSpace(record.CreatedAt) ? DateTime.UtcNow.ToString("O") : record.CreatedAt;
            record.ETag = request.ETag;
            record.ObjectSize = request.ObjectSize;

            stage = "repository-upsert-processing";
            log($"[Trace] Writing processing status to repository for imageId={imageId}");
            await repository.UpsertProcessingAsync(record, cancellationToken);
            log($"[Trace] Processing status persisted for imageId={imageId}");

            stage = "rekognition-analyze";
            log($"[Trace] Starting Rekognition analysis for imageId={imageId}");
            var analysis = await imageAnalyzer.AnalyzeAsync(request.Bucket, request.ObjectKey, cancellationToken);
            log($"[Trace] Rekognition analysis completed for imageId={imageId}. labels={analysis.Labels.Count}, faces={analysis.FaceCount}");

            record.Labels = analysis.Labels;
            record.Faces = analysis.Faces;
            record.FaceCount = analysis.FaceCount;

            stage = "s3-update-tags";
            log($"[Trace] Updating S3 analysis tags for imageId={imageId}");
            await s3TaggingService.UpdateAnalysisTagsAsync(request.Bucket, request.ObjectKey, analysis, cancellationToken);
            log($"[Trace] S3 analysis tags updated for imageId={imageId}");

            stage = "repository-upsert-completed";
            log($"[Trace] Writing completed status to repository for imageId={imageId}");
            await repository.UpsertCompletedAsync(record, cancellationToken);
            log($"[Trace] Completed status persisted for imageId={imageId}");

            stage = "output-write";
            log($"[Trace] Writing analysis output for imageId={imageId}");
            await outputWriter.WriteAsync(record, cancellationToken);
            log($"[Trace] Analysis output written for imageId={imageId}");

            log($"[Trace] ProcessAsync finished successfully for imageId={imageId}");
        }
        catch (OperationCanceledException ex)
        {
            log($"Processing cancelled for imageId={imageId}, key={request.ObjectKey}, stage={stage}: {ex.Message}");
            await TryUpsertFailedAsync(record, imageId, request.ObjectKey, BuildSafeErrorMessage(ex), cancellationToken);
            throw;
        }
        catch (Exception ex)
        {
            log($"Processing failed for imageId={imageId}, key={request.ObjectKey}, stage={stage}: {ex}");
            await TryUpsertFailedAsync(record, imageId, request.ObjectKey, BuildSafeErrorMessage(ex), cancellationToken);
            throw;
        }
    }

    public static string GenerateImageId(string bucket, string key)
    {
        var input = $"{bucket}:{key}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private async Task TryUpsertFailedAsync(
        ImageAnalysisRecord? record,
        string imageId,
        string objectKey,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        if (record is null)
        {
            log($"[Trace] Failure occurred before record initialization for imageId={imageId}, key={objectKey}. Skipping failed-status upsert.");
            return;
        }

        record.ErrorMessage = errorMessage;

        try
        {
            log($"[Trace] Writing failed status to repository for imageId={imageId}");
            await repository.UpsertFailedAsync(record, cancellationToken);
            log($"[Trace] Failed status persisted for imageId={imageId}");
        }
        catch (Exception updateException)
        {
            log($"Failed to update failure status for imageId={imageId}: {updateException}");
        }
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
