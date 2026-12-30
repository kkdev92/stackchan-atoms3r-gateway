using Kkdev92.StackChan.Gateway.Runtime.Text;
using Shouldly;
using Xunit;

namespace Kkdev92.StackChan.Gateway.Runtime.Tests;

/// <summary>Verifies where text is split into sentences.</summary>
public sealed class SentenceAssemblerTests
{
    [Fact]
    public void 句点で文を区切る()
    {
        Split("一つ目です。二つ目です。残り").ShouldBe(["一つ目です。", "二つ目です。", "残り"]);
    }

    [Fact]
    public void 句点がないまま長くなったら_読点で区切る()
    {
        var first = new string('あ', 30) + "、";
        var second = new string('い', 40);

        Split(first + second).ShouldBe([first, second]);
    }

    [Fact]
    public void 句点も読点もなければ_60_文字で区切る()
    {
        Split(new string('あ', 130)).ShouldBe(
            [new string('あ', 60), new string('あ', 60), new string('あ', 10)]);
    }

    [Theory]
    [InlineData(57)]
    [InlineData(58)]
    [InlineData(59)]
    [InlineData(60)]
    public void 長さで区切るときも_サロゲートペアを分けない(int before)
    {
        var text = new string('あ', before) + "😀😀" + new string('い', 20);

        var sentences = Split(text);

        string.Concat(sentences).ShouldBe(text);

        foreach (var sentence in sentences)
        {
            char.IsLowSurrogate(sentence[0]).ShouldBeFalse(sentence);
            char.IsHighSurrogate(sentence[^1]).ShouldBeFalse(sentence);
        }
    }

    [Theory]
    [InlineData(52)]
    [InlineData(56)]
    [InlineData(59)]
    [InlineData(60)]
    public void 長さで区切るときも_表情のマーカーを分けない(int before)
    {
        // Half a marker would be spoken as words, and the text after it would lose its expression.
        var first = new string('あ', before);
        var second = "[sleepy]" + new string('い', 20);

        Split(first + second).ShouldBe([first, second]);

        // The rest of the marker can arrive after the limit is reached.
        foreach (var size in (int[])[1, 2, 3, 5, 8, 13])
        {
            Split([.. (first + second).Chunk(size).Select(chunk => new string(chunk))])
                .ShouldBe([first, second], $"分割幅 {size} でマーカーが分かれました。");
        }
    }

    [Fact]
    public void マーカーではない角括弧は_長さで区切る位置を変えない()
    {
        var text = new string('あ', 57) + "[メモ]" + new string('い', 20);

        Split(text)[0].ShouldBe(text[..60]);
    }

    private static List<string> Split(params string[] fragments)
    {
        var assembler = new SentenceAssembler();
        var sentences = new List<string>();

        foreach (var fragment in fragments)
        {
            sentences.AddRange(assembler.Push(fragment));
        }

        if (assembler.Flush() is { } last)
        {
            sentences.Add(last);
        }

        return sentences;
    }
}
