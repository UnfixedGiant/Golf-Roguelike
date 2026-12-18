using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Progress kept between runs, saved as JSON in Application.persistentDataPath/save.json.
/// Every finished (or abandoned / knocked-out) run banks its gold here; the clubhouse shop
/// spends it.
/// </summary>
public static class SaveData
{
    private const string FileName = "save.json";

    [Serializable]
    private class Data
    {
        public int version = 1;
        public int gold;
        public int runsPlayed;
    }

    private static Data data;

    public static event Action<int> OnGoldChanged;

    public static int Gold => Current.gold;
    public static int RunsPlayed => Current.runsPlayed;

    private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

    private static Data Current
    {
        get
        {
            if (data == null)
            {
                data = Load();
            }

            return data;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        data = null;
        OnGoldChanged = null;
    }

    /// <summary>A run ended: add its gold to the bank and count it.</summary>
    public static void BankRun(int gold)
    {
        Current.gold += Mathf.Max(0, gold);
        Current.runsPlayed++;
        Save();
        OnGoldChanged?.Invoke(Current.gold);
    }

    /// <summary>Spend banked gold (the shop). False, and nothing spent, if there isn't enough.</summary>
    public static bool TrySpend(int amount)
    {
        if (amount < 0 || Current.gold < amount)
        {
            return false;
        }

        Current.gold -= amount;
        Save();
        OnGoldChanged?.Invoke(Current.gold);
        return true;
    }

    private static Data Load()
    {
        string path = FilePath;
        if (!File.Exists(path))
        {
            return new Data();
        }

        try
        {
            Data loaded = JsonUtility.FromJson<Data>(File.ReadAllText(path));
            if (loaded != null)
            {
                return loaded;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"SaveData: could not read {path} ({e.Message}). Starting fresh; the old file is kept as {FileName}.bak.");
        }

        // Unreadable: keep a copy so a bad save never silently wipes progress.
        try
        {
            File.Copy(path, path + ".bak", true);
        }
        catch (Exception)
        {
            // best effort
        }

        return new Data();
    }

    private static void Save()
    {
        string path = FilePath;
        string temp = path + ".tmp";
        try
        {
            // Write to a temp file first so a crash mid-write can't corrupt the save.
            File.WriteAllText(temp, JsonUtility.ToJson(Current, true));
            File.Copy(temp, path, true);
            File.Delete(temp);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"SaveData: could not write {path} ({e.Message}).");
        }
    }
}
