using Amazon.Lambda.Core;
using AWSStepFunctionImageDetect.Models;
using AWSStepFunctionImageDetect.Services;

namespace AWSStepFunctionImageDetect;

public class UpdateS3TagsFunction
{
    private readonly S3TaggingService _taggingService;

    public UpdateS3TagsFunction()
    {
        var runtime = new RuntimeFactory();
        _taggingService = runtime.CreateS3TaggingService();
    }

    internal UpdateS3TagsFunction(S3TaggingService taggingService)
    {
        _taggingService = taggingService;
    }

    public async Task<WorkflowState> FunctionHandler(WorkflowState state, ILambdaContext context)
    {
        if (state.ShouldSkip)
        {
            return state;
        }

        var result = new ImageAnalysisResult
        {
            Labels = state.Labels,
            Faces = state.Faces
        };

        await _taggingService.UpdateAnalysisTagsAsync(state.Bucket, state.ObjectKey, result, CancellationToken.None);
        context.Logger.LogInformation($"S3 tags updated for imageId={state.ImageId}");
        return state;
    }
}
