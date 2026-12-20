/// <summary>
/// Player-facing names of the five acts (the story's nights 1, 3, 7, 11 and 12; Docs/Lore/Zemheri_Hikaye.md)
/// and the one-line mood shown on the chapter banner when an act begins.
/// </summary>
public static class ActInfo
{
    public const int FirstAct = 1;
    public const int LastAct = 5;

    /// <summary>Localization key of the act's short name, e.g. "Taraklar".</summary>
    public static string NameKey(int act) => "#act." + Clamp(act) + ".name";

    /// <summary>Localization key of the act's opening line.</summary>
    public static string LineKey(int act) => "#act." + Clamp(act) + ".line";

    private static int Clamp(int act) => act < FirstAct ? FirstAct : (act > LastAct ? LastAct : act);
}
