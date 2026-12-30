using System.Text;
using System.Text.Json;
using Kkdev92.StackChan.Gateway.Protocol.Atoms3R.Sse;
using Kkdev92.StackChan.Gateway.TestKit;
using Microsoft.AspNetCore.Http;
using Shouldly;
using Xunit;

namespace Kkdev92.StackChan.Gateway.Protocol.Atoms3R.Tests;

/// <summary>Verifies that the text of an event uses only the JSON escapes the firmware reads.</summary>
/// <remarks>
/// The firmware reads the two-character escapes and drops an event that contains <c>\uXXXX</c>,
/// together with its audio.
/// </remarks>
public sealed class EventTextTests
{
    [Fact]
    public async Task どの文字も_Unicode_エスケープにせず送信する()
    {
        // Every character of the basic multilingual plane, and a few from each plane above it.
        var characters = Enumerable.Range(0, 0x10000)
            .Where(value => value is < 0xD800 or > 0xDFFF)
            .Concat(Enumerable.Range(1, 16).SelectMany(
                plane => new[] { plane << 16, (plane << 16) + 0xF600, (plane << 16) + 0xFFFF }))
            .Select(char.ConvertFromUtf32);

        var texts = characters.Chunk(256).Select(block => string.Concat(block)).ToList();

        var lines = await SendAsync(texts, static (json, text) => json.WriteString("text", text));

        lines.Count.ShouldBe(texts.Count);

        for (var index = 0; index < texts.Count; index++)
        {
            lines[index].ShouldNotContain(@"\u");
            TextOf(lines[index]).ShouldBe(WithoutLongControls(texts[index]));
        }
    }

    [Fact]
    public async Task バックスラッシュと_u_が並ぶ本文を_エスケープと取り違えない()
    {
        const string Text = @"C:\users\u3000\\ud83d";

        var line = (await SendAsync([Text], static (json, text) => json.WriteString("text", text)))
            .ShouldHaveSingleItem();

        TextOf(line).ShouldBe(Text);
    }

    [Fact]
    public async Task 片方だけのサロゲートは_置換文字として送信する()
    {
        var broken = "a" + (char)0xD83D + "b" + (char)0xDE00;

        var line = (await SendAsync([broken], static (json, text) => json.WriteString("text", text)))
            .ShouldHaveSingleItem();

        line.ShouldNotContain(@"\u");
        TextOf(line).ShouldBe("a" + (char)0xFFFD + "b" + (char)0xFFFD);
    }

    [Fact]
    public async Task 引用符とバックスラッシュの_Unicode_エスケープは_2_文字のエスケープにする()
    {
        // A caller can write JSON of its own. Decoding these two to plain characters would break it.
        const string Raw = """
            "\u0022\u005C\u005c\u0041\uD83D\uDE00\uD83D"
            """;

        var line = (await SendAsync([Raw], static (json, text) =>
        {
            json.WritePropertyName("text");
            json.WriteRawValue(text);
        })).ShouldHaveSingleItem();

        line.ShouldNotContain(@"\u");
        TextOf(line).ShouldBe("\"\\\\A" + char.ConvertFromUtf32(0x1F600) + (char)0xFFFD);
    }

    /// <summary>Sends one event for each text and returns the JSON of each event.</summary>
    private static async Task<List<string>> SendAsync(
        IReadOnlyList<string> texts,
        Action<Utf8JsonWriter, string> write)
    {
        var context = new DefaultHttpContext();
        var body = new MemoryStream();
        context.Response.Body = body;

        await using (var sse = await EnvelopeSse.StartAsync(
            context.Response,
            TimeSpan.FromMinutes(1),
            TestContext.Current.CancellationToken))
        {
            foreach (var text in texts)
            {
                sse.SendEvent("conversation.text", json => write(json, text));
            }

            await sse.CompleteAsync();
        }

        return
        [
            .. SseWire.Parse(Encoding.UTF8.GetString(body.ToArray()))
                .Select(record => record.Json.ShouldNotBeNull()),
        ];
    }

    private static string? TextOf(string line)
    {
        using var json = JsonDocument.Parse(line);

        return json.RootElement.GetProperty("payload").GetProperty("text").GetString();
    }

    /// <summary>Replaces control characters that have no two-character escape with a space.</summary>
    private static string WithoutLongControls(string text) => string.Concat(text.Select(
        character => character < ' ' && !"\b\t\n\f\r".Contains(character) ? ' ' : character));
}
