using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Loads -m3d_scene before the default EditorBuildSettings scene awakens (G3 S10 launch).
/// </summary>
public static class InkM3dSceneBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void LoadRequestedScene()
    {
        PerfArgs args = PerfArgs.Parse(CommandLineArgs());
        if (!args.HasScene)
        {
            return;
        }

        string active = SceneManager.GetActiveScene().name;
        if (active == args.Scene)
        {
            return;
        }

        SceneManager.LoadScene(args.Scene);
    }

    private static string[] CommandLineArgs()
    {
        return InkG2Launch.GetLaunchArgs();
    }
}