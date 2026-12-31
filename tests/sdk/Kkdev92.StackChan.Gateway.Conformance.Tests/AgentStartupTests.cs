using Kkdev92.StackChan.Gateway.AgentFramework;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace Kkdev92.StackChan.Gateway.Conformance.Tests;

/// <summary>Verifies that a host does not start with agent settings that no turn can use.</summary>
public sealed class AgentStartupTests
{
    [Fact]
    public async Task API_キーが空なら_起動時に失敗する()
    {
        // The model client refuses an empty key. It is created on the first turn, so without this
        // check the host starts and then every turn fails.
        await using var app = Build(("StackChan:Agent:ApiKey", ""));

        var failure = await Should.ThrowAsync<OptionsValidationException>(
            () => app.StartAsync(TestContext.Current.CancellationToken));

        failure.Message.ShouldContain("StackChan:Agent:ApiKey");
    }

    [Fact]
    public async Task API_キーを省略すれば_既定の値で起動する()
    {
        // A local endpoint needs no key, so the option has a placeholder.
        await using var app = Build();

        await app.StartAsync(TestContext.Current.CancellationToken);
        await app.StopAsync(TestContext.Current.CancellationToken);
    }

    private static WebApplication Build(params (string Key, string Value)[] overrides)
    {
        var settings = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["StackChan:Agent:Endpoint"] = "http://127.0.0.1:1234/v1",
            ["StackChan:Agent:Model"] = "test-model",
            ["StackChan:Agent:Instructions"] = "みじかく答えて。",
        };

        foreach (var (key, value) in overrides)
        {
            settings[key] = value;
        }

        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddStackChanAgentFramework(builder.Configuration);

        return builder.Build();
    }
}
