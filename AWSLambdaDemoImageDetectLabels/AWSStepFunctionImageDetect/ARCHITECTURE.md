# AWSStepFunctionImageDetect Architecture Design

## Purpose

`AWSStepFunctionImageDetect` implements an event-driven image analysis workflow on AWS using Step Functions and focused Lambda tasks. The design prioritizes:

- deterministic idempotency
- clear failure isolation
- simple operational visibility
- parity with the legacy single-Lambda behavior

## High-level architecture

```mermaid
flowchart LR
  S3[(S3 Input Bucket)] -->|ObjectCreated| SW[StartWorkflow Lambda]
  SW --> SFN[Step Functions State Machine]

  SFN --> V[ValidateImage]
  V --> C[ProcessImageClaim]
  C --> P{{Parallel}}
  P --> DL[DetectLabels]
  P --> DF[DetectFaces]
  DL --> M[MergeResults]
  DF --> M
  M --> T[UpdateS3Tags]
  T --> SC[SaveCompleted]

  SFN -->|on error| SF[SaveFailed]

  C --> DDB[(DynamoDB ImageAnalysis)]
  SC --> DDB
  SF --> DDB

  DL --> RK[Amazon Rekognition]
  DF --> RK
  T --> S3
```

## State machine flow

Start state is `ValidateImage`.

1. `ValidateImage`
   - validates bucket/key/prefix/extension
   - computes deterministic `ImageId`
   - can set `ShouldSkip=true`
2. `ProcessImageClaim`
   - checks and claims work item in DynamoDB
   - prevents duplicate processing
3. `AnalyzeInParallel`
   - branch A: `DetectLabels`
   - branch B: `DetectFaces`
4. `MergeResults`
   - consolidates branch results
5. `UpdateS3Tags`
   - refreshes `AI:*` tags while preserving non-AI tags
6. `SaveCompleted`
   - stores final analysis and status
7. `SaveFailed` (error path)
   - stores failure details and transitions to `Fail`

Skip paths route to `Succeed` without marking as failed.

## Input and data contracts

### Manual Step Functions execution input

```json
{
  "Bucket": "your-input-bucket-name",
  "ObjectKey": "uploads/your-image.jpg",
  "ETag": "optional-etag-value",
  "ObjectSize": 123456,
  "ExecutionId": "unique-id-per-run"
}
```

### Internal workflow state

The workflow progressively builds a `WorkflowState` object containing:

- object identity: `Bucket`, `ObjectKey`, `ETag`, `ObjectSize`
- orchestration identity: `ExecutionId`, `ProcessingOwner`
- idempotency identity: `ImageId`
- decision metadata: `ShouldSkip`, `SkipReason`, `ClaimDecision`
- analysis output: `Labels`, `Faces`, `FaceCount`
- failure metadata: `ErrorType`, `ErrorMessage`

## Idempotency and concurrency control

- `ImageId = sha256("{bucket}:{key}")` (lowercase hex)
- DynamoDB conditional writes enforce single active owner
- lease model (`LeaseExpiresAtUnix`) allows safe retry after stale owners
- statuses: `Processing`, `Completed`, `Failed`

This avoids duplicate writes and race conditions from repeated S3 events.

## Resilience strategy

- Transient Lambda/service faults use Step Functions retries with exponential backoff
- Unhandled errors are caught and sent to `SaveFailed`
- Failure persistence is best-effort but isolated from core execution path
- Skip conditions are treated as successful terminal outcomes

## Security model

Least-privilege IAM expected:

- S3: `GetObject`, `GetObjectTagging`, `PutObjectTagging`
- Rekognition: `DetectLabels`, `DetectFaces`
- DynamoDB: item-level read/write/conditional update operations
- Step Functions: `StartExecution` only from `StartWorkflow`
- CloudWatch Logs: write permissions for all Lambdas

## Observability

Operational visibility is split across:

- Step Functions execution history (state transitions + payload traces)
- CloudWatch Logs per Lambda task
- DynamoDB status records (`Processing`, `Completed`, `Failed`)

Recommended alarms:

- Step Functions `ExecutionsFailed`
- Lambda `Errors` and `Throttles`
- DynamoDB throttling metrics

## Deployment units

- `serverless.template` defines Lambdas, state machine, and S3 trigger wiring
- `image-processing.asl.json` defines workflow logic
- each task function is independently testable and deployable

## Trade-offs

### Benefits

- clearer orchestration than monolithic handler logic
- easier targeted retries and debugging
- modular function ownership

### Costs

- more resources and IAM policies to manage
- per-state-transition Step Functions pricing
- additional payload-shape governance across task boundaries
