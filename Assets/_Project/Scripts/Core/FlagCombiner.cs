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

    private void Update()
    {
        _timer -= Time.unscaledDeltaTime;
        if (_timer > 0f) return;
        _timer = 0.5f;
        for (int i = 0; i < _rules.Count; i++)
        {
            FlagRule r = _rules[i];
            if (GameFlags.Has(r.Result)) continue;
            bool all = true;
            for (int k = 0; k < r.Required.Length && all; k++) all = GameFlags.Has(r.Required[k]);
            if (all) GameFlags.Set(r.Result);
        }
    }
}
