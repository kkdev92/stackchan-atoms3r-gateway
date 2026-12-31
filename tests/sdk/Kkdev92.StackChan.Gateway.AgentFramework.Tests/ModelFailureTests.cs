using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Kkdev92.StackChan.Gateway.Abstractions;
using Shouldly;
using Xunit;

namespace Kkdev92.StackChan.Gateway.AgentFramework.Tests;

/// <summary>Verifies how a failure of the model endpoint is reported to the device.</summary>
/// <remarks>
/// These tests connect to a local socket, because the exception to translate depends on the point at
/// which the HTTP client fails.
/// </remarks>
public sealed class ModelFailureTests
{
    [Fact(Timeout = 60_000)]
    public async Task モデルに接続できなければ_再試行できる_unavailable_にする()
    {
        // Take a free port and give it back, so that nothing listens on it.
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var failure = await AskAsync(port, TestContext.Current.CancellationToken);

        failure.Code.ShouldBe(GatewayErrorCode.Unavailable);
        failure.Retryable.ShouldBeTrue();
    }

    [Fact(Timeout = 60_000)]
    public async Task 応答の途中で接続が切れたら_再試行できる_unavailable_にする()
    {
        // Announce a longer body than the one sent, then close the connection.
        await using var model = new LocalModel(
            "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nContent-Length: 100000\r\n\r\n" +
            """data: {"id":"1","object":"chat.completion.chunk","created":1,"model":"m","choices":[{"index":0,"delta":{"role":"assistant","content":"はい。"}}]}""" +
            "\n\n");

        var failure = await AskAsync(model.Port, TestContext.Current.CancellationToken);

        failure.Code.ShouldBe(GatewayErrorCode.Unavailable);
        failure.Retryable.ShouldBeTrue();
    }

    [Fact(Timeout = 60_000)]
    public async Task 応答の_JSON_が壊れていたら_再試行できる_unavailable_にする()
    {
        await using var model = new LocalModel(
            "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nConnection: close\r\n\r\n" +
            "data: {broken\n\n");

        var failure = await AskAsync(model.Port, TestContext.Current.CancellationToken);

        failure.Code.ShouldBe(GatewayErrorCode.Unavailable);
        failure.Retryable.ShouldBeTrue();
    }

    [Theory(Timeout = 60_000)]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(503)]
    public async Task 失敗した要求を_送り直さない(int status)
    {
        // The device decides whether to try again, so a second request here only delays the failure.
        await using var model = new LocalModel(
            $"HTTP/1.1 {status} Failed\r\nContent-Type: application/json\r\nContent-Length: 2\r\nConnection: close\r\n\r\n{{}}");

        var failure = await AskAsync(model.Port, TestContext.Current.CancellationToken);

        failure.Code.ShouldBe(GatewayErrorCode.Unavailable);
        model.Requests.ShouldBe(1);
    }

    private static async Task<ProviderException> AskAsync(int port, CancellationToken cancellationToken)
    {
        var agent = new AgentFrameworkAgent(
            new AgentFrameworkOptions
            {
                Endpoint = $"http://127.0.0.1:{port}/v1",
                Model = "test-model",
                Name = "StackChan",
                Instructions = "みじかく答えて。",
            },
            []);

        var request = new AgentRequest(new SessionId("atoms3r-1"), new DeviceId("atoms3r-1"), "やあ");

        return await Should.ThrowAsync<ProviderException>(async () =>
        {
            await foreach (var _ in agent.StreamAsync(request, cancellationToken))
            {
            }
        });
    }

    /// <summary>A model endpoint that gives every request the same bytes and closes the connection.</summary>
    private sealed class LocalModel : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stopped = new();
        private readonly Task _serving;
        private int _requests;

        public LocalModel(string answer)
        {
            _listener.Start();
            _serving = ServeAsync(Encoding.UTF8.GetBytes(answer));
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public int Requests => Volatile.Read(ref _requests);

        public async ValueTask DisposeAsync()
        {
            await _stopped.CancelAsync();
            await _serving;
            _listener.Dispose();
            _stopped.Dispose();
        }

        private async Task ServeAsync(byte[] answer)
        {
            try
            {
                while (true)
                {
                    using var client = await _listener.AcceptTcpClientAsync(_stopped.Token);
                    await using var stream = client.GetStream();

                    await ReadRequestAsync(stream, _stopped.Token);
                    Interlocked.Increment(ref _requests);
                    await stream.WriteAsync(answer, _stopped.Token);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        /// <summary>Reads the whole request. Closing a connection with unread data would reset it.</summary>
        private static async Task ReadRequestAsync(Stream stream, CancellationToken cancellationToken)
        {
            var received = new StringBuilder();
            var buffer = new byte[4096];

            while (!IsComplete(received.ToString()))
            {
                var read = await stream.ReadAsync(buffer, cancellationToken);

                if (read == 0)
                {
                    return;
                }

                received.Append(Encoding.Latin1.GetString(buffer, 0, read));
            }
        }

        private static bool IsComplete(string request)
        {
            const string LengthHeader = "Content-Length:";

            var body = request.IndexOf("\r\n\r\n", StringComparison.Ordinal) + 4;

            if (body < 4)
            {
                return false;
            }

            var header = request.IndexOf(LengthHeader, 0, body, StringComparison.OrdinalIgnoreCase);

            if (header < 0)
            {
                // A chunked body ends with an empty chunk.
                return request.EndsWith("0\r\n\r\n", StringComparison.Ordinal);
            }

            var value = header + LengthHeader.Length;
            var end = request.IndexOf('\r', value);

            return request.Length - body >= int.Parse(request[value..end], CultureInfo.InvariantCulture);
        }
    }
}
