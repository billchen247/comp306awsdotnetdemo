using AWSLambdaDemoImageDetectLabels.Models;
using AWSLambdaDemoImageDetectLabels.Services;

namespace AWSLambdaDemoImageDetectLabels.Tests;

public class ImageAnalysisRepositoryMappingTests
{
    [Fact]
    public void ToItem_And_FromItem_RoundTrip()
    {
        var record = new ImageAnalysisRecord
        {
            ImageId = "id-1",
            Bucket = "bucket",
            ObjectKey = "uploads/cat.jpg",
            FileName = "cat.jpg",
            ContentType = "image/jpeg",
            Status = ProcessingStatuses.Completed,
            Labels = [new() { Name = "Cat", Confidence = 98.2f }],
            Faces = [new()
            {
                Confidence = 97f,
                BoundingBox = new() { Width = 0.1f, Height = 0.2f, Left = 0.3f, Top = 0.4f }
            }],
            FaceCount = 1,
            CreatedAt = DateTime.UtcNow.ToString("O"),
            AnalyzedAt = DateTime.UtcNow.ToString("O")
        };

        var item = ImageAnalysisRepository.ToItem(record);
        var restored = ImageAnalysisRepository.FromItem(item);

        Assert.Equal(record.ImageId, restored.ImageId);
        Assert.Equal(record.Bucket, restored.Bucket);
        Assert.Equal(record.Labels[0].Name, restored.Labels[0].Name);
        Assert.Equal(1, restored.Faces.Count);
    }
}
