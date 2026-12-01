# AWS Lambda S3 Image Recognition Demo (.NET 8)

This project implements an event-driven image analysis pipeline using AWS Lambda, Amazon S3, Amazon Rekognition, and DynamoDB.

## Architecture

```mermaid
flowchart LR
    U[User Uploads Image] --> S3[(S3 Bucket uploads/)]
    S3 -->|ObjectCreated| L[Lambda Function]
    L --> R1[Rekognition DetectLabels]
    L --> R2[Rekognition DetectFaces]
    L --> T[S3 Object Tags Update]
    L --> D[(DynamoDB ImageAnalysis)]
    L --> A[(S3 analysis/ JSON Optional)]
    L --> C[CloudWatch Logs]
```

## Services used

- Amazon S3
- AWS Lambda (.NET 8)
- Amazon Rekognition (`DetectLabels`, `DetectFaces`)
- Amazon DynamoDB
- Amazon CloudWatch Logs
- AWS SAM

## Behavior

- Trigger: S3 `ObjectCreated` events under `uploads/`
- Supported extensions: `.jpg`, `.jpeg`, `.png` (case-insensitive)
- Decodes URL-encoded keys
- Ignores unsupported files and non-upload prefixes
- Detects labels and faces
- Preserves existing non-`AI:` tags and replaces only `AI:` tags
- Stores structured analysis record in DynamoDB
- Uses statuses: `Processing`, `Completed`, `Failed`
- Deterministic `imageId` avoids duplicate records for duplicate S3 notifications

## Configuration (environment variables)

- `DYNAMODB_TABLE_NAME` (default: `ImageAnalysis`)
- `REKOGNITION_MAX_LABELS` (default: `10`)
- `REKOGNITION_MIN_CONFIDENCE` (default: `80`)
- `S3_UPLOAD_PREFIX` (default: `uploads/`)
- `S3_ANALYSIS_PREFIX` (optional, e.g. `analysis/`)

## Local build and test

```bash
dotnet build AWSLambdaDemoImageDetectLabels/AWSLambdaDemoImageDetectLabels.csproj
dotnet test AWSLambdaDemoImageDetectLabels.Tests/AWSLambdaDemoImageDetectLabels.Tests.csproj
```

## Deploy with SAM

```bash
cd AWSLambdaDemoImageDetectLabels
sam build
sam deploy --guided
```

Use the SAM parameter `ImageBucketName` during guided deploy.

## Required IAM permissions

Lambda execution role requires:

- `s3:GetObject`
- `s3:GetObjectTagging`
- `s3:PutObjectTagging`
- `s3:PutObject` (for optional `analysis/` output)
- `rekognition:DetectLabels`
- `rekognition:DetectFaces`
- `dynamodb:GetItem`
- `dynamodb:PutItem`
- CloudWatch Logs write permissions

## Create or configure S3 bucket

- The SAM template creates the bucket (`ImageBucketName` parameter).
- Event notifications are configured for `uploads/` prefix.

## End-to-end example

1. Upload image:
   - `uploads/dog.jpg`
2. Lambda runs automatically.
3. Check tags on `uploads/dog.jpg`:
   - `AI:Status=Completed`
   - `AI:Label1=...`
   - `AI:FaceCount=...`
4. Check DynamoDB table `ImageAnalysis` for the item keyed by `imageId`.
5. Check CloudWatch logs for processing details.

## Troubleshooting

- **No invocation**: verify S3 notification exists for `uploads/` prefix.
- **Access denied**: verify Lambda role permissions for S3, Rekognition, DynamoDB.
- **No DynamoDB item**: inspect CloudWatch logs for error and status `Failed` updates.
- **Unsupported file ignored**: use `.jpg`, `.jpeg`, or `.png` only.

## Costs and cleanup

Rekognition, Lambda, S3, DynamoDB, and CloudWatch usage may incur charges.

After testing, delete resources:

```bash
sam delete
```

Also remove leftover objects from the S3 bucket if needed.

## Safety note

This is a learning demo. It does not implement face identification or face matching.
Do not store unnecessary personal data and do not make uploaded images public.
