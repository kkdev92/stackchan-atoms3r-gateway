using Shouldly;
using StackChan.Gateway.App.Health;
using Xunit;

namespace StackChan.Gateway.App.Tests;

/// <summary>Verifies that callers share one check of the downstream services.</summary>
public sealed class ProviderProbeCacheTests
{
    private static ProviderHealthEndpoint.Probe[] Listening =>
        [new("stt", Listening: true, Milliseconds: 1)];

    [Fact]
    public async Task 確認の実行中に届いた要求は_その結果を待つ()
    {
        var cache = new ProviderHealthEndpoint.ProbeCache();
        var pending = new TaskCompletionSource<ProviderHealthEndpoint.Probe[]>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var started = 0;

        Task<ProviderHealthEndpoint.Probe[]> Check()
        {
            Interlocked.Increment(ref started);

            return pending.Task;
        }

        var waiting = Enumerable.Range(0, 20).Select(_ => cache.GetAsync(Check)).ToArray();

        var checks = Listening;
        pending.SetResult(checks);

        foreach (var result in await Task.WhenAll(waiting))
        {
            result.ShouldBeSameAs(checks);
        }

        // The result also answers a request that arrives shortly afterwards.
        (await cache.GetAsync(Check)).ShouldBeSameAs(checks);
        started.ShouldBe(1);
    }

    [Fact]
    public async Task 確認が失敗しても_次の要求で確かめ直す()
    {
        var cache = new ProviderHealthEndpoint.ProbeCache();

        await Should.ThrowAsync<InvalidOperationException>(
            () => cache.GetAsync(() => throw new InvalidOperationException("failed")));

        var checks = Listening;

        (await cache.GetAsync(() => Task.FromResult(checks))).ShouldBeSameAs(checks);
    }
}
