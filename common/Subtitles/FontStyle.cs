namespace StorybrewCommon.Subtitles
{
    /// <summary>
    /// Same names and values as System.Drawing.FontStyle, which projects and font caches saved.
    /// </summary>
    [Flags]
    public enum FontStyle
    {
        Regular = 0,
        Bold = 1,
        Italic = 2,
        Underline = 4,
        Strikeout = 8,
    }

    /// <summary>
    /// How a gradient repeats past its size.
    /// Same names and values as System.Drawing.Drawing2D.WrapMode.
    /// </summary>
    public enum WrapMode
    {
        Tile = 0,
        TileFlipX = 1,
        TileFlipY = 2,
        TileFlipXY = 3,
        Clamp = 4,
    }
}
