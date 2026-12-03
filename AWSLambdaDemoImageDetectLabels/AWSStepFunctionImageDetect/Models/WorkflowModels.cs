namespace AWSStepFunctionImageDetect.Models;

public sealed class WorkflowState
{
    public string Bucket { get; set; } = string.Empty;
    public string ObjectKey { get; set; } = string.Empty;
    public string? EncodedObjectKey { get; set; }
    public string? ETag { get; set; }
    public long? ObjectSize { get; set; }
    public string ImageId { get; set; } = string.Empty;
    public string ExecutionId { get; set; } = string.Empty;
    public string? ProcessingOwner { get; set; }
    public long? LeaseExpiresAtUnix { get; set; }
    public string? ClaimDecision { get; set; }
    public bool ShouldSkip { get; set; }
    public string? SkipReason { get; set; }
    public string? ContentType { get; set; }
    public List<DetectedLabelDto> Labels { get; set; } = [];
    public List<DetectedFaceDto> Faces { get; set; } = [];
    public int FaceCount { get; set; }
    public string? ErrorType { get; set; }
    public string? ErrorMessage { get; set; }
}

public sealed class ParallelAnalysisEnvelope
{
    public WorkflowState Context { get; set; } = new();
    public List<DetectedLabelDto> Labels { get; set; } = [];
    public List<DetectedFaceDto> Faces { get; set; } = [];
}

public sealed class StartWorkflowRequest
{
    public string Bucket { get; set; } = string.Empty;
    public string ObjectKey { get; set; } = string.Empty;
    public string? ETag { get; set; }
    public long? ObjectSize { get; set; }
    public string ExecutionId { get; set; } = string.Empty;
}

public sealed class StartWorkflowResponse
{
    public int StartedExecutions { get; set; }
    public int SkippedRecords { get; set; }
}

public sealed class FailedWorkflowInput
{
    public WorkflowState Workflow { get; set; } = new();
    public string? Error { get; set; }
    public string? Cause { get; set; }
}
