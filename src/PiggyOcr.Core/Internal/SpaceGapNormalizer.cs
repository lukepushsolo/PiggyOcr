using System.Text;

namespace PiggyOcr.Core.Internal;

/// <summary>
/// The recognizer often drops the space between a CJK run and Latin / digits
/// ("方向分类 180 度" becomes "方向分类180度"). CTC blanks alone cannot tell a
/// word gap from the normal pitch between CJK glyphs, so the decision is made
/// on the crop pixels: insert a space when the longest empty-column run between
/// two tokens is at least <c>ratio * crop height</c>.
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
        float ratio)
    {
        if (spans.Count < 2 || timeSteps <= 0 || contentWidth <= 0 || tensorWidth <= 0
            || crop.Width <= 0 || crop.Height <= 0 || ratio <= 0)
            return text;

        int spanTextLength = 0;
        foreach (CtcSpan span in spans) spanTextLength += span.Text.Length;
        if (spanTextLength != text.Length) return text;

        bool[] empty = EmptyColumns(crop);
        double scale = (double)tensorWidth / timeSteps / contentWidth;
        float minGap = ratio * crop.Height;

        StringBuilder? sb = null;
        int consumed = 0;
        int textPos = spans[0].Text.Length;

        for (int k = 1; k < spans.Count; textPos += spans[k].Text.Length, k++)
        {
            string prev = spans[k - 1].Text;
            string cur = spans[k].Text;
            if (IsSpace(prev) || IsSpace(cur) || IsPunctuation(prev) || IsPunctuation(cur))
                continue;
            if (!IsCjkLatinBoundary(prev, cur))
                continue;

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

            sb ??= new StringBuilder(text.Length + 8);
            sb.Append(text, consumed, textPos - consumed).Append(' ');
            consumed = textPos;
        }

        if (sb is null || textPos != text.Length) return text;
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

    // Only restore the CJK <> Latin/digit boundary; a lower threshold would
    // otherwise split letter spacing inside English words and CJK runs.
    private static bool IsCjkLatinBoundary(string first, string second) =>
        (IsCjk(first) && IsLatinOrDigit(second)) || (IsLatinOrDigit(first) && IsCjk(second));

    private static bool IsCjk(string value) =>
        value.Length > 0 && IsCjk(value[0]);

    private static bool IsLatinOrDigit(string value) =>
        value.Length > 0 && char.IsAsciiLetterOrDigit(value[0]);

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
