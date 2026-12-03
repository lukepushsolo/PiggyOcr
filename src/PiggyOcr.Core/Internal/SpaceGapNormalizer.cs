using System.Text;

namespace PiggyOcr.Core.Internal;

/// <summary>
/// The recognizer often drops spaces between CJK and Latin/digits, and between
/// Latin words ("方向分类 180 度" becomes "方向分类180度"). CTC blanks alone
/// cannot tell a word gap from normal glyph pitch, so the decision is made on
/// the crop pixels: insert a space when the longest empty-column run between
/// two tokens is at least the boundary's ratio times the crop height.
/// </summary>
internal static class SpaceGapNormalizer
{
    private const int EmptyInk = 30;

    public static string Apply(
        string text,
        IReadOnlyList<CtcSpan> spans,
        int timeSteps,
        int contentWidth,
        int tensorWidth,
        ImageBuffer crop,
        float ratio,
        float latinRatio = 0.11f)
    {
        if (spans.Count < 2 || timeSteps <= 0 || contentWidth <= 0 || tensorWidth <= 0
            || crop.Width <= 0 || crop.Height <= 0 || ratio <= 0 || latinRatio <= 0)
            return text;

        int spanTextLength = 0;
        foreach (CtcSpan span in spans) spanTextLength += span.Text.Length;
        if (spanTextLength != text.Length) return text;

        bool[] empty = EmptyColumns(crop);
        double scale = (double)tensorWidth / timeSteps / contentWidth;

        List<int>? cuts = null;
        List<int>? latinCuts = null;
        int textPos = spans[0].Text.Length;

        for (int k = 1; k < spans.Count; textPos += spans[k].Text.Length, k++)
        {
            string prev = spans[k - 1].Text;
            string cur = spans[k].Text;
            if (IsSpace(prev) || IsSpace(cur) || IsPunctuation(cur))
                continue;
            if (IsPunctuation(prev) && !IsTrailingPunctuation(prev))
                continue;
            // An ASCII ! ? : in Chinese prose is normalized to full width later;
            // inserting here would leave a space before that full-width mark.
            if (IsAsciiSentencePunctuation(prev) && k >= 2 && IsCjk(spans[k - 2].Text))
                continue;
            // The same applies to closing CJK quotes and apostrophes.
            if (prev.Length > 0 && prev[0] is '’' or '”' && k >= 2 && IsCjk(spans[k - 2].Text))
                continue;

            bool cjkLatin = IsCjkLatinBoundary(prev, cur);
            bool latin = IsLatinBoundary(prev, cur)
                || (IsTrailingPunctuation(prev) && IsLatinOrDigit(cur));
            // Gaps inside a digit run are never spaces: "100" and "2026-11-12"
            // otherwise split at wide digit-to-digit gaps.
            if (IsDigit(prev) && IsDigit(cur))
                continue;
            if (!cjkLatin && !latin)
                continue;

            float minGap = (cjkLatin ? ratio : latinRatio) * crop.Height;
            int b = Column(spans[k - 1], scale, crop.Width);
            int a = Column(spans[k], scale, crop.Width);
            if (a <= b) continue;

            int run = 0, best = 0;
            for (int x = b; x < a && x < empty.Length; x++)
            {
                if (empty[x])
                {
                    if (++run > best) best = run;
                }
                else
                {
                    run = 0;
                }
            }

            if (best < minGap) continue;

            if (cjkLatin || IsTrailingPunctuation(prev))
            {
                (cuts ??= new List<int>()).Add(textPos);
            }
            else
            {
                (latinCuts ??= new List<int>()).Add(textPos);
            }
        }

        if (textPos != text.Length) return text;

        // Isolated wide gaps between letters are usually kerning inside a word
        // ("Di rectML"), so only trust letter-to-letter gaps when the line has
        // several of them. CJK and punctuation boundaries are unambiguous.
        if (latinCuts is { Count: >= 3 })
        {
            cuts ??= new List<int>();
            cuts.AddRange(latinCuts);
            cuts.Sort();
        }

        if (cuts is null) return text;

        var sb = new StringBuilder(text.Length + cuts.Count);
        int consumed = 0;
        foreach (int cut in cuts)
        {
            sb.Append(text, consumed, cut - consumed).Append(' ');
            consumed = cut;
        }
        return sb.Append(text, consumed, text.Length - consumed).ToString();
    }

    private static int Column(CtcSpan span, double scale, int cropWidth)
    {
        double value = span.TimeStep * scale;
        value = Math.Min(1.0, Math.Max(0.0, value));
        return (int)(value * cropWidth);
    }

    private static bool[] EmptyColumns(ImageBuffer crop)
    {
        int width = crop.Width;
        int height = crop.Height;
        Span<int> histogram = stackalloc int[766];
        histogram.Clear();
        var lo = new int[width];
        var hi = new int[width];
        Array.Fill(lo, int.MaxValue);

        int stride = crop.Stride;
        byte[] pixels = crop.Bgra;
        for (int y = 0; y < height; y++)
        {
            int row = y * stride;
            for (int x = 0; x < width; x++)
            {
                int p = row + x * 4;
                int gray = pixels[p] + pixels[p + 1] + pixels[p + 2];
                histogram[gray]++;
                if (gray < lo[x]) lo[x] = gray;
                if (gray > hi[x]) hi[x] = gray;
            }
        }

        long half = ((long)width * height + 1) / 2;
        long acc = 0;
        int background = 384;
        for (int v = 0; v < histogram.Length; v++)
        {
            acc += histogram[v];
            if (acc >= half)
            {
                background = v;
                break;
            }
        }

        const int limit = EmptyInk * 3;
        var empty = new bool[width];
        for (int x = 0; x < width; x++)
            empty[x] = hi[x] - background <= limit && background - lo[x] <= limit;
        return empty;
    }

    private static bool IsSpace(string value) => value.Length > 0 && value.Trim().Length == 0;

    private static bool IsPunctuation(string value)
    {
        if (value.Length == 0) return false;
        char c = value[0];
        return IsCjkPunctuation(value) || char.IsPunctuation(c) || char.IsSymbol(c);
    }

    private static bool IsCjkLatinBoundary(string first, string second) =>
        (IsCjk(first) && IsLatinOrDigit(second)) || (IsLatinOrDigit(first) && IsCjk(second));

    private static bool IsLatinBoundary(string first, string second) =>
        IsLatinOrDigit(first) && IsLatinOrDigit(second);

    private static bool IsAsciiSentencePunctuation(string value) =>
        value.Length > 0 && value[0] is ':' or ';' or ',' or '.' or '!' or '?';

    // Punctuation that ends the preceding word, so a following word gap is real.
    // Opening marks are excluded: a gap after "(" is layout, not a word gap.
    private static bool IsTrailingPunctuation(string value) =>
        value.Length > 0 && (IsAsciiSentencePunctuation(value)
            || value[0] is '\'' or '’' or '”' or ')' or ']' or '}' or '%');

    private static bool IsCjk(string value) =>
        value.Length > 0 && IsCjk(value[0]);

    private static bool IsLatinOrDigit(string value) =>
        value.Length > 0 && char.IsAsciiLetterOrDigit(value[0]);

    private static bool IsDigit(string value) =>
        value.Length > 0 && char.IsAsciiDigit(value[0]);

    private static bool IsCjk(char c) =>
        c is >= '㐀' and <= '䶿'
            or >= '一' and <= '鿿'
            or >= '豈' and <= '﫿'
            or >= '＀' and <= '￯'
            or >= '　' and <= '〿';

    private static bool IsCjkPunctuation(string value)
    {
        if (value.Length == 0) return false;
        int cp = value[0];
        return cp is >= 0x3000 and <= 0x303F
            or >= 0xFF01 and <= 0xFF0F
            or >= 0xFF1A and <= 0xFF20
            or >= 0xFF3B and <= 0xFF40
            or >= 0xFF5B and <= 0xFF65
            or 0x2018 or 0x2019 or 0x201C or 0x201D or 0x2014 or 0x2026 or 0x00B7;
    }
}
