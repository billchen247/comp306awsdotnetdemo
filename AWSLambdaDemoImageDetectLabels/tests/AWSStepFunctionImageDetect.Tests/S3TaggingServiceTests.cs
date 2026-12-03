using Amazon.S3.Model;
using AWSStepFunctionImageDetect.Models;
using AWSStepFunctionImageDetect.Services;
using Xunit;

namespace AWSStepFunctionImageDetect.Tests;

public class S3TaggingServiceTests
{
    [Fact]
    public void BuildMergedTags_PreservesNonAiAndReplacesAi()
    {
        var existing = new List<Tag>
        {
            new() { Key = "Owner", Value = "TeamA" },
            new() { Key = "AI:Label1", Value = "Old" }
        };

        var result = new ImageAnalysisResult
        {
            Labels = [new() { Name = "Dog", Confidence = 99 }],
            Faces = [new() { Confidence = 98, BoundingBox = new BoundingBoxDto() }]
        };

        var merged = S3TaggingService.BuildMergedTags(existing, result);

        Assert.Contains(merged, t => t.Key == "Owner" && t.Value == "TeamA");
        Assert.DoesNotContain(merged, t => t.Key == "AI:Label1" && t.Value == "Old");
        Assert.Contains(merged, t => t.Key == "AI:Status" && t.Value == "Completed");
    }

    [Fact]
    public void BuildMergedTags_RespectsMaxTenTags()
    {
        var existing = Enumerable.Range(1, 10)
            .Select(i => new Tag { Key = $"k{i}", Value = "v" })
            .ToList();

        var result = new ImageAnalysisResult
        {
            Labels = [new() { Name = "Dog", Confidence = 99 }],
            Faces = []
        };

        var merged = S3TaggingService.BuildMergedTags(existing, result);

        Assert.Equal(10, merged.Count);
        Assert.DoesNotContain(merged, t => t.Key.StartsWith("AI:"));
    }
}
