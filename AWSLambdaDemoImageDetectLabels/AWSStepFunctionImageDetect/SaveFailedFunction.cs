using Amazon.DynamoDBv2.Model;
using Amazon.Lambda.Core;
using AWSStepFunctionImageDetect.Models;
using AWSStepFunctionImageDetect.Services;

namespace AWSStepFunctionImageDetect;

public class SaveFailedFunction
{
    private readonly ImageAnalysisRepository _repository;

    public SaveFailedFunction()
    {
        var runtime = new RuntimeFactory();
        _repository = runtime.CreateRepository();
    }

    internal SaveFailedFunction(ImageAnalysisRepository repository)
    {
        _repository = repository;
    }

    public async Task<WorkflowState> FunctionHandler(FailedWorkflowInput input, ILambdaContext context)
    {
        var state = input.Workflow;

        if (state.ShouldSkip || string.IsNullOrWhiteSpace(state.ImageId))
        {
            context.Logger.LogInformation("Skipping SaveFailed because workflow is skip-path or missing imageId.");
            return state;
        }

        var message = BuildErrorMessage(input);

        try
        {
            await _repository.SaveFailedAsync(state, message, CancellationToken.None);
            context.Logger.LogInformation($"Failed status saved for imageId={state.ImageId}");
        }
        catch (ConditionalCheckFailedException)
        {
            context.Logger.LogWarning($"SaveFailed condition did not match for imageId={state.ImageId}. Likely stale execution owner.");
        }

        state.ErrorType = input.Error;
        state.ErrorMessage = message;
        return state;
    }

    private static string BuildErrorMessage(FailedWorkflowInput input)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(input.Error))
        {
            parts.Add(input.Error);
        }

        if (!string.IsNullOrWhiteSpace(input.Cause))
        {
            parts.Add(input.Cause);
        }

        var message = parts.Count == 0 ? "Workflow failed with unknown error." : string.Join(" | ", parts);
        return message.Length <= 500 ? message : message[..500];
    }
}
