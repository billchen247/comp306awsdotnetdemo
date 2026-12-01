using Amazon.Rekognition;
using Amazon.Rekognition.Model;
using AWSLambdaDemoImageDetectLabels.Configuration;
using AWSLambdaDemoImageDetectLabels.Models;

namespace AWSLambdaDemoImageDetectLabels.Services;

public sealed class ImageAnalyzer(IAmazonRekognition rekognitionClient, AppConfig config) : IImageAnalyzer
{
    public async Task<ImageAnalysisResult> AnalyzeAsync(string bucket, string objectKey, CancellationToken cancellationToken)
    {
        var labelsTask = rekognitionClient.DetectLabelsAsync(new DetectLabelsRequest
        {
            Image = new Image
            {
                S3Object = new Amazon.Rekognition.Model.S3Object
                {
                    Bucket = bucket,
                    Name = objectKey
                }
            },
            MaxLabels = config.RekognitionMaxLabels,
            MinConfidence = config.RekognitionMinConfidence
        }, cancellationToken);

        var facesTask = rekognitionClient.DetectFacesAsync(new DetectFacesRequest
        {
            Image = new Image
            {
                S3Object = new Amazon.Rekognition.Model.S3Object
                {
                    Bucket = bucket,
                    Name = objectKey
                }
            },
            Attributes = ["DEFAULT"]
        }, cancellationToken);

        await Task.WhenAll(labelsTask, facesTask);

        return new ImageAnalysisResult
        {
            Labels = MapLabels(labelsTask.Result.Labels),
            Faces = MapFaces(facesTask.Result.FaceDetails)
        };
    }

    public static List<DetectedLabelDto> MapLabels(List<Label> labels)
        => labels
            .Select(label => new DetectedLabelDto
            {
                Name = label.Name,
                Confidence = label.Confidence
            })
            .ToList();

    public static List<DetectedFaceDto> MapFaces(List<FaceDetail> faceDetails)
        => faceDetails
            .Select(face => new DetectedFaceDto
            {
                Confidence = face.Confidence,
                BoundingBox = new BoundingBoxDto
                {
                    Width = face.BoundingBox?.Width ?? 0f,
                    Height = face.BoundingBox?.Height ?? 0f,
                    Left = face.BoundingBox?.Left ?? 0f,
                    Top = face.BoundingBox?.Top ?? 0f
                },
                Pose = face.Pose is null
                    ? null
                    : new PoseDto
                    {
                        Roll = face.Pose.Roll,
                        Yaw = face.Pose.Yaw,
                        Pitch = face.Pose.Pitch
                    },
                Quality = face.Quality is null
                    ? null
                    : new QualityDto
                    {
                        Brightness = face.Quality.Brightness,
                        Sharpness = face.Quality.Sharpness
                    }
            })
            .ToList();
}
