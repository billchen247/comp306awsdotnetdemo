using Amazon.Lambda.Core;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace Week12LiveDemoAwsLambdaHello;

public class Function
{
    /// <summary>
    /// A simple function that logs debug information and returns a personalized Hello World message with current time.
    /// </summary>
    /// <param name="userName">The user name provided to the Lambda function.</param>
    /// <param name="context">The ILambdaContext that provides methods for logging and describing the Lambda environment.</param>
    /// <returns>A hello world message including current UTC time and the user name.</returns>
    public string FunctionHandler(string userName, ILambdaContext context)
    {
        var nowUtc = DateTime.UtcNow;
        var normalizedUserName = string.IsNullOrWhiteSpace(userName) ? "Guest" : userName.Trim();

        context.Logger.LogLine($"DEBUG: FunctionHandler invoked. UserName: '{normalizedUserName}', TimeUtc: {nowUtc:O}");

        return $"Hello World, {normalizedUserName}! Current UTC time: {nowUtc:O}";
    }
}
