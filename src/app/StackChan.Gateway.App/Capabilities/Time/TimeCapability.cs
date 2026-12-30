using System.Globalization;
using Kkdev92.StackChan.Gateway.Abstractions;

namespace StackChan.Capability.Time;

/// <summary>
/// Returns the current date and time in spoken Japanese.
/// </summary>
/// <remarks>
/// <para>
/// This class is independent of agent-specific types. It can be registered as a capability or called directly.
/// </para>
/// <para>
/// The result is sentences instead of a timestamp, like the result of the weather capability. A small
/// model repeats a sentence more reliably than it puts a timestamp into words. The date comes first:
/// with the time first, <c>Phi-4-mini</c> answered some questions about the time with the word "None".
/// </para>
/// </remarks>
/// <param name="timeProvider">The source of the current time.</param>
public sealed class TimeCapability(TimeProvider timeProvider) : ICapability
{
    private static readonly CultureInfo JapaneseCulture = new("ja-JP");

    /// <summary>Returns the local date and time in sentences that can be spoken as they are.</summary>
    [CapabilityAction(
        "get_current_time",
        "現在の日付と時刻を取得します。時刻を聞かれたら必ずこれを使ってください。",
        IsReadOnly = true,
        Triggers = ["何時", "なんじ", "時刻", "何日", "なんにち", "日付", "曜日"])]
    public string GetCurrentTime() =>
        timeProvider.GetLocalNow().ToString(
            "今日はyyyy年M月d日、ddddです。現在の時刻はH時m分です。", JapaneseCulture);
}
