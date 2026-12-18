using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Every blessing in the game: the AbilityDefinition assets under Resources/Blessings.
/// </summary>
public static class AbilityLibrary
{
    public const string ResourcesFolder = "Blessings";

    private static AbilityDefinition[] all;

    public static IReadOnlyList<AbilityDefinition> All
    {
        get
        {
            if (all == null)
            {
                all = Resources.LoadAll<AbilityDefinition>(ResourcesFolder);
                System.Array.Sort(all, (a, b) => string.CompareOrdinal(a.name, b.name));
                if (all.Length == 0)
                {
                    Debug.LogWarning($"AbilityLibrary: no AbilityDefinition assets in Resources/{ResourcesFolder}.");
                }
            }

            return all;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        all = null;
    }
}
