using AWSStepFunctionImageDetect;
using AWSStepFunctionImageDetect.Configuration;
using AWSStepFunctionImageDetect.Models;
using Xunit;

namespace AWSStepFunctionImageDetect.Tests;

public class ValidateAndMergeTests
{
    [Fact]
    public void ValidateImage_UnsupportedExtension_Skips()
    {
        var function = new ValidateImageFunction(new AppConfig { UploadPrefix = "uploads/" });

        var result = function.FunctionHandler(new StartWorkflowRequest
        {
            Bucket = "b",
            ObjectKey = "uploads/a.gif",
            ExecutionId = "e1"
        }, new TestLambdaContext());

        Assert.True(result.ShouldSkip);
    }

    [Fact]
    public void ValidateImage_InvalidPrefix_Skips()
    {
        var function = new ValidateImageFunction(new AppConfig { UploadPrefix = "uploads/" });

        var result = function.FunctionHandler(new StartWorkflowRequest
        {
            Bucket = "b",
            ObjectKey = "archive/a.jpg",
            ExecutionId = "e1"
        }, new TestLambdaContext());

        Assert.True(result.ShouldSkip);
    }

    [Fact]
    public void MergeResults_AggregatesParallelOutputs()
    {
        var merge = new MergeResultsFunction();
        var state = new WorkflowState { ImageId = "id1", Bucket = "b", ObjectKey = "uploads/a.jpg" };

        var merged = merge.FunctionHandler([
            new ParallelAnalysisEnvelope
            {
                Context = state,
                Labels = [new DetectedLabelDto { Name = "Dog", Confidence = 99 }]
            },
            new ParallelAnalysisEnvelope
            {
                Context = state,
                Faces = [new DetectedFaceDto { Confidence = 98, BoundingBox = new BoundingBoxDto() }]
            }
        ], new TestLambdaContext());

        Assert.Single(merged.Labels);
        Assert.Single(merged.Faces);
        Assert.Equal(1, merged.FaceCount);
    }
}
