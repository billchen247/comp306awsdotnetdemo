using Amazon.Lambda.Core;
using AWSStepFunctionImageDetect.Models;
using AWSStepFunctionImageDetect.Services;

namespace AWSStepFunctionImageDetect;

public class SaveCompletedFunction
{
    private readonly ImageAnalysisRepository _repository;

    public SaveCompletedFunction()
    {
        var runtime = new RuntimeFactory();
        _repository = runtime.CreateRepository();
    }

    internal SaveCompletedFunction(ImageAnalysisRepository repository)
    {
        _repository = repository;
    }

    public async Task<WorkflowState> FunctionHandler(WorkflowState state, ILambdaContext context)
    {
        if (state.ShouldSkip)
        {
            return state;
        }

        await _repository.SaveCompletedAsync(state, CancellationToken.None);
        context.Logger.LogInformation($"Completed status saved for imageId={state.ImageId}");
        return state;
    }
}
