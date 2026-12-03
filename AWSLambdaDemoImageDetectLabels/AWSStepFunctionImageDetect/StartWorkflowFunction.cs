using System.Text.Json;
using Amazon.Lambda.Core;
using Amazon.Lambda.S3Events;
using Amazon.StepFunctions;
using Amazon.StepFunctions.Model;
using AWSStepFunctionImageDetect.Configuration;
using AWSStepFunctionImageDetect.Helpers;
using AWSStepFunctionImageDetect.Models;
using AWSStepFunctionImageDetect.Services;

[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace AWSStepFunctionImageDetect;

public class StartWorkflowFunction
{
    private readonly AppConfig _config;
    private readonly IAmazonStepFunctions _stepFunctionsClient;

    public StartWorkflowFunction()
        : this(new RuntimeFactory().Config, new RuntimeFactory().StepFunctions)
    {
    }

    internal StartWorkflowFunction(AppConfig config, IAmazonStepFunctions stepFunctionsClient)
    {
        _config = config;
        _stepFunctionsClient = stepFunctionsClient;
    }

    public async Task<StartWorkflowResponse> FunctionHandler(S3Event s3Event, ILambdaContext context)
    {
        var response = new StartWorkflowResponse();

        if (s3Event?.Records is null || s3Event.Records.Count == 0)
        {
            context.Logger.LogInformation("No S3 records received by StartWorkflow.");
            return response;
        }

        foreach (var record in s3Event.Records)
        {
            var bucket = record.S3?.Bucket?.Name ?? string.Empty;
            var encodedKey = record.S3?.Object?.Key ?? string.Empty;
            var decodedKey = S3ObjectKeyHelper.DecodeKey(encodedKey);

            if (string.IsNullOrWhiteSpace(bucket) || string.IsNullOrWhiteSpace(decodedKey))
            {
                context.Logger.LogWarning("Skipping malformed record with missing bucket/key.");
                response.SkippedRecords++;
                continue;
            }

            if (!string.IsNullOrWhiteSpace(_config.InputBucketName) && !string.Equals(bucket, _config.InputBucketName, StringComparison.Ordinal))
            {
                context.Logger.LogInformation($"Skipping record for unconfigured bucket: {bucket}");
                response.SkippedRecords++;
                continue;
            }

            var startRequest = new StartWorkflowRequest
            {
                Bucket = bucket,
                ObjectKey = decodedKey,
                ETag = record.S3?.Object?.ETag,
                ObjectSize = record.S3?.Object?.Size,
                ExecutionId = Guid.NewGuid().ToString("N")
            };

            var sequencer = record.S3?.Object?.Sequencer;
            var executionName = S3ObjectKeyHelper.BuildExecutionName(bucket, decodedKey, $"{startRequest.ETag}:{sequencer}");
            var input = JsonSerializer.Serialize(startRequest);

            try
            {
                await _stepFunctionsClient.StartExecutionAsync(new StartExecutionRequest
                {
                    StateMachineArn = _config.StateMachineArn,
                    Name = executionName,
                    Input = input
                });

                response.StartedExecutions++;
            }
            catch (ExecutionAlreadyExistsException)
            {
                context.Logger.LogInformation($"Execution already exists for {bucket}/{decodedKey}. Treated as duplicate notification.");
                response.SkippedRecords++;
            }
        }

        return response;
    }
}
