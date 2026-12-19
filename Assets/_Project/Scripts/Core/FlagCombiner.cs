using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>When every flag in Required is set, the Result flag is set (e.g. four photo pieces make a whole photograph).</summary>
[Serializable]
public class FlagRule
{
    public string[] Required;
    public string Result;
}

/// <summary>Data-driven "collect them all" puzzles. Polls twice a second; no per-frame cost.</summary>
public class FlagCombiner : MonoBehaviour
{
    [SerializeField] private List<FlagRule> _rules = new List<FlagRule>();
    private float _timer;

    private static readonly string[] AllCardFlags =
    {
        "card_husrev", "card_zemheri", "card_stove", "card_anne", "card_comb", "card_lamp",
        "card_gulsum", "card_karakoncolos", "card_key", "card_kuymak", "card_threshold", "card_yusuf",
        "card_muhtar", "card_name", "card_fire", "card_storm", "card_imam", "card_mimic",
        "card_tarakci", "card_doctor", "card_chest", "card_clock", "card_photo", "card_tape"
    };

    private static readonly string[] MysteryFlags =
    {
        "chest_open", "clock_solved", "photo_complete", "tapes_played"
    };

    private static readonly string[] SealedMysteryFlags =
    {
        "mirror_cache_open", "pantry_box_open", "cellar_box_open"
    };

    private void Update()
    {
        _timer -= Time.unscaledDeltaTime;
        if (_timer > 0f) return;
        _timer = 0.5f;
        for (int i = 0; i < _rules.Count; i++)
        {
            FlagRule r = _rules[i];
            if (r == null || string.IsNullOrEmpty(r.Result) || r.Required == null || r.Required.Length == 0) continue;
            if (GameFlags.Has(r.Result)) continue;
            bool all = true;
            for (int k = 0; k < r.Required.Length && all; k++) all = GameFlags.Has(r.Required[k]);
            if (all) GameFlags.Set(r.Result);
        }

        if (!GameFlags.Has("mystery_mastered") && HasAll(MysteryFlags))
            GameFlags.Set("mystery_mastered");

        if (!GameFlags.Has("sealed_truth_found") && HasAll(SealedMysteryFlags))
            GameFlags.Set("sealed_truth_found");

        if (!GameFlags.Has("all_cards_collected") && HasAll(AllCardFlags))
        {
            GameFlags.Set("all_cards_collected");
            SteamService.Unlock("ALL_CARDS");
        }
    }

    public static bool HasAll(string[] flags)
    {
        if (flags == null || flags.Length == 0) return false;
        for (int i = 0; i < flags.Length; i++)
            if (!GameFlags.Has(flags[i])) return false;
        return true;
    }

    public static int CountCollectedCards()
    {
        int count = 0;
        for (int i = 0; i < AllCardFlags.Length; i++)
            if (GameFlags.Has(AllCardFlags[i])) count++;
        return count;
    }
}
