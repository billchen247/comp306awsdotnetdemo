using Amazon.Rekognition.Model;
using AWSLambdaDemoImageDetectLabels.Services;

namespace AWSLambdaDemoImageDetectLabels.Tests;

public class ImageAnalyzerMappingTests
{
    [Fact]
    public void MapLabels_Maps_Name_And_Confidence()
    {
        var mapped = ImageAnalyzer.MapLabels([
            new Label { Name = "Dog", Confidence = 99.1f },
            new Label { Name = "Pet", Confidence = 95.0f }
        ]);

        Assert.Equal(2, mapped.Count);
        Assert.Equal("Dog", mapped[0].Name);
        Assert.Equal(99.1f, mapped[0].Confidence);
    }

    [Fact]
    public void MapFaces_Maps_BoundingBox_And_Attributes()
    {
        var mapped = ImageAnalyzer.MapFaces([
            new FaceDetail
            {
                Confidence = 98.5f,
                BoundingBox = new BoundingBox { Width = 0.3f, Height = 0.4f, Left = 0.1f, Top = 0.2f },
                Pose = new Pose { Pitch = 1.2f, Roll = 0.2f, Yaw = -0.1f },
                Quality = new ImageQuality { Brightness = 80f, Sharpness = 70f }
            }
        ]);

        Assert.Single(mapped);
        Assert.Equal(98.5f, mapped[0].Confidence);
        Assert.Equal(0.3f, mapped[0].BoundingBox.Width);
        Assert.NotNull(mapped[0].Pose);
        Assert.NotNull(mapped[0].Quality);
    }
}
