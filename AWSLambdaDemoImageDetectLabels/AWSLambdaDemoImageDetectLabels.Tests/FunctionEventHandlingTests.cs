using Amazon.Lambda.Core;
using Amazon.Lambda.S3Events;
using AWSLambdaDemoImageDetectLabels;
using AWSLambdaDemoImageDetectLabels.Configuration;
using AWSLambdaDemoImageDetectLabels.Models;
using AWSLambdaDemoImageDetectLabels.Services;

namespace AWSLambdaDemoImageDetectLabels.Tests;

public class FunctionEventHandlingTests
{
    [Fact]
    public async Task FunctionHandler_Processes_OnlySupportedUploads()
    {
        var processor = new CapturingProcessor();
        var function = new Function(new AppConfig { UploadPrefix = "uploads/" }, processor);

        var s3Event = new S3Event
        {
            Records =
            [
                CreateRecord("images", "uploads%2Fdog.jpg"),
                CreateRecord("images", "uploads%2Fdoc.txt"),
                CreateRecord("images", "analysis%2Fdog.jpg")
            ]
        };

        await function.FunctionHandler(s3Event, new TestLambdaContext());

        Assert.Single(processor.Requests);
        Assert.Equal("uploads/dog.jpg", processor.Requests[0].ObjectKey);
    }

    [Fact]
    public async Task FunctionHandler_HandlesDuplicateRecords_IdempotentlyByRequest()
    {
        var processor = new CapturingProcessor();
        var function = new Function(new AppConfig { UploadPrefix = "uploads/" }, processor);

        var record = CreateRecord("images", "uploads%2Fcat.png");
        var s3Event = new S3Event { Records = [record, record] };

        await function.FunctionHandler(s3Event, new TestLambdaContext());

        Assert.Equal(2, processor.Requests.Count);
    }

    private static S3Event.S3EventNotificationRecord CreateRecord(string bucket, string key)
        => new()
        {
            S3 = new S3Event.S3Entity
            {
                Bucket = new S3Event.S3BucketEntity { Name = bucket },
                Object = new S3Event.S3ObjectEntity { Key = key, ETag = "etag", Size = 1 }
            }
        };

    private sealed class CapturingProcessor : IImageProcessingService
    {
        public List<ImageProcessingRequest> Requests { get; } = [];

        public Task ProcessAsync(ImageProcessingRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.CompletedTask;
        }
    }

    private sealed class TestLambdaContext : ILambdaContext
    {
        public string AwsRequestId => Guid.NewGuid().ToString();
        public IClientContext ClientContext => null!;
        public string FunctionName => "test";
        public string FunctionVersion => "1";
        public ICognitoIdentity Identity => null!;
        public string InvokedFunctionArn => "arn:aws:lambda:test";
        public ILambdaLogger Logger { get; } = new TestLambdaLogger();
        public string LogGroupName => "group";
        public string LogStreamName => "stream";
        public int MemoryLimitInMB => 512;
        public TimeSpan RemainingTime => TimeSpan.FromMinutes(1);

        private sealed class TestLambdaLogger : ILambdaLogger
        {
            public void Log(string message) { }
            public void LogLine(string message) { }
        }
    }
}
