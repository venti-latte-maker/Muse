using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Muse.Api.Exceptions;

namespace Muse.Api.Tests.Exceptions;

public class ExceptionHandlingMiddlewareTests
{
    private static async Task<(int StatusCode, string Body)> InvokeAsync(RequestDelegate next)
    {
        var middleware = new ExceptionHandlingMiddleware(next, NullLogger<ExceptionHandlingMiddleware>.Instance);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        using var reader = new StreamReader(context.Response.Body);
        var body = await reader.ReadToEndAsync();

        return (context.Response.StatusCode, body);
    }

    [Fact]
    public async Task InvokeAsync_LetsSuccessfulRequestsThrough_Unchanged()
    {
        var (statusCode, body) = await InvokeAsync(ctx =>
        {
            ctx.Response.StatusCode = 200;
            return Task.CompletedTask;
        });

        Assert.Equal(200, statusCode);
        Assert.Equal(string.Empty, body);
    }

    [Fact]
    public async Task InvokeAsync_WritesAuthExceptionStatusCodeAndMessage()
    {
        var (statusCode, body) = await InvokeAsync(_ => throw new AuthException("Invalid email or password.", 401));

        Assert.Equal(401, statusCode);
        var json = JsonDocument.Parse(body);
        Assert.Equal("Invalid email or password.", json.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public async Task InvokeAsync_MapsUnhandledExceptionTo500_WithGenericMessage_HidingDetails()
    {
        var (statusCode, body) = await InvokeAsync(
            _ => throw new InvalidOperationException("some internal DB connection string leaked here"));

        Assert.Equal(500, statusCode);
        var json = JsonDocument.Parse(body);
        var message = json.RootElement.GetProperty("error").GetString();
        Assert.Equal("Something went wrong. Please try again later.", message);
        Assert.DoesNotContain("DB connection string", message);
    }
}
