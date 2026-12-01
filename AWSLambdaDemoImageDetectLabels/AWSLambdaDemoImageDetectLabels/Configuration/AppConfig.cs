namespace AWSLambdaDemoImageDetectLabels.Configuration;

public sealed class AppConfig
{
    public string DynamoDbTableName { get; init; } = "ImageAnalysis";
    public int RekognitionMaxLabels { get; init; } = 10;
    public float RekognitionMinConfidence { get; init; } = 80f;
    public string UploadPrefix { get; init; } = "uploads/";
    public string? AnalysisOutputPrefix { get; init; }

    public static AppConfig FromEnvironment()
    {
        var maxLabels = ParseInt(Environment.GetEnvironmentVariable("REKOGNITION_MAX_LABELS"), 10);
        var minConfidence = ParseFloat(Environment.GetEnvironmentVariable("REKOGNITION_MIN_CONFIDENCE"), 80f);
        var uploadPrefix = NormalizePrefix(Environment.GetEnvironmentVariable("S3_UPLOAD_PREFIX") ?? "uploads/");
        var analysisPrefix = Environment.GetEnvironmentVariable("S3_ANALYSIS_PREFIX");

        return new AppConfig
        {
            DynamoDbTableName = Environment.GetEnvironmentVariable("DYNAMODB_TABLE_NAME") ?? "ImageAnalysis",
            RekognitionMaxLabels = Math.Clamp(maxLabels, 1, 100),
            RekognitionMinConfidence = Math.Clamp(minConfidence, 0f, 100f),
            UploadPrefix = uploadPrefix,
            AnalysisOutputPrefix = string.IsNullOrWhiteSpace(analysisPrefix) ? null : NormalizePrefix(analysisPrefix)
        };
    }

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
