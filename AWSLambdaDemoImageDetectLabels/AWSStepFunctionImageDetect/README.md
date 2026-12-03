# AWSStepFunctionImageDetect

`AWSStepFunctionImageDetect` demonstrates the same image-processing behavior as `AWSLambdaDemoImageDetectLabels`, but with AWS Step Functions orchestration and focused Lambda tasks.

## Objective

- Keep `AWSLambdaDemoImageDetectLabels` unchanged.
- Recreate equivalent behavior in a new independent project.
- Show a classroom-friendly side-by-side architecture comparison.

## Traditional vs Step Functions

| Feature | Traditional Lambda | Step Functions |
|---|---|---|
| Architecture | Single Lambda | Multiple Lambdas |
| Orchestration | C# code | State machine |
| Rekognition | Existing implementation | Parallel state |
| Retry | Application code | Retry configuration |
| Error handling | try/catch | Catch states |
| Monitoring | CloudWatch | Execution history + CloudWatch |
| Idempotency | DynamoDB | DynamoDB |
| Complexity | Lower | Higher |

## Architecture

```mermaid
flowchart TD
  A[S3 ObjectCreated uploads/] --> B[StartWorkflow Lambda]
  B --> C[Step Functions Standard Workflow]
  C --> D[ValidateImage]
  D -->|skip| SKIP[Succeed]
  D -->|eligible| E[ProcessImageClaim]
  E -->|already completed or processing| SKIP
  E -->|claimed| P[Parallel]
  P --> L[DetectLabels]
  P --> F[DetectFaces]
  L --> M[MergeResults]
  F --> M
  M --> T[UpdateS3Tags]
  T --> S[SaveCompleted]
  S --> DONE[Succeed]
  C -. on error .-> FAIL[SaveFailed]
  FAIL --> ENDFAIL[Fail]
```

## Manual Step Functions execution input

To manually start `ImageProcessingStateMachine-x4l4cKEwvLYE`, use this JSON shape:

```json
{
  "Bucket": "your-input-bucket-name",
  "ObjectKey": "uploads/your-image.jpg",
  "ETag": "optional-etag-value",
  "ObjectSize": 123456,
  "ExecutionId": "unique-id-per-run"
}
```

Minimum required in practice:

- `Bucket`
- `ObjectKey` (must match `S3_UPLOAD_PREFIX`, typically `uploads/`, and be `.jpg`, `.jpeg`, or `.png`)
- `ExecutionId` (use a unique value, e.g., UUID without dashes)

Example input (minimum):

```json
{
  "Bucket": "comp306-image-input",
  "ObjectKey": "uploads/cat1.jpg",
  "ExecutionId": "9f1d4f4a8f8045a1b8c2d0b72c7d9e11"
}
```

Example input (full payload):

```json
{
  "Bucket": "comp306-image-input",
  "ObjectKey": "uploads/cat1.jpg",
  "ETag": "9b2cf535f27731c974343645a3985328",
  "ObjectSize": 245761,
  "ExecutionId": "9f1d4f4a8f8045a1b8c2d0b72c7d9e11"
}
```

## Lambda responsibilities

1. `StartWorkflowFunction`: receives S3 event, decodes key once, starts state-machine execution.
2. `ValidateImageFunction`: validates prefix/extension and computes deterministic `imageId`.
3. `ProcessImageClaimFunction`: claims processing in DynamoDB with conditional writes and lease logic.
4. `DetectLabelsFunction`: Rekognition `DetectLabels`.
5. `DetectFacesFunction`: Rekognition `DetectFaces`.
6. `MergeResultsFunction`: merges Parallel branch output.
7. `UpdateS3TagsFunction`: preserves non-AI tags and replaces AI tags.
8. `SaveCompletedFunction`: writes final status/analysis to DynamoDB.
9. `SaveFailedFunction`: writes `Failed` safely with owner protection.

## Idempotency and DynamoDB

- `imageId` uses the same deterministic algorithm as the legacy project: `sha256("{bucket}:{key}")` as lowercase hex.
- Status values remain exact: `Processing`, `Completed`, `Failed`.
- Conditional writes prevent duplicate concurrent processing.
- `processingOwner` and `leaseExpiresAtUnix` support stale execution protection.

## S3 key validation behavior

- Decode key with URL decode and `+` -> space replacement.
- Process only `uploads/` prefix.
- Extensions: `.jpg`, `.jpeg`, `.png` (case-insensitive).
- Skip unsupported files or malformed records without marking failures.

## S3 tagging behavior

- Read existing tags.
- Preserve tags not starting with `AI:`.
- Replace old `AI:` tags with new analysis tags.
- Enforce max 10 total tags.

## Environment variables

- `INPUT_BUCKET_NAME`
- `DYNAMODB_TABLE_NAME`
- `STATE_MACHINE_ARN`
- `MAX_LABELS`
- `LABEL_CONFIDENCE_THRESHOLD`
- `FACE_CONFIDENCE_THRESHOLD`
- `S3_UPLOAD_PREFIX`
- `PROCESSING_LEASE_SECONDS`

## Deployment

### Option A: SAM template deployment

Template: `AWSStepFunctionImageDetect/serverless.template`

The template creates all workflow Lambdas and the Standard Step Functions state machine, and wires S3 -> `StartWorkflow` trigger.

### Option B: Individual Lambda deployment

Every function handler is independently deployable with these handler names:

- `AWSStepFunctionImageDetect::AWSStepFunctionImageDetect.StartWorkflowFunction::FunctionHandler`
- `AWSStepFunctionImageDetect::AWSStepFunctionImageDetect.ValidateImageFunction::FunctionHandler`
- `AWSStepFunctionImageDetect::AWSStepFunctionImageDetect.ProcessImageClaimFunction::FunctionHandler`
- `AWSStepFunctionImageDetect::AWSStepFunctionImageDetect.DetectLabelsFunction::FunctionHandler`
- `AWSStepFunctionImageDetect::AWSStepFunctionImageDetect.DetectFacesFunction::FunctionHandler`
- `AWSStepFunctionImageDetect::AWSStepFunctionImageDetect.MergeResultsFunction::FunctionHandler`
- `AWSStepFunctionImageDetect::AWSStepFunctionImageDetect.UpdateS3TagsFunction::FunctionHandler`
- `AWSStepFunctionImageDetect::AWSStepFunctionImageDetect.SaveCompletedFunction::FunctionHandler`
- `AWSStepFunctionImageDetect::AWSStepFunctionImageDetect.SaveFailedFunction::FunctionHandler`

IAM scope guidance is documented in `infrastructure/iam-permissions.md`.

## State machine definition

- File: `infrastructure/image-processing.asl.json`
- Includes `Parallel` for labels/faces.
- Includes retry with exponential backoff for transient Lambda/service failures.
- Routes genuine processing failures to `SaveFailed`.

## Tests

Unit tests are in `tests/AWSStepFunctionImageDetect.Tests` and cover:

- Key decoding
- Prefix and extension checks
- Deterministic imageId
- AI tag replacement
- Non-AI tag preservation
- Tag-count limit
- Parallel result merge
- Skip behavior for invalid prefix/unsupported extensions

Run tests from solution root:

- `dotnet test tests/AWSStepFunctionImageDetect.Tests/AWSStepFunctionImageDetect.Tests.csproj`

## Manual end-to-end testing checklist

1. Deploy Step Functions stack and Lambdas.
2. Configure `INPUT_BUCKET_NAME` and `DYNAMODB_TABLE_NAME`.
3. Upload supported file to `uploads/`.
4. Confirm Step Functions execution success.
5. Confirm DynamoDB row status `Completed`.
6. Confirm object tags include refreshed `AI:*` tags and preserved non-AI tags.
7. Upload unsupported extension and confirm skip path.
8. Force failure (for example, revoke Rekognition permission) and confirm `Failed` status.

## Troubleshooting

- If execution starts but quickly fails, inspect state machine execution history and CloudWatch logs per task Lambda.
- If duplicate events appear, verify `ProcessImageClaim` decision and DynamoDB conditional-check behavior.
- If tags are missing, verify `s3:GetObjectTagging` and `s3:PutObjectTagging` permissions.

## Cleanup

- Delete the deployed CloudFormation stack.
- Remove test objects from S3.
- Delete temporary DynamoDB records if needed.

## Cost note

Step Functions adds per-state-transition cost and increases operational surface area compared with the single-Lambda design.
