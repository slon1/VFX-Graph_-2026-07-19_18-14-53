using UnityEngine;

/// <summary>Command-line launch for G4 Play and diagnostic probe windows.</summary>
public static class InkG4Launch
{
    public const float DefaultBeaconRadius = 3f;
    public const float DefaultRepulsionStrength = 0.6f;
    public const float MaxRepulsionStrength = 10f;

    public static bool IsAllowedBeaconRadius(float radius)
    {
        return Mathf.Abs(radius - 3f) < 1e-4f
            || Mathf.Abs(radius - InkMatchController.BeaconRadiusBeforeWave2) < 1e-4f
            || Mathf.Abs(radius - InkMatchController.BeaconRadiusBeforeWave3) < 1e-4f;
    }

    public static bool IsAllowedRepulsionStrength(float strength)
    {
        return !float.IsNaN(strength) && !float.IsInfinity(strength) && strength >= 0f && strength <= MaxRepulsionStrength;
    }

    public static bool IsAllowedCapture01(float capture01)
    {
        return !float.IsNaN(capture01) && !float.IsInfinity(capture01) && capture01 >= 0f && capture01 <= 1f;
    }

    public static bool IsAllowedFireAt(float fireAt)
    {
        return !float.IsNaN(fireAt) && !float.IsInfinity(fireAt) && fireAt >= 0f && fireAt <= 30f;
    }

    public static bool IsAllowedFireCoord(float value)
    {
        return float.IsNaN(value)
            || (!float.IsInfinity(value) && value >= -100f && value <= 100f);
    }

#if UNITY_EDITOR
    private const string EditorProbeSessionKey = "InkG4.EditorProbeQueued";
    private const string EditorControlSessionKey = "InkG4.EditorControlQueued";

    /// <summary>Same flags as a process launch; consumed on the next Play Mode enter (Editor only).</summary>
    public static void QueueEditorProbeLaunch(params string[] args)
    {
        if (!TryParseProbeArgsFull(
                args, out bool mixed, out string upgrade, out bool left, out int seed, out bool loop,
                out float beaconRadius, out bool repulsionTrial, out bool repulsionField,
                out float repulsionStrength, out bool strokeEnabled, out float capture01,
                out float fireAt, out float fireX, out float fireZ, out bool found)
            || !found)
        {
            throw new System.ArgumentException(
                "Probe launch args must include -inkG4Probe with a valid -inkG4BeaconRadius (3, 4 or 4.5) and valid optional repulsion args.");
        }

        UnityEditor.SessionState.SetString(
            EditorProbeSessionKey,
            (mixed ? 1 : 0) + "|" + upgrade + "|" + (left ? 1 : 0) + "|" + seed + "|" + (loop ? 1 : 0) + "|" +
            beaconRadius.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "|" +
            (repulsionTrial ? 1 : 0) + "|" + (repulsionField ? 1 : 0) + "|" +
            repulsionStrength.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" +
            (strokeEnabled ? 1 : 0) + "|" +
            capture01.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" +
            fireAt.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" +
            fireX.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" +
            fireZ.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
    }

    private static bool TryConsumeEditorProbeSession(
        out bool mixed,
        out string upgrade,
        out bool left,
        out int seed,
        out bool loop,
        out float beaconRadius)
    {
        return TryConsumeEditorProbeSessionFull(
            out mixed, out upgrade, out left, out seed, out loop, out beaconRadius,
            out _, out _, out _, out _, out _, out _, out _, out _);
    }

    private static bool TryConsumeEditorProbeSessionFull(
        out bool mixed,
        out string upgrade,
        out bool left,
        out int seed,
        out bool loop,
        out float beaconRadius,
        out bool repulsionTrial,
        out bool repulsionField,
        out float repulsionStrength,
        out bool strokeEnabled,
        out float capture01,
        out float fireAt,
        out float fireX,
        out float fireZ)
    {
        mixed = false;
        upgrade = "none";
        left = true;
        seed = 1;
        loop = true;
        beaconRadius = DefaultBeaconRadius;
        repulsionTrial = false;
        repulsionField = false;
        repulsionStrength = DefaultRepulsionStrength;
        strokeEnabled = true;
        capture01 = 0f;
        fireAt = -1f;
        fireX = float.NaN;
        fireZ = float.NaN;
        string payload = UnityEditor.SessionState.GetString(EditorProbeSessionKey, string.Empty);
        if (string.IsNullOrEmpty(payload))
        {
            return false;
        }

        UnityEditor.SessionState.EraseString(EditorProbeSessionKey);
        string[] parts = payload.Split('|');
        if (parts.Length < 5 || parts.Length > 14)
        {
            Debug.LogError("INK_G4_PROBE invalid session payload=" + payload);
            return false;
        }

        mixed = parts[0] == "1";
        upgrade = parts[1];
        left = parts[2] == "1";
        int.TryParse(parts[3], out seed);
        seed = Mathf.Max(1, seed);
        loop = parts[4] == "1";
        if (parts.Length >= 6)
        {
            if (!float.TryParse(parts[5], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out beaconRadius)
                || !IsAllowedBeaconRadius(beaconRadius))
            {
                Debug.LogError("INK_G4_PROBE invalid beaconRadius=" + parts[5] + " allowed=3,4,4.5");
                beaconRadius = DefaultBeaconRadius;
                return false;
            }
        }

        if (parts.Length >= 7 && !TryParsePayloadFlag(parts[6], "repulsionTrial", out repulsionTrial))
        {
            return false;
        }

        if (parts.Length >= 8 && !TryParsePayloadFlag(parts[7], "repulsion", out repulsionField))
        {
            return false;
        }

        if (parts.Length >= 9)
        {
            if (!float.TryParse(parts[8], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out repulsionStrength)
                || !IsAllowedRepulsionStrength(repulsionStrength))
            {
                Debug.LogError("INK_G4_PROBE invalid repulsionStrength=" + parts[8] + " allowed=0..10");
                repulsionStrength = DefaultRepulsionStrength;
                return false;
            }
        }

        if (parts.Length >= 10 && !TryParsePayloadFlag(parts[9], "stroke", out strokeEnabled))
        {
            return false;
        }

        if (parts.Length >= 11)
        {
            if (!float.TryParse(parts[10], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out capture01)
                || !IsAllowedCapture01(capture01))
            {
                Debug.LogError("INK_G4_PROBE invalid capture01=" + parts[10] + " allowed=0..1");
                capture01 = 0f;
                return false;
            }
        }

        if (parts.Length >= 12)
        {
            if (!float.TryParse(parts[11], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out fireAt)
                || !IsAllowedFireAt(fireAt))
            {
                Debug.LogError("INK_G4_PROBE invalid fireAt=" + parts[11] + " allowed=0..30");
                fireAt = -1f;
                return false;
            }
        }

        if (parts.Length >= 13)
        {
            if (!float.TryParse(parts[12], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out fireX)
                || !IsAllowedFireCoord(fireX))
            {
                Debug.LogError("INK_G4_PROBE invalid fireX=" + parts[12] + " allowed=-100..100");
                fireX = float.NaN;
                return false;
            }
        }

        if (parts.Length >= 14)
        {
            if (!float.TryParse(parts[13], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out fireZ)
                || !IsAllowedFireCoord(fireZ))
            {
                Debug.LogError("INK_G4_PROBE invalid fireZ=" + parts[13] + " allowed=-100..100");
                fireZ = float.NaN;
                return false;
            }
        }

        return true;
    }

    /// <summary>Queues an ordinary G4 control match (editor only); consumed on the next Play Mode enter. The scene is never written.</summary>
    public static void QueueEditorControlLaunch(int fastEvery)
    {
        if (fastEvery != InkMatchController.FastEveryFifth && fastEvery != InkMatchController.FastEveryTenth)
        {
            throw new System.ArgumentException("Control fastEvery must be 5 or 10, got " + fastEvery + ".");
        }

        UnityEditor.SessionState.SetString(
            EditorControlSessionKey,
            fastEvery.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private static bool TryConsumeEditorControlSession(out int fastEvery)
    {
        fastEvery = InkMatchController.FastEveryFifth;
        string payload = UnityEditor.SessionState.GetString(EditorControlSessionKey, string.Empty);
        if (string.IsNullOrEmpty(payload))
        {
            return false;
        }

        UnityEditor.SessionState.EraseString(EditorControlSessionKey);
        if (!int.TryParse(payload, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int parsed)
            || (parsed != InkMatchController.FastEveryFifth && parsed != InkMatchController.FastEveryTenth))
        {
            Debug.LogError("INK_G4_CONTROL invalid fastEvery=" + payload + " allowed=5,10");
            return false;
        }

        fastEvery = parsed;
        return true;
    }

    private static bool TryParsePayloadFlag(string raw, string name, out bool value)
    {
        if (raw == "1")
        {
            value = true;
            return true;
        }

        if (raw == "0")
        {
            value = false;
            return true;
        }

        Debug.LogError("INK_G4_PROBE invalid " + name + "=" + raw + " allowed=0,1");
        value = false;
        return false;
    }
#endif

    public static bool TryGetControlFastEvery(out int fastEvery)
    {
        fastEvery = InkMatchController.FastEveryFifth;
#if UNITY_EDITOR
        return TryConsumeEditorControlSession(out fastEvery);
#else
        return false;
#endif
    }

    public static bool TryGetProbe(
        out bool mixed,
        out string upgrade,
        out bool left,
        out int seed,
        out bool loop,
        out float beaconRadius)
    {
        return TryGetProbeFull(
            out mixed, out upgrade, out left, out seed, out loop, out beaconRadius,
            out _, out _, out _, out _, out _, out _, out _, out _);
    }

    public static bool TryGetProbeFull(
        out bool mixed,
        out string upgrade,
        out bool left,
        out int seed,
        out bool loop,
        out float beaconRadius,
        out bool repulsionTrial,
        out bool repulsionField,
        out float repulsionStrength,
        out bool strokeEnabled,
        out float capture01,
        out float fireAt,
        out float fireX,
        out float fireZ)
    {
#if UNITY_EDITOR
        if (TryConsumeEditorProbeSessionFull(
                out mixed, out upgrade, out left, out seed, out loop, out beaconRadius,
                out repulsionTrial, out repulsionField, out repulsionStrength,
                out strokeEnabled, out capture01, out fireAt, out fireX, out fireZ))
        {
            return true;
        }
#endif
        return TryParseProbeArgsFull(
            InkG3Launch.GetLaunchArgs(), out mixed, out upgrade, out left, out seed, out loop,
            out beaconRadius, out repulsionTrial, out repulsionField, out repulsionStrength,
            out strokeEnabled, out capture01, out fireAt, out fireX, out fireZ, out bool found) && found;
    }

    private static bool TryParseProbeArgs(
        string[] args,
        out bool mixed,
        out string upgrade,
        out bool left,
        out int seed,
        out bool loop,
        out float beaconRadius,
        out bool found)
    {
        return TryParseProbeArgsFull(
            args, out mixed, out upgrade, out left, out seed, out loop, out beaconRadius,
            out _, out _, out _, out _, out _, out _, out _, out _, out found);
    }

    private static bool TryParseProbeArgsFull(
        string[] args,
        out bool mixed,
        out string upgrade,
        out bool left,
        out int seed,
        out bool loop,
        out float beaconRadius,
        out bool repulsionTrial,
        out bool repulsionField,
        out float repulsionStrength,
        out bool strokeEnabled,
        out float capture01,
        out float fireAt,
        out float fireX,
        out float fireZ,
        out bool found)
    {
        mixed = false;
        upgrade = "none";
        left = true;
        seed = 1;
        loop = true;
        beaconRadius = DefaultBeaconRadius;
        repulsionTrial = false;
        repulsionField = false;
        repulsionStrength = DefaultRepulsionStrength;
        strokeEnabled = true;
        capture01 = 0f;
        fireAt = -1f;
        fireX = float.NaN;
        fireZ = float.NaN;
        found = false;
        bool anyInvalid = false;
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
            else if (args[i] == "-inkG4BeaconRadius")
            {
                string raw = i + 1 < args.Length ? args[i + 1] : "";
                if (float.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedRadius)
                    && IsAllowedBeaconRadius(parsedRadius))
                {
                    beaconRadius = parsedRadius;
                }
                else
                {
                    anyInvalid = true;
                    Debug.LogError("INK_G4_PROBE invalid beaconRadius=" + raw + " allowed=3,4,4.5");
                }
            }
            else if (args[i] == "-inkG4Repulsion")
            {
                string raw = i + 1 < args.Length ? args[i + 1] : "";
                repulsionTrial = true;
                if (raw == "1")
                {
                    repulsionField = true;
                }
                else if (raw == "0")
                {
                    repulsionField = false;
                }
                else
                {
                    anyInvalid = true;
                    repulsionField = false;
                    Debug.LogError("INK_G4_PROBE invalid repulsion=" + raw + " allowed=0,1");
                }
            }
            else if (args[i] == "-inkG4RepulsionStrength")
            {
                string raw = i + 1 < args.Length ? args[i + 1] : "";
                if (float.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedStrength)
                    && IsAllowedRepulsionStrength(parsedStrength))
                {
                    repulsionStrength = parsedStrength;
                }
                else
                {
                    anyInvalid = true;
                    Debug.LogError("INK_G4_PROBE invalid repulsionStrength=" + raw + " allowed=0..10");
                }
            }
            else if (args[i] == "-inkG4Stroke")
            {
                string raw = i + 1 < args.Length ? args[i + 1] : "";
                if (raw == "1")
                {
                    strokeEnabled = true;
                }
                else if (raw == "0")
                {
                    strokeEnabled = false;
                }
                else
                {
                    anyInvalid = true;
                    Debug.LogError("INK_G4_PROBE invalid stroke=" + raw + " allowed=0,1");
                }
            }
            else if (args[i] == "-inkG4Capture01")
            {
                string raw = i + 1 < args.Length ? args[i + 1] : "";
                if (float.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedCapture)
                    && IsAllowedCapture01(parsedCapture))
                {
                    capture01 = parsedCapture;
                }
                else
                {
                    anyInvalid = true;
                    Debug.LogError("INK_G4_PROBE invalid capture01=" + raw + " allowed=0..1");
                }
            }
            else if (args[i] == "-inkG4FireAt")
            {
                string raw = i + 1 < args.Length ? args[i + 1] : "";
                if (float.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedFireAt)
                    && IsAllowedFireAt(parsedFireAt))
                {
                    fireAt = parsedFireAt;
                }
                else
                {
                    anyInvalid = true;
                    Debug.LogError("INK_G4_PROBE invalid fireAt=" + raw + " allowed=0..30");
                }
            }
            else if (args[i] == "-inkG4FireX")
            {
                string raw = i + 1 < args.Length ? args[i + 1] : "";
                if (float.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedFireX)
                    && IsAllowedFireCoord(parsedFireX))
                {
                    fireX = parsedFireX;
                }
                else
                {
                    anyInvalid = true;
                    Debug.LogError("INK_G4_PROBE invalid fireX=" + raw + " allowed=-100..100");
                }
            }
            else if (args[i] == "-inkG4FireZ")
            {
                string raw = i + 1 < args.Length ? args[i + 1] : "";
                if (float.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedFireZ)
                    && IsAllowedFireCoord(parsedFireZ))
                {
                    fireZ = parsedFireZ;
                }
                else
                {
                    anyInvalid = true;
                    Debug.LogError("INK_G4_PROBE invalid fireZ=" + raw + " allowed=-100..100");
                }
            }
        }

        return found && !anyInvalid;
    }
}
