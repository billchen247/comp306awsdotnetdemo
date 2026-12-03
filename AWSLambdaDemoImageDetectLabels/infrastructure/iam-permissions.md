# IAM Permissions for `AWSStepFunctionImageDetect`

## StartWorkflow Lambda
- `states:StartExecution`

## ValidateImage Lambda
- CloudWatch Logs basic execution permissions only.

## ProcessImageClaim Lambda
- `dynamodb:GetItem`
- `dynamodb:PutItem`
- `dynamodb:UpdateItem`
- `s3:GetObject`
- `s3:HeadObject`

## DetectLabels Lambda
- `rekognition:DetectLabels`

## DetectFaces Lambda
- `rekognition:DetectFaces`

## UpdateS3Tags Lambda
- `s3:GetObjectTagging`
- `s3:PutObjectTagging`

## SaveCompleted Lambda
- `dynamodb:UpdateItem`

## SaveFailed Lambda
- `dynamodb:UpdateItem`

## Step Functions execution role
- `lambda:InvokeFunction` for:
  - `ValidateImage`
  - `ProcessImageClaim`
  - `DetectLabels`
  - `DetectFaces`
  - `MergeResults`
  - `UpdateS3Tags`
  - `SaveCompleted`
  - `SaveFailed`

## S3 bucket notification permission
Grant S3 permission to invoke `StartWorkflow` Lambda for object-created events scoped to the `uploads/` prefix.
