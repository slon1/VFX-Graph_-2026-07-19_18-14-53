using System;
using UnityEngine;

/// <summary>
/// Command-line launch for G2 Perf and pair comparison.
/// Pair mode is selected by -inkG2Pair or -inkG2Mode pair.
/// On Android the player reads the same unity intent extra as the perf harness.
/// </summary>
public static class InkG2Launch
{
    public static string[] GetLaunchArgs()
    {
        string[] args = Environment.GetCommandLineArgs();
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!HasInkG2Switch(args))
        {
            string extra = ReadUnityIntentExtra();
            if (!string.IsNullOrEmpty(extra))
            {
                args = extra.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            }
        }
#endif
        return args ?? Array.Empty<string>();
    }

    public static bool TryGetPair(out int pairIndex, out bool drawLoop)
    {
        pairIndex = 0;
        drawLoop = true;
        bool found = false;
        string[] args = GetLaunchArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-inkG2Pair")
            {
                found = true;
                if (i + 1 < args.Length && int.TryParse(args[i + 1], out int parsed))
                {
                    pairIndex = Mathf.Clamp(parsed, 0, InkG2PairCompare.PairCount - 1);
                }
            }
            else if (args[i] == "-inkG2Branch" && i + 1 < args.Length)
            {
                drawLoop = args[i + 1] != "wait";
            }
            else if (args[i] == "-inkG2Mode" && i + 1 < args.Length && args[i + 1] == "pair")
            {
                found = true;
            }
        }

        return found;
    }

    public static bool TryGetPairSetupScatter()
    {
        string[] args = GetLaunchArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-inkG2PairSetup" && args[i + 1] == "scatter")
            {
                return true;
            }
        }

        return false;
    }

    public static void ApplyPairIfRequested(GameObject host)
    {
        if (host == null || !TryGetPair(out int pairIndex, out bool drawLoop))
        {
            return;
        }

        InkG2PerfDriver driver = host.GetComponent<InkG2PerfDriver>();
        if (driver != null)
        {
            driver.EnterPairMode(pairIndex, drawLoop);
            return;
        }

        InkPerfLoop loop = host.GetComponent<InkPerfLoop>();
        if (loop != null)
        {
            loop.enabled = false;
        }

        InkG2PairCompare pair = host.GetComponent<InkG2PairCompare>();
        if (pair != null)
        {
            pair.Configure(pairIndex, drawLoop);
            if (TryGetPairSetupScatter())
            {
                pair.UseScatterSetup();
            }

            pair.enabled = true;
        }
    }

    private static bool HasInkG2Switch(string[] args)
    {
        if (args == null)
        {
            return false;
        }

        for (int i = 0; i < args.Length; i++)
        {
            if (!string.IsNullOrEmpty(args[i]) && args[i].StartsWith("-inkG2", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static string ReadUnityIntentExtra()
    {
        IntPtr player = IntPtr.Zero;
        IntPtr activity = IntPtr.Zero;
        IntPtr activityClass = IntPtr.Zero;
        IntPtr intent = IntPtr.Zero;
        IntPtr intentClass = IntPtr.Zero;
        IntPtr key = IntPtr.Zero;
        IntPtr extra = IntPtr.Zero;
        try
        {
            player = AndroidJNI.FindClass("com/unity3d/player/UnityPlayer");
            IntPtr activityField = AndroidJNI.GetStaticFieldID(player, "currentActivity", "Landroid/app/Activity;");
            activity = AndroidJNI.GetStaticObjectField(player, activityField);
            if (activity == IntPtr.Zero)
            {
                return null;
            }

            activityClass = AndroidJNI.GetObjectClass(activity);
            IntPtr getIntent = AndroidJNI.GetMethodID(activityClass, "getIntent", "()Landroid/content/Intent;");
            intent = AndroidJNI.CallObjectMethod(activity, getIntent, null);
            if (intent == IntPtr.Zero)
            {
                return null;
            }

            intentClass = AndroidJNI.GetObjectClass(intent);
            IntPtr getExtra = AndroidJNI.GetMethodID(intentClass, "getStringExtra", "(Ljava/lang/String;)Ljava/lang/String;");
            key = AndroidJNI.NewStringUTF("unity");
            var jniArgs = new jvalue[1];
            jniArgs[0].l = key;
            extra = AndroidJNI.CallObjectMethod(intent, getExtra, jniArgs);
            return extra == IntPtr.Zero ? null : AndroidJNI.GetStringUTFChars(extra);
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            if (extra != IntPtr.Zero)
            {
                AndroidJNI.DeleteLocalRef(extra);
            }

            if (key != IntPtr.Zero)
            {
                AndroidJNI.DeleteLocalRef(key);
            }

            if (intentClass != IntPtr.Zero)
            {
                AndroidJNI.DeleteLocalRef(intentClass);
            }

            if (intent != IntPtr.Zero)
            {
                AndroidJNI.DeleteLocalRef(intent);
            }

            if (activityClass != IntPtr.Zero)
            {
                AndroidJNI.DeleteLocalRef(activityClass);
            }

            if (activity != IntPtr.Zero)
            {
                AndroidJNI.DeleteLocalRef(activity);
            }

            if (player != IntPtr.Zero)
            {
                AndroidJNI.DeleteLocalRef(player);
            }
        }
    }
#endif
}
