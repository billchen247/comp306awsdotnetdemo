using Amazon.Lambda.Core;
using AWSStepFunctionImageDetect.Configuration;
using AWSStepFunctionImageDetect.Helpers;
using AWSStepFunctionImageDetect.Models;
using AWSStepFunctionImageDetect.Services;

namespace AWSStepFunctionImageDetect;

public class ValidateImageFunction
{
    private readonly AppConfig _config;

    public ValidateImageFunction()
        : this(new RuntimeFactory().Config)
    {
    }

    internal ValidateImageFunction(AppConfig config)
    {
        _config = config;
    }

    public WorkflowState FunctionHandler(StartWorkflowRequest request, ILambdaContext context)
    {
        var state = new WorkflowState
        {
            Bucket = request.Bucket,
            ObjectKey = request.ObjectKey,
            ETag = request.ETag,
            ObjectSize = request.ObjectSize,
            ExecutionId = request.ExecutionId,
            ProcessingOwner = request.ExecutionId
        };

        if (string.IsNullOrWhiteSpace(state.Bucket) || string.IsNullOrWhiteSpace(state.ObjectKey))
        {
            state.ShouldSkip = true;
            state.SkipReason = "Missing bucket or object key.";
            return state;
        }

        if (!S3ObjectKeyHelper.IsInPrefix(state.ObjectKey, _config.UploadPrefix))
        {
            state.ShouldSkip = true;
            state.SkipReason = "Object outside upload prefix.";
            return state;
        }

        if (!S3ObjectKeyHelper.IsSupportedImage(state.ObjectKey))
        {
            state.ShouldSkip = true;
            state.SkipReason = "Unsupported file extension.";
            return state;
        }

        state.ImageId = S3ObjectKeyHelper.GenerateImageId(state.Bucket, state.ObjectKey);
        context.Logger.LogInformation($"Validated image {state.ObjectKey} with imageId={state.ImageId}");
        return state;
    }
}
