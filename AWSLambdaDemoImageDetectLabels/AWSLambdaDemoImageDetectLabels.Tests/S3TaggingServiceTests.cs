using Amazon.S3.Model;
using AWSLambdaDemoImageDetectLabels.Models;
using AWSLambdaDemoImageDetectLabels.Services;

namespace AWSLambdaDemoImageDetectLabels.Tests;

public class S3TaggingServiceTests
{
    [Fact]
    public void BuildAiTags_Generates_SummaryTags()
    {
        var result = new ImageAnalysisResult
        {
            Labels =
            [
                new() { Name = "Dog", Confidence = 99f },
                new() { Name = "Mammal", Confidence = 97f },
                new() { Name = "Pet", Confidence = 95f },
                new() { Name = "Animal", Confidence = 92f }
            ],
            Faces = [new(), new()]
        };

        var tags = S3TaggingService.BuildAiTags(result);

        Assert.Contains(tags, t => t.Key == "AI:Status" && t.Value == "Completed");
        Assert.Contains(tags, t => t.Key == "AI:FaceCount" && t.Value == "2");
        Assert.Contains(tags, t => t.Key == "AI:Label1" && t.Value == "Dog");
        Assert.DoesNotContain(tags, t => t.Key == "AI:Label4");
    }

    [Fact]
    public void BuildMergedTags_Preserves_NonAi_Removes_PreviousAi()
    {
        var existing = new List<Tag>
        {
            new() { Key = "Owner", Value = "TeamA" },
            new() { Key = "AI:Status", Value = "Old" }
        };

        var result = new ImageAnalysisResult
        {
            Labels = [new() { Name = "Cat", Confidence = 99f }],
            Faces = [new()]
        };

        var merged = S3TaggingService.BuildMergedTags(existing, result);

        Assert.Contains(merged, t => t.Key == "Owner" && t.Value == "TeamA");
        Assert.DoesNotContain(merged, t => t.Key == "AI:Status" && t.Value == "Old");
        Assert.Contains(merged, t => t.Key == "AI:Status" && t.Value == "Completed");
    }
}
