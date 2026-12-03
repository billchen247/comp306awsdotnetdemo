using Amazon.Lambda.Core;
using AWSStepFunctionImageDetect.Models;
using AWSStepFunctionImageDetect.Services;

namespace AWSStepFunctionImageDetect;

public class DetectLabelsFunction
{
    private readonly RekognitionService _rekognition;

    public DetectLabelsFunction()
    {
        var runtime = new RuntimeFactory();
        _rekognition = runtime.CreateRekognitionService();
    }

    internal DetectLabelsFunction(RekognitionService rekognition)
    {
        _rekognition = rekognition;
    }

    public async Task<ParallelAnalysisEnvelope> FunctionHandler(WorkflowState state, ILambdaContext context)
    {
        if (state.ShouldSkip)
        {
            return new ParallelAnalysisEnvelope { Context = state };
        }

        var labels = await _rekognition.DetectLabelsAsync(state.Bucket, state.ObjectKey, CancellationToken.None);
        context.Logger.LogInformation($"Detected {labels.Count} labels for imageId={state.ImageId}");

        return new ParallelAnalysisEnvelope
        {
            Context = state,
            Labels = labels
        };
    }
}
