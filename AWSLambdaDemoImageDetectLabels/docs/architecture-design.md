# AWS Lambda Image Label Detection - High-Level Design

## High-Level Summary

This application implements an event-driven image analysis workflow on AWS.

When a file is uploaded to an S3 bucket, S3 triggers a Lambda function. The Lambda function validates each incoming S3 record, filters unsupported or out-of-scope objects, then executes a processing pipeline to:

1. Detect image labels with Amazon Rekognition.
2. Apply tags to the source S3 object.
3. Persist analysis metadata/results in DynamoDB.
4. Optionally write analysis output artifacts to S3.

The function is timeout-aware and uses cancellation based on Lambda remaining time with a safety buffer.

---

## High-Level Process Flow

1. **Image upload to S3**
   - A new object is uploaded into the configured bucket/prefix.
   - S3 emits an event notification to Lambda.

2. **Lambda invocation and input validation**
   - `FunctionHandler(S3Event, ILambdaContext)` receives the event.
   - If no records are present, Lambda logs and exits.

3. **Remaining-time control setup**
   - A cancellation token source is created using `context.RemainingTime - 2 seconds`.
   - If remaining time is too low, cancellation is triggered immediately.

4. **Per-record preprocessing and filtering**
   - For each S3 record:
     - Read bucket and object key.
     - Decode URL-encoded key.
     - Skip records with missing bucket/key.
     - Skip keys outside configured upload prefix (`AppConfig.UploadPrefix`).
     - Skip unsupported file extensions.

5. **Build processing request**
   - Construct `ImageProcessingRequest` with:
     - `Bucket`
     - `ObjectKey`
     - `ETag`
     - `ObjectSize`

6. **Execute processing pipeline**
   - Invoke `IImageProcessingService.ProcessAsync(request, cancellationToken)`.
   - Processing service orchestrates analysis, tagging, persistence, and output writing.

7. **Error/cancellation handling**
   - If canceled due to remaining-time budget, log and rethrow.
   - On general exceptions, log and rethrow.

8. **Completion**
   - Successful record processing is logged.
   - Invocation ends when all records are processed or an exception terminates execution.

---

## High-Level Architecture Design

### Components

- **Amazon S3**
  - Stores input images.
  - Publishes object-created events to Lambda.

- **AWS Lambda (`Function`)**
  - Entry point and orchestration layer.
  - Applies filtering rules and timeout budget.
  - Delegates business flow to processing service.

- **`ImageProcessingService` (`IImageProcessingService`)**
  - Coordinates end-to-end processing pipeline.

- **`ImageAnalyzer` (Amazon Rekognition client)**
  - Performs label detection using configured max labels and confidence threshold.

- **`S3TaggingService`**
  - Writes analysis-derived tags to the source S3 object.

- **`ImageAnalysisRepository` (DynamoDB client)**
  - Stores analysis metadata/results into configured DynamoDB table.

- **`S3AnalysisOutputWriter`**
  - Writes optional analysis output to S3 output prefix.

- **`AppConfig`**
  - Loads and normalizes runtime settings from environment variables.

### Logical Architecture Flow

`S3 Object Created` -> `Lambda FunctionHandler` -> `Record Validation/Filtering` -> `ImageProcessingService.ProcessAsync`
-> `Rekognition Analysis` + `S3 Tagging` + `DynamoDB Persistence` + `S3 Output Write` -> `Logs/Result`

### Operational Characteristics

- **Event-driven and serverless**: scales with S3 event volume.
- **Separation of concerns**: orchestration, analysis, persistence, and output are isolated services.
- **Configuration-driven**: behavior controlled by environment-based `AppConfig`.
- **Timeout safety**: proactive cancellation before Lambda hard timeout.
- **Observability**: logs at start, skip, success, cancel, and failure points.

---

## High-Level Non-Functional Considerations

- **Reliability**
  - Current flow is fail-fast for exceptions during record processing (exception is rethrown).
  - Consider retry/idempotency strategy for duplicate S3 notifications.

- **Security**
  - Apply least-privilege IAM policies for S3, Rekognition, and DynamoDB access.

- **Performance**
  - Batch size and per-record processing time influence invocation duration.
  - Timeout-aware cancellation reduces abrupt Lambda termination.

- **Extensibility**
  - Additional enrichments (moderation, text detection, custom labels) can be added in processing service.
