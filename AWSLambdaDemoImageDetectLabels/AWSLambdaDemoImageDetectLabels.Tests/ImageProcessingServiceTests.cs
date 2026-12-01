using AWSLambdaDemoImageDetectLabels.Models;
using AWSLambdaDemoImageDetectLabels.Services;

namespace AWSLambdaDemoImageDetectLabels.Tests;

public class ImageProcessingServiceTests
{
    [Fact]
    public async Task ProcessAsync_Completes_HappyPath()
    {
        var analyzer = new FakeAnalyzer();
        var tags = new FakeTaggingService();
        var repository = new FakeRepository();
        var output = new FakeOutputWriter();
        var service = new ImageProcessingService(analyzer, tags, repository, output, _ => { });

        await service.ProcessAsync(new ImageProcessingRequest { Bucket = "b", ObjectKey = "uploads/a.jpg", ETag = "1" }, CancellationToken.None);

        Assert.Equal(1, analyzer.CallCount);
        Assert.Equal(1, tags.UpdateCalls);
        Assert.Equal(1, repository.CompletedCalls);
        Assert.Equal(1, output.WriteCalls);
        Assert.Equal(ProcessingStatuses.Completed, repository.LastRecord?.Status);
    }

    [Fact]
    public async Task ProcessAsync_OnFailure_UpdatesFailed_AndThrows()
    {
        var analyzer = new FakeAnalyzer { ThrowOnAnalyze = true };
        var tags = new FakeTaggingService();
        var repository = new FakeRepository();
        var output = new FakeOutputWriter();
        var service = new ImageProcessingService(analyzer, tags, repository, output, _ => { });

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ProcessAsync(new ImageProcessingRequest
        {
            Bucket = "b",
            ObjectKey = "uploads/a.jpg",
            ETag = "1"
        }, CancellationToken.None));

        Assert.Equal(1, repository.FailedCalls);
        Assert.Equal(ProcessingStatuses.Failed, repository.LastRecord?.Status);
    }

    [Fact]
    public async Task ProcessAsync_DuplicateCompletedEvent_SkipsRekognition()
    {
        var analyzer = new FakeAnalyzer();
        var tags = new FakeTaggingService();
        var repository = new FakeRepository
        {
            Existing = new ImageAnalysisRecord
            {
                ImageId = ImageProcessingService.GenerateImageId("b", "uploads/a.jpg"),
                Status = ProcessingStatuses.Completed,
                ETag = "same"
            }
        };
        var output = new FakeOutputWriter();
        var service = new ImageProcessingService(analyzer, tags, repository, output, _ => { });

        await service.ProcessAsync(new ImageProcessingRequest { Bucket = "b", ObjectKey = "uploads/a.jpg", ETag = "same" }, CancellationToken.None);

        Assert.Equal(0, analyzer.CallCount);
        Assert.Equal(0, repository.ProcessingCalls);
    }

    private sealed class FakeAnalyzer : IImageAnalyzer
    {
        public int CallCount { get; private set; }
        public bool ThrowOnAnalyze { get; init; }

        public Task<ImageAnalysisResult> AnalyzeAsync(string bucket, string objectKey, CancellationToken cancellationToken)
        {
            CallCount++;
            if (ThrowOnAnalyze)
            {
                throw new InvalidOperationException("Rekognition failed");
            }

            return Task.FromResult(new ImageAnalysisResult
            {
                Labels = [new() { Name = "Dog", Confidence = 99 }],
                Faces = [new() { Confidence = 98, BoundingBox = new BoundingBoxDto() }]
            });
        }
    }

    private sealed class FakeTaggingService : IS3TaggingService
    {
        public int UpdateCalls { get; private set; }

        public Task<string?> GetContentTypeAsync(string bucket, string objectKey, CancellationToken cancellationToken)
            => Task.FromResult<string?>("image/jpeg");

        public Task UpdateAnalysisTagsAsync(string bucket, string objectKey, ImageAnalysisResult result, CancellationToken cancellationToken)
        {
            UpdateCalls++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeRepository : IImageAnalysisRepository
    {
        public ImageAnalysisRecord? Existing { get; init; }
        public int ProcessingCalls { get; private set; }
        public int CompletedCalls { get; private set; }
        public int FailedCalls { get; private set; }
        public ImageAnalysisRecord? LastRecord { get; private set; }

        public Task<ImageAnalysisRecord?> GetAsync(string imageId, CancellationToken cancellationToken)
            => Task.FromResult(Existing);

        public Task UpsertProcessingAsync(ImageAnalysisRecord record, CancellationToken cancellationToken)
        {
            ProcessingCalls++;
            LastRecord = record;
            return Task.CompletedTask;
        }

        public Task UpsertCompletedAsync(ImageAnalysisRecord record, CancellationToken cancellationToken)
        {
            CompletedCalls++;
            LastRecord = record;
            return Task.CompletedTask;
        }

        public Task UpsertFailedAsync(ImageAnalysisRecord record, CancellationToken cancellationToken)
        {
            FailedCalls++;
            LastRecord = record;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeOutputWriter : IAnalysisOutputWriter
    {
        public int WriteCalls { get; private set; }

        public Task WriteAsync(ImageAnalysisRecord record, CancellationToken cancellationToken)
        {
            WriteCalls++;
            return Task.CompletedTask;
        }
    }
}
