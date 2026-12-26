using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class InkTideG4Tools
{
    public const string PlayAsset = "Assets/InkTide/Effects/InkTide_G4_Play.asset";
    public const string PlayScene = "Assets/InkTide/Scenes/InkTide_G4_Play.unity";
    private const string G3PlayAsset = "Assets/InkTide/Effects/InkTide_G3_Play.asset";
    private const string G3PlayScene = "Assets/InkTide/Scenes/InkTide_G3_Play.unity";

    [MenuItem("Tools/InkTide/Create G4 Play")]
    public static void CreateG4Play()
    {
        if (AssetDatabase.LoadAssetAtPath<EffectAsset>(G3PlayAsset) == null
            || AssetDatabase.LoadAssetAtPath<SceneAsset>(G3PlayScene) == null)
        {
            Debug.LogError("InkTide: G3 Play asset or scene is missing.");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<EffectAsset>(PlayAsset) != null)
        {
            AssetDatabase.DeleteAsset(PlayAsset);
        }

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(PlayScene) != null)
        {
            AssetDatabase.DeleteAsset(PlayScene);
        }

        AssetDatabase.CopyAsset(G3PlayAsset, PlayAsset);
        AssetDatabase.CopyAsset(G3PlayScene, PlayScene);
        PatchAsset();
        PatchScene();
        EnableInBuild(PlayScene);
        AssetDatabase.SaveAssets();
        Debug.Log("InkTide: created G4 Play.");
    }

    private static void PatchAsset()
    {
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(PlayAsset);
        asset.name = "InkTide_G4_Play";
        var teams = asset.Teams;
        if (teams != null && teams.Count >= 2)
        {
            teams[0].Cruise = 6f;
            teams[0].MinSpeed = 4f;
            teams[0].MaxSpeed = 8f;
            teams[0].CurrentResponse = 1f;
            teams[0].SeparationWeight = 2f;
            teams[0].InterGroupSeparationMultiplier = 1f;
            teams[1].Cruise = 8f;
            teams[1].MinSpeed = 4f;
            teams[1].MaxSpeed = 8f;
            teams[1].CurrentResponse = 0.6f;
            teams[1].SeparationWeight = 2f;
            teams[1].InterGroupSeparationMultiplier = 1f;
        }

        for (int i = 0; i < asset.Passes.Count; i++)
        {
            if (asset.Passes[i] is FieldNeighborForcePass force)
            {
                force.SharedNeighborhood = true;
            }

            if (asset.Passes[i] is SampleVelocityFieldPass sample
                && sample.VelocityFieldName == "current"
                && sample.Strength > 0f)
            {
                sample.UseTeamCurrent = true;
            }
        }

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void PatchScene()
    {
        string previous = SceneManager.GetActiveScene().path;
        Scene scene = EditorSceneManager.OpenScene(PlayScene, OpenSceneMode.Single);
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(PlayAsset);
        InkMatchController match = Object.FindAnyObjectByType<InkMatchController>();
        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        if (world != null)
        {
            SerializedObject worldSo = new SerializedObject(world);
            worldSo.FindProperty("effect").objectReferenceValue = asset;
            worldSo.ApplyModifiedPropertiesWithoutUndo();
        }

        if (match != null)
        {
            SerializedObject matchSo = new SerializedObject(match);
            matchSo.FindProperty("g4Mode").boolValue = true;
            matchSo.FindProperty("strokePreset").enumValueIndex = (int)InkMatchController.StrokePreset.Wide;
            matchSo.ApplyModifiedPropertiesWithoutUndo();
            if (match.GetComponent<InkG4PauseGate>() == null)
            {
                InkG4PauseGate gate = match.gameObject.AddComponent<InkG4PauseGate>();
                SerializedObject gateSo = new SerializedObject(gate);
                gateSo.FindProperty("match").objectReferenceValue = match;
                gateSo.ApplyModifiedPropertiesWithoutUndo();
            }

            InkG4Probe probe = match.GetComponent<InkG4Probe>();
            if (probe == null)
            {
                probe = match.gameObject.AddComponent<InkG4Probe>();
            }

            probe.enabled = false;
            SerializedObject probeSo = new SerializedObject(probe);
            probeSo.FindProperty("world").objectReferenceValue = world;
            probeSo.FindProperty("match").objectReferenceValue = match;
            probeSo.FindProperty("fire").objectReferenceValue = match.GetComponent<InkFireController>();
            probeSo.FindProperty("input").objectReferenceValue = match.GetComponent<InkInput>();
            probeSo.ApplyModifiedPropertiesWithoutUndo();

            if (match.GetComponent<InkG4LaunchBootstrap>() == null)
            {
                match.gameObject.AddComponent<InkG4LaunchBootstrap>();
            }

            InkInput input = match.GetComponent<InkInput>();
            if (input != null)
            {
                input.StrokeRadius = InkMatchController.WideStrokeRadius;
            }
        }

        EditorSceneManager.SaveScene(scene);
        if (!string.IsNullOrEmpty(previous) && previous != PlayScene)
        {
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }
    }

    private static void EnableInBuild(string scenePath)
    {
        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].path == scenePath)
            {
                scenes[i] = new EditorBuildSettingsScene(scenePath, true);
                EditorBuildSettings.scenes = scenes.ToArray();
                return;
            }
        }

        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    [MenuItem("Tools/InkTide/G4 Control 20%")]
    public static void QueueControl20()
    {
        QueueControlMatch(InkMatchController.FastEveryFifth);
    }

    [MenuItem("Tools/InkTide/G4 Control 10%")]
    public static void QueueControl10()
    {
        QueueControlMatch(InkMatchController.FastEveryTenth);
    }

    private static void QueueControlMatch(int fastEvery)
    {
        InkG4Launch.QueueEditorControlLaunch(fastEvery);
        if (EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
        }

        if (SceneManager.GetActiveScene().path != PlayScene)
        {
            EditorSceneManager.OpenScene(PlayScene, OpenSceneMode.Single);
        }

        EditorApplication.isPlaying = true;
        Debug.Log("INK_G4_CONTROL queued fastEvery=" + fastEvery + " (scene not saved)");
    }

    private const string RightLoopRawOut = "DOC/last/g4-probe-right-loop-fixed-raw.txt";

    private static readonly string[][] RightLoopRuns =
    {
        new[] { "-inkG4Probe", "-inkG4Mixed", "0", "-inkG4Upgrade", "none", "-inkG4Side", "R", "-inkG4Seed", "2", "-inkG4Tactic", "loop" },
        new[] { "-inkG4Probe", "-inkG4Mixed", "0", "-inkG4Upgrade", "ignite", "-inkG4Side", "R", "-inkG4Seed", "2", "-inkG4Tactic", "loop" },
        new[] { "-inkG4Probe", "-inkG4Mixed", "0", "-inkG4Upgrade", "current", "-inkG4Side", "R", "-inkG4Seed", "2", "-inkG4Tactic", "loop" },
        new[] { "-inkG4Probe", "-inkG4Mixed", "1", "-inkG4Upgrade", "none", "-inkG4Side", "R", "-inkG4Seed", "2", "-inkG4Tactic", "loop" },
        new[] { "-inkG4Probe", "-inkG4Mixed", "1", "-inkG4Upgrade", "ignite", "-inkG4Side", "R", "-inkG4Seed", "2", "-inkG4Tactic", "loop" },
        new[] { "-inkG4Probe", "-inkG4Mixed", "1", "-inkG4Upgrade", "current", "-inkG4Side", "R", "-inkG4Seed", "2", "-inkG4Tactic", "loop" },
    };

    public static string RightLoopReshootStatus { get; private set; } = "idle";

    /// <summary>Queue one right-loop probe (Editor Play). upgrade: 0 none, 1 ignite, 2 current.</summary>
    public static string QueueRightLoopReshootCase(int mixed01, int upgradeIndex)
    {
        string upgrade = upgradeIndex switch
        {
            1 => "ignite",
            2 => "current",
            _ => "none",
        };
        InkG4Launch.QueueEditorProbeLaunch(
            "-inkG4Probe",
            "-inkG4Mixed",
            mixed01.ToString(),
            "-inkG4Upgrade",
            upgrade,
            "-inkG4Side",
            "R",
            "-inkG4Seed",
            "2",
            "-inkG4Tactic",
            "loop");
        return "queued mixed=" + mixed01 + " upgrade=" + upgrade;
    }

    [MenuItem("Tools/InkTide/Reshoot G4 Right Loop Batch")]
    public static void StartRightLoopReshoot()
    {
        EditorApplication.update -= TickRightLoopReshoot;
        if (EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
        }
        runIndex = 0;
        doneLines.Clear();
        waitStartedAt = 0;
        rightLoopPhase = Phase.QueuePlay;
        RightLoopReshootStatus = "running";
        if (SceneManager.GetActiveScene().path != PlayScene)
        {
            EditorSceneManager.OpenScene(PlayScene, OpenSceneMode.Single);
        }

        EditorApplication.update += TickRightLoopReshoot;
        Debug.Log("InkTide: G4 right-loop reshoot started.");
    }

    private enum Phase
    {
        QueuePlay,
        WaitDone,
        StopPlay,
    }

    private static Phase rightLoopPhase;
    private static int runIndex;
    private static double waitStartedAt;
    private static readonly List<string> doneLines = new List<string>();

    private static void TickRightLoopReshoot()
    {
        switch (rightLoopPhase)
        {
            case Phase.QueuePlay:
                if (EditorApplication.isPlaying)
                {
                    return;
                }

                if (runIndex >= RightLoopRuns.Length)
                {
                    FinishRightLoopReshoot(success: true, null);
                    return;
                }

                InkG4Launch.QueueEditorProbeLaunch(RightLoopRuns[runIndex]);
                EditorApplication.isPlaying = true;
                waitStartedAt = EditorApplication.timeSinceStartup;
                rightLoopPhase = Phase.WaitDone;
                break;
            case Phase.WaitDone:
                if (!EditorApplication.isPlaying)
                {
                    FailRightLoopReshoot("play stopped before probe done (run " + (runIndex + 1) + ")");
                    return;
                }

                InkG4Probe probe = Object.FindAnyObjectByType<InkG4Probe>();
                if (probe != null && probe.Completed && !string.IsNullOrEmpty(InkG4Probe.LastDoneLine))
                {
                    string line = InkG4Probe.LastDoneLine;
                    if (!ValidateRightLoopDoneLine(line, runIndex == 0))
                    {
                        FailRightLoopReshoot("criteria run " + (runIndex + 1) + ": " + line);
                        return;
                    }

                    doneLines.Add(line);
                    rightLoopPhase = Phase.StopPlay;
                    return;
                }

                if (EditorApplication.timeSinceStartup - waitStartedAt > 120.0)
                {
                    FailRightLoopReshoot("timeout run " + (runIndex + 1));
                }

                break;
            case Phase.StopPlay:
                if (EditorApplication.isPlaying)
                {
                    EditorApplication.isPlaying = false;
                    return;
                }

                runIndex++;
                rightLoopPhase = Phase.QueuePlay;
                break;
        }
    }

    private static void FinishRightLoopReshoot(bool success, string error)
    {
        EditorApplication.update -= TickRightLoopReshoot;
        if (EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
        }

        if (success)
        {
            string path = Path.Combine(Directory.GetParent(Application.dataPath).FullName, RightLoopRawOut);
            File.WriteAllText(path, string.Join("\n", doneLines) + "\n", Encoding.UTF8);
            RightLoopReshootStatus = "done path=" + path + " lines=" + doneLines.Count;
            Debug.Log("InkTide: G4 right-loop reshoot " + RightLoopReshootStatus);
        }
        else
        {
            RightLoopReshootStatus = "failed " + error;
            Debug.LogError("InkTide: G4 right-loop reshoot " + RightLoopReshootStatus);
        }
    }

    private static void FailRightLoopReshoot(string error)
    {
        FinishRightLoopReshoot(success: false, error);
    }

    private static bool ValidateRightLoopDoneLine(string line, bool isControl)
    {
        if (!line.Contains("balance=1") || !line.Contains("rejected=0") || !line.Contains("accepted=1"))
        {
            return false;
        }

        if (!line.Contains("tactic=loop") || !line.Contains("side=R"))
        {
            return false;
        }

        if (isControl && !line.Contains("stroke=9,41"))
        {
            return false;
        }

        return line.Contains("accounted=500") || line.Contains("claimed=500");
    }
}
