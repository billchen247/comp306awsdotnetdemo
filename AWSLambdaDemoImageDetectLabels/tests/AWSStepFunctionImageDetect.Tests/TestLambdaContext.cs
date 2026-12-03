using Amazon.Lambda.Core;

namespace AWSStepFunctionImageDetect.Tests;

public sealed class TestLambdaContext : ILambdaContext
{
    public string AwsRequestId => Guid.NewGuid().ToString("N");
    public IClientContext ClientContext => null!;
    public string FunctionName => "test";
    public string FunctionVersion => "1";
    public ICognitoIdentity Identity => null!;
    public string InvokedFunctionArn => "arn:aws:lambda:test";
    public ILambdaLogger Logger { get; } = new TestLambdaLogger();
    public string LogGroupName => "test";
    public string LogStreamName => "test";
    public int MemoryLimitInMB => 512;
    public TimeSpan RemainingTime => TimeSpan.FromMinutes(1);

    private sealed class TestLambdaLogger : ILambdaLogger
    {
        public void Log(string message) { }
        public void LogLine(string message) { }
    }
}
