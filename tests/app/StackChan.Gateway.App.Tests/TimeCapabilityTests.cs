using System.Globalization;
using Shouldly;
using StackChan.Capability.Time;
using Xunit;

namespace StackChan.Gateway.App.Tests;

/// <summary>Verifies the words that the time capability hands to the model.</summary>
public sealed class TimeCapabilityTests
{
    [Theory]
    [InlineData("2026-01-02T00:05:00Z", "今日は2026年1月2日、金曜日です。現在の時刻は9時5分です。")]
    [InlineData("2026-12-29T15:00:00Z", "今日は2026年12月30日、水曜日です。現在の時刻は0時0分です。")]
    [InlineData("2026-12-31T14:59:00Z", "今日は2026年12月31日、木曜日です。現在の時刻は23時59分です。")]
    public void 日付と時刻を_そのまま話せる文で返す(string utc, string expected)
    {
        var now = DateTimeOffset.Parse(utc, CultureInfo.InvariantCulture);

        new TimeCapability(new JapaneseClock(now)).GetCurrentTime().ShouldBe(expected);
    }

    /// <summary>A clock that stands still, nine hours ahead of UTC.</summary>
    private sealed class JapaneseClock(DateTimeOffset now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone { get; } =
            TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(9), "test", "test");

        public override DateTimeOffset GetUtcNow() => now;
    }
}
