using Amazon.DynamoDBv2;
using Amazon.Lambda.Core;
using Amazon.Lambda.S3Events;
using Amazon.Rekognition;
using Amazon.S3;
using AWSLambdaDemoImageDetectLabels.Configuration;
using AWSLambdaDemoImageDetectLabels.Models;
using AWSLambdaDemoImageDetectLabels.Services;
using AWSLambdaDemoImageDetectLabels.Utilities;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace AWSLambdaDemoImageDetectLabels;

public class Function
{
    private readonly AppConfig _config;
    private readonly IImageProcessingService _processingService;

    public Function()
        : this(AppConfig.FromEnvironment(), new AmazonRekognitionClient(), new AmazonS3Client(), new AmazonDynamoDBClient())
    {
    }

    internal Function(AppConfig config, IAmazonRekognition rekognitionClient, IAmazonS3 s3Client, IAmazonDynamoDB dynamoDbClient)
    {
        _config = config;
        var analyzer = new ImageAnalyzer(rekognitionClient, _config);
        var taggingService = new S3TaggingService(s3Client);
        var repository = new ImageAnalysisRepository(dynamoDbClient, _config);
        var outputWriter = new S3AnalysisOutputWriter(s3Client, _config);
        _processingService = new ImageProcessingService(analyzer, taggingService, repository, outputWriter, message => Console.WriteLine(message));
    }

    public Function(AppConfig config, IImageProcessingService processingService)
    {
        _config = config;
        _processingService = processingService;
    }

    public async Task FunctionHandler(S3Event s3Event, ILambdaContext context)
    {
        if (s3Event?.Records is null || s3Event.Records.Count == 0)
        {
            context.Logger.LogInformation("No S3 records found.");
            return;
        }

        using var invocationCts = CreateInvocationCancellationTokenSource(context);

        context.Logger.LogInformation($"2026-12-03 live demo update Received {s3Event.Records.Count} S3 record(s).");

        foreach (var record in s3Event.Records)
        {
            var bucket = record.S3?.Bucket?.Name ?? string.Empty;
            var encodedKey = record.S3?.Object?.Key ?? string.Empty;
            var key = S3ObjectKeyHelper.DecodeKey(encodedKey);

            if (string.IsNullOrWhiteSpace(bucket) || string.IsNullOrWhiteSpace(key))
            {
                context.Logger.LogWarning("Skipping record with missing bucket or key.");
                continue;
            }

            context.Logger.LogInformation($"Processing S3 object bucket={bucket}, key={key}");

            if (!S3ObjectKeyHelper.IsInPrefix(key, _config.UploadPrefix))
            {
                context.Logger.LogInformation($"Skipping key outside upload prefix: {key}");
                continue;
            }

            if (!S3ObjectKeyHelper.IsSupportedImage(key))
            {
                context.Logger.LogInformation($"Skipping unsupported object extension: {key}");
                continue;
            }

            var request = new ImageProcessingRequest
            {
                Bucket = bucket,
                ObjectKey = key,
                ETag = record.S3?.Object?.ETag,
                ObjectSize = record.S3?.Object?.Size
            };

            context.Logger.LogInformation($"Starting processing pipeline for key={key}, eTag={request.ETag ?? "<null>"}, size={request.ObjectSize?.ToString() ?? "<null>"}");

            try
            {
                await _processingService.ProcessAsync(request, invocationCts.Token);
                context.Logger.LogInformation($"Completed processing pipeline for key={key}");
            }
            catch (OperationCanceledException ex) when (invocationCts.IsCancellationRequested)
            {
                context.Logger.LogError($"Processing pipeline canceled due to remaining-time budget for key={key}. RemainingTime={context.RemainingTime}. Exception={ex}");
                throw;
            }
            catch (Exception ex)
            {
                context.Logger.LogError($"Processing pipeline failed for key={key}. Exception={ex}");
                throw;
            }
        }
    }

    private static CancellationTokenSource CreateInvocationCancellationTokenSource(ILambdaContext context)
    {
        var safetyBuffer = TimeSpan.FromSeconds(2);
        var remaining = context.RemainingTime;

        if (remaining <= safetyBuffer)
        {
            return new CancellationTokenSource(TimeSpan.FromMilliseconds(1));
        }

        return new CancellationTokenSource(remaining - safetyBuffer);
    }
}
