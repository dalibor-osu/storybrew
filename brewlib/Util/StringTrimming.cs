namespace BrewLib.Util
{
    /// <summary>
    /// How text that doesn't fit is trimmed.
    /// Same names and values as System.Drawing.StringTrimming, which skins refer to by name.
    /// </summary>
    public enum StringTrimming
    {
        None = 0,
        Character = 1,
        Word = 2,
        EllipsisCharacter = 3,
        EllipsisWord = 4,
        EllipsisPath = 5,
    }
}
