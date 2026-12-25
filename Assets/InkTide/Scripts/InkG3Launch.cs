using System;
using UnityEngine;

/// <summary>Command-line launch for G3 Play, Perf and pair comparison.</summary>
public static class InkG3Launch
{
    public static string[] GetLaunchArgs()
    {
        return InkG2Launch.GetLaunchArgs();
    }

    public static bool TryGetPair(out int pairIndex, out bool prepared, out bool bonus)
    {
        pairIndex = 0;
        prepared = true;
        bonus = false;
        bool found = false;
        string[] args = GetLaunchArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-inkG3Pair")
            {
                found = true;
                if (i + 1 < args.Length && int.TryParse(args[i + 1], out int parsed))
                {
                    pairIndex = Mathf.Max(0, parsed);
                }
            }
            else if (args[i] == "-inkG3Branch" && i + 1 < args.Length)
            {
                prepared = args[i + 1] != "direct";
            }
            else if (args[i] == "-inkG3Bonus" && i + 1 < args.Length)
            {
                bonus = args[i + 1] != "0";
            }
        }

        return found;
    }
}
