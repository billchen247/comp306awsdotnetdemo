using Amazon.DynamoDBv2;
using Amazon.Rekognition;
using Amazon.S3;
using Amazon.StepFunctions;
using AWSStepFunctionImageDetect.Configuration;

namespace AWSStepFunctionImageDetect.Services;

public sealed class RuntimeFactory
{
    public AppConfig Config { get; }
    public IAmazonDynamoDB DynamoDb { get; }
    public IAmazonRekognition Rekognition { get; }
    public IAmazonS3 S3 { get; }
    public IAmazonStepFunctions StepFunctions { get; }

    public RuntimeFactory()
        : this(AppConfig.FromEnvironment(), new AmazonDynamoDBClient(), new AmazonRekognitionClient(), new AmazonS3Client(), new AmazonStepFunctionsClient())
    {
    }

    internal RuntimeFactory(AppConfig config, IAmazonDynamoDB dynamoDb, IAmazonRekognition rekognition, IAmazonS3 s3, IAmazonStepFunctions stepFunctions)
    {
        Config = config;
        DynamoDb = dynamoDb;
        Rekognition = rekognition;
        S3 = s3;
        StepFunctions = stepFunctions;
    }

    public ImageAnalysisRepository CreateRepository() => new(DynamoDb, Config);
    public RekognitionService CreateRekognitionService() => new(Rekognition, Config);
    public S3TaggingService CreateS3TaggingService() => new(S3);
}
