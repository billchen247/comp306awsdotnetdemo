using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using AWSStepFunctionImageDetect.Configuration;
using AWSStepFunctionImageDetect.Helpers;
using AWSStepFunctionImageDetect.Models;

namespace AWSStepFunctionImageDetect.Services;

public enum ClaimDecision
{
    Eligible,
    AlreadyCompleted,
    AlreadyProcessing,
    MissingInput
}

public sealed class ClaimResult
{
    public ClaimDecision Decision { get; set; }
    public ImageAnalysisRecord? Record { get; set; }
    public string? Reason { get; set; }
}

public sealed class ImageAnalysisRepository(IAmazonDynamoDB dynamoDbClient, AppConfig config)
{
    public async Task<ClaimResult> ClaimForProcessingAsync(WorkflowState state, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(state.ImageId) || string.IsNullOrWhiteSpace(state.Bucket) || string.IsNullOrWhiteSpace(state.ObjectKey))
        {
            return new ClaimResult { Decision = ClaimDecision.MissingInput, Reason = "Missing identity fields." };
        }

        var now = DateTimeOffset.UtcNow;
        var leaseExpiry = now.AddSeconds(config.ProcessingLeaseSeconds).ToUnixTimeSeconds();
        state.ProcessingOwner ??= state.ExecutionId;

        var newRecord = new ImageAnalysisRecord
        {
            ImageId = state.ImageId,
            Bucket = state.Bucket,
            ObjectKey = state.ObjectKey,
            FileName = S3ObjectKeyHelper.GetFileName(state.ObjectKey),
            ContentType = state.ContentType,
            Status = ProcessingStatuses.Processing,
            CreatedAt = now.UtcDateTime.ToString("O"),
            ETag = state.ETag,
            ObjectSize = state.ObjectSize,
            ProcessingOwner = state.ProcessingOwner,
            LeaseExpiresAtUnix = leaseExpiry,
            FaceCount = 0
        };

        try
        {
            await dynamoDbClient.PutItemAsync(new PutItemRequest
            {
                TableName = config.DynamoDbTableName,
                Item = ToItem(newRecord),
                ConditionExpression = "attribute_not_exists(imageId)"
            }, cancellationToken);

            state.LeaseExpiresAtUnix = leaseExpiry;
            return new ClaimResult { Decision = ClaimDecision.Eligible, Record = newRecord };
        }
        catch (ConditionalCheckFailedException)
        {
            var existing = await GetAsync(state.ImageId, cancellationToken);
            if (existing is null)
            {
                return new ClaimResult { Decision = ClaimDecision.AlreadyProcessing, Reason = "Concurrent claim detected." };
            }

            if (existing.Status == ProcessingStatuses.Completed)
            {
                return new ClaimResult { Decision = ClaimDecision.AlreadyCompleted, Record = existing, Reason = "Record already completed." };
            }

            if (existing.Status == ProcessingStatuses.Processing)
            {
                if (existing.LeaseExpiresAtUnix.HasValue && existing.LeaseExpiresAtUnix.Value < now.ToUnixTimeSeconds())
                {
                    var reclaimed = await TryReclaimStaleProcessingAsync(state, leaseExpiry, cancellationToken);
                    if (reclaimed)
                    {
                        state.LeaseExpiresAtUnix = leaseExpiry;
                        return new ClaimResult { Decision = ClaimDecision.Eligible, Record = existing, Reason = "Reclaimed stale processing lease." };
                    }
                }

                return new ClaimResult { Decision = ClaimDecision.AlreadyProcessing, Record = existing, Reason = "Record already in processing." };
            }

            if (existing.Status == ProcessingStatuses.Failed)
            {
                var claimed = await TryClaimFailedRecordAsync(state, leaseExpiry, cancellationToken);
                if (claimed)
                {
                    state.LeaseExpiresAtUnix = leaseExpiry;
                    return new ClaimResult { Decision = ClaimDecision.Eligible, Record = existing, Reason = "Retry from failed status." };
                }

                return new ClaimResult { Decision = ClaimDecision.AlreadyProcessing, Record = existing, Reason = "Failed record claim lost to another execution." };
            }

            return new ClaimResult { Decision = ClaimDecision.AlreadyProcessing, Record = existing, Reason = $"Unknown existing status: {existing.Status}" };
        }
    }

    public async Task SaveCompletedAsync(WorkflowState state, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow.ToString("O");

        var updateParts = new List<string>
        {
            "#status = :completed",
            "analyzedAt = :analyzedAt",
            "faceCount = :faceCount"
        };

        var removeParts = new List<string> { "errorMessage" };

        var expressionAttributeValues = new Dictionary<string, AttributeValue>
        {
            [":completed"] = new AttributeValue { S = ProcessingStatuses.Completed },
            [":processing"] = new AttributeValue { S = ProcessingStatuses.Processing },
            [":owner"] = new AttributeValue { S = state.ProcessingOwner ?? state.ExecutionId },
            [":analyzedAt"] = new AttributeValue { S = now },
            [":faceCount"] = new AttributeValue { N = state.Faces.Count.ToString() }
        };

        if (state.Labels.Count > 0)
        {
            updateParts.Add("labels = :labels");
            expressionAttributeValues[":labels"] = BuildLabelsAttribute(state.Labels);
        }
        else
        {
            removeParts.Add("labels");
        }

        if (state.Faces.Count > 0)
        {
            updateParts.Add("faces = :faces");
            expressionAttributeValues[":faces"] = BuildFacesAttribute(state.Faces);
        }
        else
        {
            removeParts.Add("faces");
        }

        var updateExpression = $"SET {string.Join(", ", updateParts)}";
        if (removeParts.Count > 0)
        {
            updateExpression += $" REMOVE {string.Join(", ", removeParts)}";
        }

        await dynamoDbClient.UpdateItemAsync(new UpdateItemRequest
        {
            TableName = config.DynamoDbTableName,
            Key = new Dictionary<string, AttributeValue> { ["imageId"] = new AttributeValue { S = state.ImageId } },
            UpdateExpression = updateExpression,
            ConditionExpression = "#status = :processing AND #owner = :owner",
            ExpressionAttributeNames = new Dictionary<string, string>
            {
                ["#status"] = "status",
                ["#owner"] = "processingOwner"
            },
            ExpressionAttributeValues = expressionAttributeValues
        }, cancellationToken);
    }

    public async Task SaveFailedAsync(WorkflowState state, string errorMessage, CancellationToken cancellationToken)
    {
        var safeMessage = errorMessage.Length <= 500 ? errorMessage : errorMessage[..500];

        await dynamoDbClient.UpdateItemAsync(new UpdateItemRequest
        {
            TableName = config.DynamoDbTableName,
            Key = new Dictionary<string, AttributeValue> { ["imageId"] = new AttributeValue { S = state.ImageId } },
            UpdateExpression = "SET #status = :failed, analyzedAt = :analyzedAt, errorMessage = :errorMessage",
            ConditionExpression = "#status = :processing AND #owner = :owner",
            ExpressionAttributeNames = new Dictionary<string, string>
            {
                ["#status"] = "status",
                ["#owner"] = "processingOwner"
            },
            ExpressionAttributeValues = new Dictionary<string, AttributeValue>
            {
                [":failed"] = new AttributeValue { S = ProcessingStatuses.Failed },
                [":processing"] = new AttributeValue { S = ProcessingStatuses.Processing },
                [":owner"] = new AttributeValue { S = state.ProcessingOwner ?? state.ExecutionId },
                [":analyzedAt"] = new AttributeValue { S = DateTime.UtcNow.ToString("O") },
                [":errorMessage"] = new AttributeValue { S = safeMessage }
            }
        }, cancellationToken);
    }

    public async Task<ImageAnalysisRecord?> GetAsync(string imageId, CancellationToken cancellationToken)
    {
        var response = await dynamoDbClient.GetItemAsync(new GetItemRequest
        {
            TableName = config.DynamoDbTableName,
            Key = new Dictionary<string, AttributeValue>
            {
                ["imageId"] = new AttributeValue { S = imageId }
            }
        }, cancellationToken);

        return response.Item.Count == 0 ? null : FromItem(response.Item);
    }

    private async Task<bool> TryClaimFailedRecordAsync(WorkflowState state, long leaseExpiry, CancellationToken cancellationToken)
    {
        try
        {
            await dynamoDbClient.UpdateItemAsync(new UpdateItemRequest
            {
                TableName = config.DynamoDbTableName,
                Key = new Dictionary<string, AttributeValue>
                {
                    ["imageId"] = new AttributeValue { S = state.ImageId }
                },
                UpdateExpression = "SET #status = :processing, processingOwner = :owner, leaseExpiresAtUnix = :leaseExpiry, eTag = :etag, objectSize = :objectSize REMOVE errorMessage, analyzedAt, labels, faces",
                ConditionExpression = "#status = :failed",
                ExpressionAttributeNames = new Dictionary<string, string>
                {
                    ["#status"] = "status"
                },
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":processing"] = new AttributeValue { S = ProcessingStatuses.Processing },
                    [":failed"] = new AttributeValue { S = ProcessingStatuses.Failed },
                    [":owner"] = new AttributeValue { S = state.ProcessingOwner ?? state.ExecutionId },
                    [":leaseExpiry"] = new AttributeValue { N = leaseExpiry.ToString() },
                    [":etag"] = new AttributeValue { S = state.ETag ?? string.Empty },
                    [":objectSize"] = new AttributeValue { N = (state.ObjectSize ?? 0L).ToString() }
                }
            }, cancellationToken);

            return true;
        }
        catch (ConditionalCheckFailedException)
        {
            return false;
        }
    }

    private async Task<bool> TryReclaimStaleProcessingAsync(WorkflowState state, long leaseExpiry, CancellationToken cancellationToken)
    {
        try
        {
            await dynamoDbClient.UpdateItemAsync(new UpdateItemRequest
            {
                TableName = config.DynamoDbTableName,
                Key = new Dictionary<string, AttributeValue>
                {
                    ["imageId"] = new AttributeValue { S = state.ImageId }
                },
                UpdateExpression = "SET processingOwner = :owner, leaseExpiresAtUnix = :leaseExpiry REMOVE errorMessage, analyzedAt",
                ConditionExpression = "#status = :processing AND leaseExpiresAtUnix < :now",
                ExpressionAttributeNames = new Dictionary<string, string>
                {
                    ["#status"] = "status"
                },
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":processing"] = new AttributeValue { S = ProcessingStatuses.Processing },
                    [":owner"] = new AttributeValue { S = state.ProcessingOwner ?? state.ExecutionId },
                    [":leaseExpiry"] = new AttributeValue { N = leaseExpiry.ToString() },
                    [":now"] = new AttributeValue { N = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString() }
                }
            }, cancellationToken);

            return true;
        }
        catch (ConditionalCheckFailedException)
        {
            return false;
        }
    }

    private static AttributeValue BuildLabelsAttribute(List<DetectedLabelDto> labels)
        => new()
        {
            L = labels.Select(label => new AttributeValue
            {
                M = new Dictionary<string, AttributeValue>
                {
                    ["name"] = new AttributeValue { S = label.Name },
                    ["confidence"] = new AttributeValue { N = label.Confidence.ToString(System.Globalization.CultureInfo.InvariantCulture) }
                }
            }).ToList()
        };

    private static AttributeValue BuildFacesAttribute(List<DetectedFaceDto> faces)
        => new()
        {
            L = faces.Select(face => new AttributeValue
            {
                M = new Dictionary<string, AttributeValue>
                {
                    ["confidence"] = new AttributeValue { N = face.Confidence.ToString(System.Globalization.CultureInfo.InvariantCulture) },
                    ["boundingBox"] = new AttributeValue
                    {
                        M = new Dictionary<string, AttributeValue>
                        {
                            ["width"] = new AttributeValue { N = face.BoundingBox.Width.ToString(System.Globalization.CultureInfo.InvariantCulture) },
                            ["height"] = new AttributeValue { N = face.BoundingBox.Height.ToString(System.Globalization.CultureInfo.InvariantCulture) },
                            ["left"] = new AttributeValue { N = face.BoundingBox.Left.ToString(System.Globalization.CultureInfo.InvariantCulture) },
                            ["top"] = new AttributeValue { N = face.BoundingBox.Top.ToString(System.Globalization.CultureInfo.InvariantCulture) }
                        }
                    }
                }
            }).ToList()
        };

    public static Dictionary<string, AttributeValue> ToItem(ImageAnalysisRecord record)
    {
        var item = new Dictionary<string, AttributeValue>
        {
            ["imageId"] = new AttributeValue { S = record.ImageId },
            ["bucket"] = new AttributeValue { S = record.Bucket },
            ["objectKey"] = new AttributeValue { S = record.ObjectKey },
            ["fileName"] = new AttributeValue { S = record.FileName },
            ["status"] = new AttributeValue { S = record.Status },
            ["faceCount"] = new AttributeValue { N = record.FaceCount.ToString() },
            ["createdAt"] = new AttributeValue { S = record.CreatedAt }
        };

        if (record.Labels is { Count: > 0 })
        {
            item["labels"] = BuildLabelsAttribute(record.Labels);
        }

        if (record.Faces is { Count: > 0 })
        {
            item["faces"] = BuildFacesAttribute(record.Faces);
        }

        if (!string.IsNullOrWhiteSpace(record.ContentType))
        {
            item["contentType"] = new AttributeValue { S = record.ContentType };
        }

        if (!string.IsNullOrWhiteSpace(record.AnalyzedAt))
        {
            item["analyzedAt"] = new AttributeValue { S = record.AnalyzedAt };
        }

        if (!string.IsNullOrWhiteSpace(record.ErrorMessage))
        {
            item["errorMessage"] = new AttributeValue { S = record.ErrorMessage };
        }

        if (!string.IsNullOrWhiteSpace(record.ETag))
        {
            item["eTag"] = new AttributeValue { S = record.ETag };
        }

        if (record.ObjectSize.HasValue)
        {
            item["objectSize"] = new AttributeValue { N = record.ObjectSize.Value.ToString() };
        }

        if (!string.IsNullOrWhiteSpace(record.ProcessingOwner))
        {
            item["processingOwner"] = new AttributeValue { S = record.ProcessingOwner };
        }

        if (record.LeaseExpiresAtUnix.HasValue)
        {
            item["leaseExpiresAtUnix"] = new AttributeValue { N = record.LeaseExpiresAtUnix.Value.ToString() };
        }

        return item;
    }

    public static ImageAnalysisRecord FromItem(Dictionary<string, AttributeValue> item)
    {
        var record = new ImageAnalysisRecord
        {
            ImageId = item["imageId"].S,
            Bucket = item.TryGetValue("bucket", out var bucket) ? bucket.S : string.Empty,
            ObjectKey = item.TryGetValue("objectKey", out var objectKey) ? objectKey.S : string.Empty,
            FileName = item.TryGetValue("fileName", out var fileName) ? fileName.S : string.Empty,
            ContentType = item.TryGetValue("contentType", out var contentType) ? contentType.S : null,
            Status = item.TryGetValue("status", out var status) ? status.S : ProcessingStatuses.Processing,
            FaceCount = item.TryGetValue("faceCount", out var faceCount) && int.TryParse(faceCount.N, out var parsedFaceCount) ? parsedFaceCount : 0,
            CreatedAt = item.TryGetValue("createdAt", out var createdAt) ? createdAt.S : DateTime.UtcNow.ToString("O"),
            AnalyzedAt = item.TryGetValue("analyzedAt", out var analyzedAt) ? analyzedAt.S : null,
            ErrorMessage = item.TryGetValue("errorMessage", out var errorMessage) ? errorMessage.S : null,
            ETag = item.TryGetValue("eTag", out var eTag) ? eTag.S : null,
            ObjectSize = item.TryGetValue("objectSize", out var objectSize) && long.TryParse(objectSize.N, out var parsedSize) ? parsedSize : null,
            ProcessingOwner = item.TryGetValue("processingOwner", out var owner) ? owner.S : null,
            LeaseExpiresAtUnix = item.TryGetValue("leaseExpiresAtUnix", out var lease) && long.TryParse(lease.N, out var parsedLease) ? parsedLease : null
        };

        if (item.TryGetValue("labels", out var labels) && labels.L is not null)
        {
            record.Labels = labels.L.Select(attribute => new DetectedLabelDto
            {
                Name = attribute.M["name"].S,
                Confidence = float.Parse(attribute.M["confidence"].N, System.Globalization.CultureInfo.InvariantCulture)
            }).ToList();
        }

        if (item.TryGetValue("faces", out var faces) && faces.L is not null)
        {
            record.Faces = faces.L.Select(attribute =>
            {
                var map = attribute.M;
                var box = map["boundingBox"].M;
                return new DetectedFaceDto
                {
                    Confidence = float.Parse(map["confidence"].N, System.Globalization.CultureInfo.InvariantCulture),
                    BoundingBox = new BoundingBoxDto
                    {
                        Width = float.Parse(box["width"].N, System.Globalization.CultureInfo.InvariantCulture),
                        Height = float.Parse(box["height"].N, System.Globalization.CultureInfo.InvariantCulture),
                        Left = float.Parse(box["left"].N, System.Globalization.CultureInfo.InvariantCulture),
                        Top = float.Parse(box["top"].N, System.Globalization.CultureInfo.InvariantCulture)
                    }
                };
            }).ToList();
            record.FaceCount = record.Faces.Count;
        }

        return record;
    }
}
