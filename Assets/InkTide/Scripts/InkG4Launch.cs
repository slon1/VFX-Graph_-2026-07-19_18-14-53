using UnityEngine;

/// <summary>Command-line launch for G4 Play and diagnostic probe windows.</summary>
public static class InkG4Launch
{
#if UNITY_EDITOR
    private const string EditorProbeSessionKey = "InkG4.EditorProbeQueued";

    /// <summary>Same flags as a process launch; consumed on the next Play Mode enter (Editor only).</summary>
    public static void QueueEditorProbeLaunch(params string[] args)
    {
        if (!TryParseProbeArgs(args, out bool mixed, out string upgrade, out bool left, out int seed, out bool loop, out bool found) || !found)
        {
            throw new System.ArgumentException("Probe launch args must include -inkG4Probe.");
        }

        UnityEditor.SessionState.SetString(
            EditorProbeSessionKey,
            (mixed ? 1 : 0) + "|" + upgrade + "|" + (left ? 1 : 0) + "|" + seed + "|" + (loop ? 1 : 0));
    }

    private static bool TryConsumeEditorProbeSession(
        out bool mixed,
        out string upgrade,
        out bool left,
        out int seed,
        out bool loop)
    {
        mixed = false;
        upgrade = "none";
        left = true;
        seed = 1;
        loop = true;
        string payload = UnityEditor.SessionState.GetString(EditorProbeSessionKey, string.Empty);
        if (string.IsNullOrEmpty(payload))
        {
            return false;
        }

        UnityEditor.SessionState.EraseString(EditorProbeSessionKey);
        string[] parts = payload.Split('|');
        if (parts.Length != 5)
        {
            return false;
        }

        mixed = parts[0] == "1";
        upgrade = parts[1];
        left = parts[2] == "1";
        int.TryParse(parts[3], out seed);
        seed = Mathf.Max(1, seed);
        loop = parts[4] == "1";
        return true;
    }
#endif

    public static bool TryGetProbe(
        out bool mixed,
        out string upgrade,
        out bool left,
        out int seed,
        out bool loop)
    {
#if UNITY_EDITOR
        if (TryConsumeEditorProbeSession(out mixed, out upgrade, out left, out seed, out loop))
        {
            return true;
        }
#endif
        return TryParseProbeArgs(InkG3Launch.GetLaunchArgs(), out mixed, out upgrade, out left, out seed, out loop, out bool found) && found;
    }

    private static bool TryParseProbeArgs(
        string[] args,
        out bool mixed,
        out string upgrade,
        out bool left,
        out int seed,
        out bool loop,
        out bool found)
    {
        mixed = false;
        upgrade = "none";
        left = true;
        seed = 1;
        loop = true;
        found = false;
        if (args == null)
        {
            return false;
        }

        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-inkG4Probe")
            {
                found = true;
            }
            else if (args[i] == "-inkG4Mixed" && i + 1 < args.Length)
            {
                mixed = args[i + 1] != "0";
            }
            else if (args[i] == "-inkG4Upgrade" && i + 1 < args.Length)
            {
                upgrade = args[i + 1];
            }
            else if (args[i] == "-inkG4Side" && i + 1 < args.Length)
            {
                left = args[i + 1] != "R" && args[i + 1] != "r";
            }
            else if (args[i] == "-inkG4Seed" && i + 1 < args.Length && int.TryParse(args[i + 1], out int parsed))
            {
                seed = Mathf.Max(1, parsed);
            }
            else if (args[i] == "-inkG4Tactic" && i + 1 < args.Length)
            {
                loop = args[i + 1] != "intercept";
            }
        }

        return found;
    }
}
