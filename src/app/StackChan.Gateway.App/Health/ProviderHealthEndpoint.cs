using System.Diagnostics;
using System.Net.Sockets;
using Kkdev92.StackChan.Gateway.AgentFramework;
using Kkdev92.StackChan.Gateway.Diagnostics;
using Microsoft.Extensions.Options;
using StackChan.Provider.PiperPlus;
using StackChan.Provider.WhisperCpp;

namespace StackChan.Gateway.App.Health;

/// <summary>Checks connectivity to external providers.</summary>
/// <remarks>
/// The application composes Whisper, Piper, and the language model. The app-specific provider list
/// remains here instead of being embedded in an SDK package.
/// </remarks>
internal static class ProviderHealthEndpoint
{
    // Share recent results to prevent an unauthenticated endpoint from creating a connection burst.
    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(2);

    internal readonly record struct Probe(string Name, bool Listening, long Milliseconds);

    // Scope the cache to the DI container so results from different hosts cannot mix.
    internal sealed class ProbeCache
    {
        private readonly Lock _gate = new();

        private (long Stamp, Probe[] Checks)? _last;

        private Task<Probe[]>? _running;

        public Task<Probe[]> GetAsync(Func<Task<Probe[]>> check)
        {
            lock (_gate)
            {
                if (_last is { } last && Stopwatch.GetElapsedTime(last.Stamp) < CacheFor)
                {
                    return Task.FromResult(last.Checks);
                }

                // Join the check that is already running. Otherwise every request that arrives before
                // the first result would open its own connections.
                return _running ??= RunAsync(check);
            }
        }

        private async Task<Probe[]> RunAsync(Func<Task<Probe[]>> check)
        {
            // Leave the caller's lock first, so that _running is assigned before it can be cleared.
            await Task.Yield();

            try
            {
                var checks = await check().ConfigureAwait(false);

                lock (_gate)
                {
                    _last = (Stopwatch.GetTimestamp(), checks);
                }

                return checks;
            }
            finally
            {
                lock (_gate)
                {
                    _running = null;
                }
            }
        }
    }

    public static IEndpointRouteBuilder MapProviderHealth(this IEndpointRouteBuilder app)
    {
        // Check only TCP connectivity, without inference, to limit response time and processing load.
        //
        // whisper-server does not respond to GET, so a shared HTTP probe cannot be used.
        // TCP connectivity does not prove full service health, hence the result name "listening".
        // Do not include internal network endpoints in the response.
        app.MapGet("/health/providers", async (
            IServiceProvider services,
            CancellationToken cancellationToken) =>
        {
            var offline = services.GetRequiredService<IOptions<OfflineOptions>>().Value;

            if (offline.Enabled)
            {
                return Results.Json(new { status = "ok", mode = "offline" });
            }

            var whisper = services.GetRequiredService<IOptions<WhisperCppOptions>>().Value;
            var piper = services.GetRequiredService<IOptions<PiperPlusOptions>>().Value;
            var agent = services.GetRequiredService<IOptions<AgentFrameworkOptions>>().Value;

            var checks = await ProbeAsync(
                services.GetRequiredService<ProbeCache>(),
                whisper.Endpoint,
                piper.Endpoint,
                agent.Endpoint,
                cancellationToken);

            var allUp = checks.All(check => check.Listening);

            return Results.Json(
                new
                {
                    status = allUp ? "ok" : "down",
                    providers = checks.ToDictionary(
                        check => check.Name,
                        check => new { listening = check.Listening, ms = check.Milliseconds }),
                },
                statusCode: allUp
                    ? StatusCodes.Status200OK
                    : StatusCodes.Status503ServiceUnavailable);
        });

        return app;
    }

    // The request's token ends only its own wait. Other requests may be waiting for the same check, and
    // each connection attempt has its own time limit.
    private static Task<Probe[]> ProbeAsync(
        ProbeCache cache,
        string stt,
        string tts,
        string model,
        CancellationToken cancellationToken) =>
        cache.GetAsync(() => Task.WhenAll(
                Listening("stt", stt),
                Listening("tts", tts),
                Listening("model", model)))
            .WaitAsync(cancellationToken);

    // Return only TCP success and elapsed time, without exposing endpoints or failure details.
    private static async Task<Probe> Listening(string name, string endpoint)
    {
        var began = Stopwatch.GetTimestamp();

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));

        try
        {
            var uri = new Uri(endpoint);

            using var socket = new TcpClient();
            await socket.ConnectAsync(uri.Host, uri.Port, timeout.Token).ConfigureAwait(false);

            return new Probe(name, true, Elapsed(began));
        }
        catch (Exception)
        {
            return new Probe(name, false, Elapsed(began));
        }

        static long Elapsed(long began) =>
            (long)Stopwatch.GetElapsedTime(began).TotalMilliseconds;
    }
}
