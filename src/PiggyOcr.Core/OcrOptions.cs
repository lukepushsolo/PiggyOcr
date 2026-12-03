namespace PiggyOcr.Core;

public sealed class OcrOptions
{
    /// <summary>Fix full-width punctuation pairs in Chinese prose; code-like text is left untouched.</summary>
    public bool NormalizePunctuation { get; set; } = true;

    /// <summary>
    /// Insert a space when the widest empty column run between a CJK and a Latin/digit
    /// token is at least this fraction of the line height. 0 disables it. The upstream
    /// 0.3 default is too conservative for this recognizer's 48px line height.
    /// </summary>
    public float SpaceGapRatio { get; set; } = 0.1f;

    /// <summary>
    /// Word-gap threshold for Latin-to-Latin boundaries. At 48px line height 0.3
    /// misses real spaces; 0.11 still clears letter pitch. Digit runs are never split.
    /// </summary>
    public float LatinSpaceGapRatio { get; set; } = 0.11f;

    /// <summary>
    /// Detection always runs on one fixed canvas (letterboxed). DirectML recompiles its graph
    /// per input shape, so a variable-size det input costs ~300ms on every first capture.
    /// </summary>
    public int DetCanvasWidth { get; set; } = 1920;
    public int DetCanvasHeight { get; set; } = 1088;
    public float DetMaxUpscale { get; set; } = 4f;
    public float DetThreshold { get; set; } = 0.3f;
    public float BoxThreshold { get; set; } = 0.5f;
    public float UnclipRatio { get; set; } = 1.6f;
    public int MinBoxSize { get; set; } = 3;

    public int RecHeight { get; set; } = 48;
    public int RecMaxWidth { get; set; } = 2048;
    public int[] RecWidthBuckets { get; set; } = { 320, 640, 960, 1280, 1600, 2048 };
    public int CropPadding { get; set; } = 4;

    public float[] DetMean { get; set; } = { 0.5f, 0.5f, 0.5f };
    public float[] DetStd { get; set; } = { 0.5f, 0.5f, 0.5f };
    public float[] RecMean { get; set; } = { 0.5f, 0.5f, 0.5f };
    public float[] RecStd { get; set; } = { 0.5f, 0.5f, 0.5f };
}
