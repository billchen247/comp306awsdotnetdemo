using Amazon.Lambda.Core;
using AWSStepFunctionImageDetect.Models;
using AWSStepFunctionImageDetect.Services;

namespace AWSStepFunctionImageDetect;

public class DetectFacesFunction
{
    private readonly RekognitionService _rekognition;

    public DetectFacesFunction()
    {
        var runtime = new RuntimeFactory();
        _rekognition = runtime.CreateRekognitionService();
    }

    internal DetectFacesFunction(RekognitionService rekognition)
    {
        _rekognition = rekognition;
    }

    public async Task<ParallelAnalysisEnvelope> FunctionHandler(WorkflowState state, ILambdaContext context)
    {
        if (state.ShouldSkip)
        {
            return new ParallelAnalysisEnvelope { Context = state };
        }

        var faces = await _rekognition.DetectFacesAsync(state.Bucket, state.ObjectKey, CancellationToken.None);
        context.Logger.LogInformation($"Detected {faces.Count} faces for imageId={state.ImageId}");

        return new ParallelAnalysisEnvelope
        {
            Context = state,
            Faces = faces
        };
    }
}
