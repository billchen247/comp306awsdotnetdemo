using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using AWSLambdaDemoImageDetectLabels.Configuration;
using AWSLambdaDemoImageDetectLabels.Models;

namespace AWSLambdaDemoImageDetectLabels.Services;

public sealed class ImageAnalysisRepository(IAmazonDynamoDB dynamoDbClient, AppConfig config) : IImageAnalysisRepository
{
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

    public Task UpsertProcessingAsync(ImageAnalysisRecord record, CancellationToken cancellationToken)
    {
        record.Status = ProcessingStatuses.Processing;
        record.AnalyzedAt = null;
        record.ErrorMessage = null;
        return PutAsync(record, cancellationToken);
    }

    public Task UpsertCompletedAsync(ImageAnalysisRecord record, CancellationToken cancellationToken)
    {
        record.Status = ProcessingStatuses.Completed;
        record.AnalyzedAt = DateTime.UtcNow.ToString("O");
        record.ErrorMessage = null;
        return PutAsync(record, cancellationToken);
    }

    public Task UpsertFailedAsync(ImageAnalysisRecord record, CancellationToken cancellationToken)
    {
        record.Status = ProcessingStatuses.Failed;
        record.AnalyzedAt = DateTime.UtcNow.ToString("O");
        return PutAsync(record, cancellationToken);
    }

    private Task PutAsync(ImageAnalysisRecord record, CancellationToken cancellationToken)
        => dynamoDbClient.PutItemAsync(new PutItemRequest
        {
            TableName = config.DynamoDbTableName,
            Item = ToItem(record)
        }, cancellationToken);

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
            item["labels"] = new AttributeValue
            {
                L = record.Labels.Select(label => new AttributeValue
                {
                    M = new Dictionary<string, AttributeValue>
                    {
                        ["name"] = new AttributeValue { S = label.Name },
                        ["confidence"] = new AttributeValue { N = label.Confidence.ToString(System.Globalization.CultureInfo.InvariantCulture) }
                    }
                }).ToList()
            };
        }

        if (record.Faces is { Count: > 0 })
        {
            item["faces"] = new AttributeValue
            {
                L = record.Faces.Select(face => new AttributeValue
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
            ObjectSize = item.TryGetValue("objectSize", out var objectSize) && long.TryParse(objectSize.N, out var parsedSize) ? parsedSize : null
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
