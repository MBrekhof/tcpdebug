using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace TcpDebug;

public sealed class DebugServer
{
    private WebApplication? _app;
    private CancellationTokenSource? _cts;

    public event Action<DebugEntry>? MessageReceived;
    public bool IsRunning => _app is not null;

    public async Task StartAsync(int port)
    {
        if (_app is not null) return;

        _cts = new CancellationTokenSource();

        var builder = WebApplication.CreateBuilder();
        builder.Services.AddCors();
        builder.WebHost.UseUrls($"http://*:{port}");
        builder.Logging.ClearProviders();

        _app = builder.Build();
        _app.UseCors(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());

        _app.MapGet("/", () => "tcpdebug is running");

        _app.MapPost("/debug", async (HttpRequest request) =>
        {
            string message;

            if (request.ContentType?.Contains("application/json") == true)
            {
                using var doc = await JsonDocument.ParseAsync(request.Body);
                message = doc.RootElement.TryGetProperty("message", out var prop)
                    ? prop.GetString() ?? "(empty)"
                    : doc.RootElement.GetRawText();
            }
            else
            {
                message = await new StreamReader(request.Body).ReadToEndAsync();
                if (string.IsNullOrWhiteSpace(message))
                    message = "(empty)";
            }

            var sourceIp = request.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            MessageReceived?.Invoke(new DebugEntry
            {
                Timestamp = DateTime.Now,
                SourceIp = sourceIp,
                Message = message
            });

            return Results.Ok(new { received = true });
        });

        await _app.StartAsync(_cts.Token);
    }

    public async Task StopAsync()
    {
        if (_app is null) return;

        _cts?.Cancel();
        try { await _app.StopAsync(); } catch { /* shutting down */ }
        await _app.DisposeAsync();
        _app = null;
        _cts?.Dispose();
        _cts = null;
    }
}
