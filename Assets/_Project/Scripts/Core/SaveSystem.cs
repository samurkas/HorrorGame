using UnityEngine;

/// <summary>
/// Save state = which night the player is on plus the story flags. NightManager already writes the
/// night index when a night is completed (auto-save at the start of the next night); this class is the
/// menu-facing view of it.
/// </summary>
public static class SaveSystem
{
    public const string MenuScene = "MainMenu";
    public const string GameScene = "House_Blockout";
    public const string NightIndexKey = "zemheri_night_index";

    public static int NightIndex => PlayerPrefs.GetInt(NightIndexKey, 0);

    public static bool HasSave => NightIndex > 0 || GameFlags.Any();

    /// <summary>Story night number (1, 3, 7, 11, 12) for the saved index.</summary>
    public static int NightNumber()
    {
        int[] numbers = { 1, 3, 7, 11, 12 };
        return numbers[Mathf.Clamp(NightIndex, 0, numbers.Length - 1)];
    }

    public static void NewGame()
    {
        PlayerPrefs.DeleteKey(NightIndexKey);
        GameFlags.ResetAll();
        PlayerPrefs.Save();
    }
}
