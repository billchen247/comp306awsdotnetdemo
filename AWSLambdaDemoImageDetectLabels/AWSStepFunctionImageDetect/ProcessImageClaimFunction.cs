using Amazon.Lambda.Core;
using AWSStepFunctionImageDetect.Models;
using AWSStepFunctionImageDetect.Services;

namespace AWSStepFunctionImageDetect;

public class ProcessImageClaimFunction
{
    private readonly ImageAnalysisRepository _repository;
    private readonly S3TaggingService _taggingService;

    public ProcessImageClaimFunction()
    {
        var runtime = new RuntimeFactory();
        _repository = runtime.CreateRepository();
        _taggingService = runtime.CreateS3TaggingService();
    }

    internal ProcessImageClaimFunction(ImageAnalysisRepository repository, S3TaggingService taggingService)
    {
        _repository = repository;
        _taggingService = taggingService;
    }

    public async Task<WorkflowState> FunctionHandler(WorkflowState state, ILambdaContext context)
    {
        if (state.ShouldSkip)
        {
            return state;
        }

        state.ContentType = await _taggingService.GetContentTypeAsync(state.Bucket, state.ObjectKey, CancellationToken.None);

        var claim = await _repository.ClaimForProcessingAsync(state, CancellationToken.None);
        state.ClaimDecision = claim.Decision.ToString();

        switch (claim.Decision)
        {
            case ClaimDecision.Eligible:
                state.ShouldSkip = false;
                break;
            case ClaimDecision.AlreadyCompleted:
            case ClaimDecision.AlreadyProcessing:
                state.ShouldSkip = true;
                state.SkipReason = claim.Reason;
                break;
            default:
                throw new InvalidOperationException(claim.Reason ?? "Image claim failed");
        }

        context.Logger.LogInformation($"Claim decision for imageId={state.ImageId}: {state.ClaimDecision}");
        return state;
    }
}
