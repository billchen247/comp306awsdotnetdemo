using Amazon.Lambda.Core;
using AWSStepFunctionImageDetect.Models;

namespace AWSStepFunctionImageDetect;

public class MergeResultsFunction
{
    public WorkflowState FunctionHandler(List<ParallelAnalysisEnvelope> branches, ILambdaContext context)
    {
        if (branches is null || branches.Count == 0)
        {
            throw new InvalidOperationException("Parallel branch output was empty.");
        }

        var contextState = branches
            .Select(b => b.Context)
            .FirstOrDefault(c => c is not null)
            ?? throw new InvalidOperationException("Missing workflow context from parallel branches.");

        contextState.Labels = branches.SelectMany(b => b.Labels).ToList();
        contextState.Faces = branches.SelectMany(b => b.Faces).ToList();
        contextState.FaceCount = contextState.Faces.Count;

        context.Logger.LogInformation($"Merged parallel results for imageId={contextState.ImageId}. labels={contextState.Labels.Count}, faces={contextState.Faces.Count}");
        return contextState;
    }
}
