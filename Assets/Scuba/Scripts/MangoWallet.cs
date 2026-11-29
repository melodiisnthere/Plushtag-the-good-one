using System;
using UnityEngine;

/// <summary>
/// The mango currency (saved on this device). Everything that gives or takes mangos goes through here.
/// Hook UI or PlayFab syncing to <see cref="Changed"/>.
/// </summary>
public static class MangoWallet
{
    private const string Key = "mangos";

    /// <summary>Raised with the new balance whenever it changes.</summary>
    public static event Action<int> Changed;

    public static int Balance
    {
        get { return PlayerPrefs.GetInt(Key, 0); }
    }

    public static void Add(int amount)
    {
        if (amount == 0) return;
        int value = Mathf.Max(0, Balance + amount);
        PlayerPrefs.SetInt(Key, value);
        PlayerPrefs.Save();
        if (Changed != null) Changed(value);
    }

    public static bool TrySpend(int amount)
    {
        if (amount < 0 || Balance < amount) return false;
        Add(-amount);
        return true;
    }
}
