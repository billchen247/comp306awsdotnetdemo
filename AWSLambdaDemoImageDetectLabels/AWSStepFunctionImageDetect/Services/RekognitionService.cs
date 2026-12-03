using Amazon.Rekognition;
using Amazon.Rekognition.Model;
using AWSStepFunctionImageDetect.Configuration;
using AWSStepFunctionImageDetect.Models;

namespace AWSStepFunctionImageDetect.Services;

public sealed class RekognitionService(IAmazonRekognition rekognitionClient, AppConfig config)
{
    public async Task<List<DetectedLabelDto>> DetectLabelsAsync(string bucket, string objectKey, CancellationToken cancellationToken)
    {
        var response = await rekognitionClient.DetectLabelsAsync(new DetectLabelsRequest
        {
            Image = new Image
            {
                S3Object = new Amazon.Rekognition.Model.S3Object
                {
                    Bucket = bucket,
                    Name = objectKey
                }
            },
            MaxLabels = config.MaxLabels,
            MinConfidence = config.LabelConfidenceThreshold
        }, cancellationToken);

        return response.Labels
            .Select(label => new DetectedLabelDto
            {
                Name = label.Name,
                Confidence = label.Confidence
            })
            .ToList();
    }

    public async Task<List<DetectedFaceDto>> DetectFacesAsync(string bucket, string objectKey, CancellationToken cancellationToken)
    {
        var response = await rekognitionClient.DetectFacesAsync(new DetectFacesRequest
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

        return response.FaceDetails
            .Where(face => face.Confidence >= config.FaceConfidenceThreshold)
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
}
