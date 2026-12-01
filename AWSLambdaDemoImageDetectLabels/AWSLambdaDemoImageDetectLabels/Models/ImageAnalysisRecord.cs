namespace AWSLambdaDemoImageDetectLabels.Models;

public sealed class ImageAnalysisRecord
{
    public string ImageId { get; set; } = string.Empty;
    public string Bucket { get; set; } = string.Empty;
    public string ObjectKey { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string? ContentType { get; set; }
    public string Status { get; set; } = ProcessingStatuses.Processing;
    public List<DetectedLabelDto> Labels { get; set; } = [];
    public int FaceCount { get; set; }
    public List<DetectedFaceDto> Faces { get; set; } = [];
    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("O");
    public string? AnalyzedAt { get; set; }
    public string? ErrorMessage { get; set; }
    public string? ETag { get; set; }
    public long? ObjectSize { get; set; }
}

public static class ProcessingStatuses
{
    public const string Processing = "Processing";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
}

public sealed class ImageAnalysisResult
{
    public List<DetectedLabelDto> Labels { get; set; } = [];
    public List<DetectedFaceDto> Faces { get; set; } = [];
    public int FaceCount => Faces.Count;
}

public sealed class DetectedLabelDto
{
    public string Name { get; set; } = string.Empty;
    public float Confidence { get; set; }
}

public sealed class DetectedFaceDto
{
    public float Confidence { get; set; }
    public BoundingBoxDto BoundingBox { get; set; } = new();
    public PoseDto? Pose { get; set; }
    public QualityDto? Quality { get; set; }
}

public sealed class BoundingBoxDto
{
    public float Width { get; set; }
    public float Height { get; set; }
    public float Left { get; set; }
    public float Top { get; set; }
}

public sealed class PoseDto
{
    public float Roll { get; set; }
    public float Yaw { get; set; }
    public float Pitch { get; set; }
}

public sealed class QualityDto
{
    public float Brightness { get; set; }
    public float Sharpness { get; set; }
}

public sealed class ImageProcessingRequest
{
    public string Bucket { get; init; } = string.Empty;
    public string ObjectKey { get; init; } = string.Empty;
    public string? ETag { get; init; }
    public long? ObjectSize { get; init; }
}
