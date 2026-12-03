using PiggyOcr.Core;
using PiggyOcr.Core.Internal;
using Xunit;

namespace PiggyOcr.Core.Tests;

public class SpaceGapNormalizerTests
{
    [Fact]
    public void Inserts_space_for_a_wide_empty_column_run()
    {
        var crop = MakeCrop(100, 20, (10, 20), (40, 50));

        string actual = SpaceGapNormalizer.Apply(
            "中A",
            new[] { new CtcSpan("中", 10), new CtcSpan("A", 40) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.3f);

        Assert.Equal("中 A", actual);
    }

    [Fact]
    public void Does_not_insert_for_a_narrow_gap()
    {
        var crop = MakeCrop(100, 20, (10, 20), (24, 34));

        string actual = SpaceGapNormalizer.Apply(
            "中A",
            new[] { new CtcSpan("中", 10), new CtcSpan("A", 24) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.3f);

        Assert.Equal("中A", actual);
    }

    [Fact]
    public void Does_not_insert_next_to_an_existing_space()
    {
        var crop = MakeCrop(100, 20, (10, 20), (40, 50));

        string actual = SpaceGapNormalizer.Apply(
            "中 A",
            new[] { new CtcSpan("中", 10), new CtcSpan(" ", 20), new CtcSpan("A", 40) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.3f);

        Assert.Equal("中 A", actual);
    }

    [Fact]
    public void Does_not_insert_next_to_cjk_punctuation()
    {
        var crop = MakeCrop(100, 20, (10, 20), (40, 50));

        string actual = SpaceGapNormalizer.Apply(
            "中，A",
            new[] { new CtcSpan("中", 10), new CtcSpan("，", 20), new CtcSpan("A", 40) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.3f);

        Assert.Equal("中，A", actual);
    }

    [Fact]
    public void Does_not_insert_next_to_ascii_punctuation()
    {
        var crop = MakeCrop(100, 20, (10, 20), (40, 50));

        string actual = SpaceGapNormalizer.Apply(
            "中(A",
            new[] { new CtcSpan("中", 10), new CtcSpan("(", 20), new CtcSpan("A", 40) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.3f);

        Assert.Equal("中(A", actual);
    }

    [Fact]
    public void Inserts_space_between_latin_words_for_wide_gaps()
    {
        var crop = MakeCrop(100, 20, (10, 20), (30, 40), (50, 60), (70, 80));

        string actual = SpaceGapNormalizer.Apply(
            "ABCD",
            new[]
            {
                new CtcSpan("A", 10), new CtcSpan("B", 30),
                new CtcSpan("C", 50), new CtcSpan("D", 70),
            },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.3f,
            latinRatio: 0.2f);

        Assert.Equal("A B C D", actual);
    }

    [Fact]
    public void Does_not_apply_an_isolated_latin_gap()
    {
        var crop = MakeCrop(100, 20, (10, 20), (40, 50));

        string actual = SpaceGapNormalizer.Apply(
            "AB",
            new[] { new CtcSpan("A", 10), new CtcSpan("B", 40) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.3f,
            latinRatio: 0.2f);

        Assert.Equal("AB", actual);
    }

    [Fact]
    public void Does_not_insert_between_latin_letters_for_a_narrow_gap()
    {
        var crop = MakeCrop(100, 20, (10, 20), (22, 32));

        string actual = SpaceGapNormalizer.Apply(
            "AB",
            new[] { new CtcSpan("A", 10), new CtcSpan("B", 22) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.3f,
            latinRatio: 0.2f);

        Assert.Equal("AB", actual);
    }

    [Fact]
    public void Inserts_latin_word_gap_near_the_default_threshold()
    {
        // Each gap is 4 empty columns in a 35px crop: 0.114, just above the
        // 0.11 default. Three gaps keep the letter-boundary guard satisfied.
        var crop = MakeCrop(120, 35, (10, 30), (34, 54), (58, 78), (82, 102));

        string actual = SpaceGapNormalizer.Apply(
            "ABCD",
            new[]
            {
                new CtcSpan("A", 10), new CtcSpan("B", 34),
                new CtcSpan("C", 58), new CtcSpan("D", 82),
            },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.11f,
            latinRatio: 0.11f);

        Assert.Equal("A B C D", actual);
    }

    [Fact]
    public void Does_not_split_a_digit_run()
    {
        var crop = MakeCrop(100, 20, (10, 20), (40, 50));

        string actual = SpaceGapNormalizer.Apply(
            "10",
            new[] { new CtcSpan("1", 10), new CtcSpan("0", 40) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.11f,
            latinRatio: 0.11f);

        Assert.Equal("10", actual);
    }

    [Fact]
    public void Inserts_after_an_apostrophe()
    {
        var crop = MakeCrop(100, 20, (10, 20), (20, 30), (40, 50));

        string actual = SpaceGapNormalizer.Apply(
            "A'B",
            new[] { new CtcSpan("A", 10), new CtcSpan("'", 20), new CtcSpan("B", 40) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.11f,
            latinRatio: 0.11f);

        Assert.Equal("A' B", actual);
    }

    [Fact]
    public void Inserts_after_a_percent_sign()
    {
        var crop = MakeCrop(100, 20, (10, 20), (20, 30), (40, 50));

        string actual = SpaceGapNormalizer.Apply(
            "A%B",
            new[] { new CtcSpan("A", 10), new CtcSpan("%", 20), new CtcSpan("B", 40) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.11f,
            latinRatio: 0.11f);

        Assert.Equal("A% B", actual);
    }

    [Fact]
    public void Inserts_after_ascii_sentence_punctuation()
    {
        var crop = MakeCrop(100, 20, (10, 20), (40, 50));

        string actual = SpaceGapNormalizer.Apply(
            "A:B",
            new[] { new CtcSpan("A", 10), new CtcSpan(":", 20), new CtcSpan("B", 40) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.3f,
            latinRatio: 0.2f);

        Assert.Equal("A: B", actual);
    }

    [Fact]
    public void Does_not_insert_after_chinese_sentence_punctuation()
    {
        var crop = MakeCrop(100, 20, (10, 20), (40, 50));

        string actual = SpaceGapNormalizer.Apply(
            "界!1",
            new[] { new CtcSpan("界", 10), new CtcSpan("!", 20), new CtcSpan("1", 40) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.3f,
            latinRatio: 0.2f);

        Assert.Equal("界!1", actual);
    }

    [Fact]
    public void Does_not_insert_after_an_opening_paren()
    {
        var crop = MakeCrop(100, 20, (10, 20), (40, 50));

        string actual = SpaceGapNormalizer.Apply(
            "A(B",
            new[] { new CtcSpan("A", 10), new CtcSpan("(", 20), new CtcSpan("B", 40) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.3f,
            latinRatio: 0.2f);

        Assert.Equal("A(B", actual);
    }

    [Fact]
    public void Does_not_insert_between_two_cjk_tokens()
    {
        var crop = MakeCrop(100, 20, (10, 20), (40, 50));

        string actual = SpaceGapNormalizer.Apply(
            "中文",
            new[] { new CtcSpan("中", 10), new CtcSpan("文", 40) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.3f);

        Assert.Equal("中文", actual);
    }

    [Fact]
    public void Inserts_between_latin_and_cjk()
    {
        var crop = MakeCrop(100, 20, (10, 20), (40, 50));

        string actual = SpaceGapNormalizer.Apply(
            "A中",
            new[] { new CtcSpan("A", 10), new CtcSpan("中", 40) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.3f);

        Assert.Equal("A 中", actual);
    }

    [Fact]
    public void Maps_time_steps_through_content_and_tensor_width()
    {
        // scale = tensor / steps / content = 100 / 50 / 50 = 0.04
        // starts 10 and 20 -> crop columns 40 and 80.
        var crop = MakeCrop(100, 20, (40, 50), (80, 90));

        string actual = SpaceGapNormalizer.Apply(
            "中A",
            new[] { new CtcSpan("中", 10), new CtcSpan("A", 20) },
            timeSteps: 50,
            contentWidth: 50,
            tensorWidth: 100,
            crop,
            ratio: 0.3f);

        Assert.Equal("中 A", actual);
    }

    [Fact]
    public void Detects_empty_columns_on_a_dark_background()
    {
        var crop = MakeCrop(100, 20, true, (10, 20), (40, 50));

        string actual = SpaceGapNormalizer.Apply(
            "中A",
            new[] { new CtcSpan("中", 10), new CtcSpan("A", 40) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0.3f);

        Assert.Equal("中 A", actual);
    }

    [Fact]
    public void Returns_unchanged_when_ratio_is_zero()
    {
        var crop = MakeCrop(100, 20, (10, 20), (40, 50));

        string actual = SpaceGapNormalizer.Apply(
            "中A",
            new[] { new CtcSpan("中", 10), new CtcSpan("A", 40) },
            timeSteps: 100,
            contentWidth: 100,
            tensorWidth: 100,
            crop,
            ratio: 0f);

        Assert.Equal("中A", actual);
    }

    private static ImageBuffer MakeCrop(int width, int height, params (int Start, int End)[] inkColumns) =>
        MakeCrop(width, height, false, inkColumns);

    private static ImageBuffer MakeCrop(
        int width, int height, bool dark, params (int Start, int End)[] inkColumns)
    {
        var image = new ImageBuffer(width, height);
        byte background = dark ? (byte)0 : (byte)255;
        for (int i = 0; i < image.Bgra.Length; i += 4)
        {
            image.Bgra[i] = background;
            image.Bgra[i + 1] = background;
            image.Bgra[i + 2] = background;
            image.Bgra[i + 3] = 255;
        }

        byte ink = dark ? (byte)255 : (byte)0;
        foreach ((int start, int end) in inkColumns)
        {
            for (int y = 0; y < height; y++)
            {
                for (int x = start; x < end; x++)
                {
                    int i = (y * width + x) * 4;
                    image.Bgra[i] = ink;
                    image.Bgra[i + 1] = ink;
                    image.Bgra[i + 2] = ink;
                }
            }
        }

        return image;
    }
}
