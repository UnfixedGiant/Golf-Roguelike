using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Progress kept between runs, saved as JSON in Application.persistentDataPath/save.json.
/// Every finished (or abandoned / knocked-out) run banks its gold here; the clubhouse shop
/// spends it on cosmetics (owned + equipped per slot) and permanent upgrades (a level each).
/// Item ids come from ShopCatalog.
/// </summary>
public static class SaveData
{
    private const string FileName = "save.json";

    [Serializable]
    private class ItemLevel
    {
        public string id;
        public int level;
    }

    [Serializable]
    private class Data
    {
        public int version = 2;
        public int gold;
        public int runsPlayed;
        // Version 2: the pro shop. Older saves load with these empty.
        public List<string> owned = new List<string>();
        public List<ItemLevel> upgrades = new List<ItemLevel>();
        public string ball = "";
        public string hat = "";
        public string trail = "";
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
        OnShopChanged = null;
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

    // ------------------------------------------------------------------ pro shop

    /// <summary>Fired after a cosmetic is equipped or an upgrade bought, so the ball can re-dress.</summary>
    public static event Action OnShopChanged;

    public static bool Owns(string id)
    {
        return !string.IsNullOrEmpty(id) && Current.owned.Contains(id);
    }

    public static int UpgradeLevel(string id)
    {
        foreach (ItemLevel entry in Current.upgrades)
        {
            if (entry.id == id)
            {
                return entry.level;
            }
        }

        return 0;
    }

    /// <summary>The id equipped in a cosmetic slot ("" = the default look).</summary>
    public static string Equipped(ShopCategory slot)
    {
        switch (slot)
        {
            case ShopCategory.Ball: return Current.ball;
            case ShopCategory.Hat: return Current.hat;
            case ShopCategory.Trail: return Current.trail;
            default: return "";
        }
    }

    public static void Equip(ShopCategory slot, string id)
    {
        id = id ?? "";
        switch (slot)
        {
            case ShopCategory.Ball: Current.ball = id; break;
            case ShopCategory.Hat: Current.hat = id; break;
            case ShopCategory.Trail: Current.trail = id; break;
            default: return;
        }

        Save();
        OnShopChanged?.Invoke();
    }

    /// <summary>
    /// Buy a cosmetic (owned from now on) or the next level of an upgrade, in one save.
    /// False, and nothing changes, if there isn't enough gold.
    /// </summary>
    public static bool TryPurchase(string id, int price, bool isUpgrade)
    {
        if (string.IsNullOrEmpty(id) || price < 0 || Current.gold < price)
        {
            return false;
        }

        Current.gold -= price;
        if (isUpgrade)
        {
            ItemLevel entry = Current.upgrades.Find(e => e.id == id);
            if (entry == null)
            {
                entry = new ItemLevel { id = id };
                Current.upgrades.Add(entry);
            }

            entry.level++;
        }
        else if (!Current.owned.Contains(id))
        {
            Current.owned.Add(id);
        }

        Save();
        OnGoldChanged?.Invoke(Current.gold);
        OnShopChanged?.Invoke();
        return true;
    }

    // ------------------------------------------------------------------ file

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
                loaded.owned = loaded.owned ?? new List<string>();
                loaded.upgrades = loaded.upgrades ?? new List<ItemLevel>();
                loaded.ball = loaded.ball ?? "";
                loaded.hat = loaded.hat ?? "";
                loaded.trail = loaded.trail ?? "";
                loaded.version = 2;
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
