namespace AWSStepFunctionImageDetect.Configuration;

public sealed class AppConfig
{
    public string AwsRegion { get; init; } = Environment.GetEnvironmentVariable("AWS_REGION") ?? "us-east-1";
    public string InputBucketName { get; init; } = Environment.GetEnvironmentVariable("INPUT_BUCKET_NAME") ?? string.Empty;
    public string DynamoDbTableName { get; init; } = Environment.GetEnvironmentVariable("DYNAMODB_TABLE_NAME") ?? "ImageAnalysis";
    public string StateMachineArn { get; init; } = Environment.GetEnvironmentVariable("STATE_MACHINE_ARN") ?? string.Empty;
    public int MaxLabels { get; init; } = ParseInt(Environment.GetEnvironmentVariable("MAX_LABELS"), 10);
    public float LabelConfidenceThreshold { get; init; } = ParseFloat(Environment.GetEnvironmentVariable("LABEL_CONFIDENCE_THRESHOLD"), 80f);
    public float FaceConfidenceThreshold { get; init; } = ParseFloat(Environment.GetEnvironmentVariable("FACE_CONFIDENCE_THRESHOLD"), 0f);
    public string UploadPrefix { get; init; } = NormalizePrefix(Environment.GetEnvironmentVariable("S3_UPLOAD_PREFIX") ?? "uploads/");
    public int ProcessingLeaseSeconds { get; init; } = Math.Clamp(ParseInt(Environment.GetEnvironmentVariable("PROCESSING_LEASE_SECONDS"), 300), 30, 3600);

    public static AppConfig FromEnvironment() => new();

    private static int ParseInt(string? value, int fallback)
        => int.TryParse(value, out var parsed) ? parsed : fallback;

    private static float ParseFloat(string? value, float fallback)
        => float.TryParse(value, out var parsed) ? parsed : fallback;

    public static string NormalizePrefix(string prefix)
    {
        var normalized = prefix.Trim();
        if (normalized.Length == 0)
        {
            return string.Empty;
        }

        normalized = normalized.TrimStart('/');
        return normalized.EndsWith('/') ? normalized : $"{normalized}/";
    }
}
