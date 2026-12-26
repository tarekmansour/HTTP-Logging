using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Logging.API.Tests;

public class CountriesApiTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task ExistingCountry_ReturnsConflict()
    {
        var response = await factory.CreateClient()
            .PostAsJsonAsync("/api/countries", new Country("FR", "France", "Europe"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("already exists", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RequestIsLogged_WithoutItsBodyOrHeaders()
    {
        var logs = new LogCollector();
        using var app = factory.WithWebHostBuilder(host => host.ConfigureLogging(logging => logging.AddProvider(logs)));
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test", "header-secret");

        await client.PostAsJsonAsync("/api/countries", new Country("FR", "body-secret", "Europe"));

        Assert.Contains(logs.Messages, message => message.Contains("/api/countries") && message.Contains("409"));
        Assert.DoesNotContain(logs.Messages, message => message.Contains("body-secret"));
        Assert.DoesNotContain(logs.Messages, message => message.Contains("header-secret"));
    }

    [Fact]
    public async Task UnexpectedError_DoesNotExposeExceptionMessage()
    {
        var context = new DefaultHttpContext { RequestServices = factory.Services };
        context.Response.Body = new MemoryStream();
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);

        await handler.TryHandleAsync(context, new InvalidOperationException("internal-detail"), CancellationToken.None);

        context.Response.Body.Position = 0;
        using var problem = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal(500, context.Response.StatusCode);
        Assert.DoesNotContain("internal-detail", problem.RootElement.GetRawText());
        Assert.False(string.IsNullOrWhiteSpace(problem.RootElement.GetProperty("traceId").GetString()));
    }

    private sealed class LogCollector : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Messages.Enqueue(formatter(state, exception));
        public void Dispose() { }
    }
}
