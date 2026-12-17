using NUnit.Framework;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

[TestFixture]
public class ParticleTrailPersistTests
{
    private const int Size = 64;
    private const float Tolerance = 2e-3f;

    private Camera camera;
    private RenderTexture cameraTarget;
    private GameObject cameraObject;

    [TearDown]
    public void TearDown()
    {
        M3DTrailPersistProbe.Release();
        if (camera != null)
        {
            camera.targetTexture = null;
        }

        if (cameraTarget != null)
        {
            cameraTarget.Release();
            Object.DestroyImmediate(cameraTarget);
        }

        if (cameraObject != null)
        {
            Object.DestroyImmediate(cameraObject);
        }
    }

    [Test]
    public void PersistentTarget_KeepsValue_AndZeroSrcColorMultiplies()
    {
        GraphicsFormatUsage usage = GraphicsFormatUsage.Blend | GraphicsFormatUsage.Render;
        Assert.IsTrue(
            SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, usage),
            "R16G16B16A16_SFloat does not support Blend and Render");

        CreateCamera();
        M3DTrailPersistProbe.Ensure();
        Assert.IsTrue(M3DTrailPersistProbe.Ready, "Trail persist probe shader did not load");

        Color seed = new Color(0.5f, 0.25f, 0.125f, 1f);
        M3DTrailPersistProbe.SeedColor = seed;
        M3DTrailPersistProbe.Factor = 0.5f;
        M3DTrailPersistProbe.Enabled = true;

        M3DTrailPersistProbe.Seed = true;
        camera.Render();
        Color seeded = ReadCenter();
        Debug.Log("M3D_R2PROBE seed " + Format(seeded));

        M3DTrailPersistProbe.Seed = false;
        camera.Render();
        Color once = ReadCenter();
        Debug.Log("M3D_R2PROBE once " + Format(once));

        camera.Render();
        Color twice = ReadCenter();
        Debug.Log("M3D_R2PROBE twice " + Format(twice));

        AssertColor(seed, seeded, "seed");
        AssertColor(seed * 0.5f, once, "first multiply");
        AssertColor(seed * 0.25f, twice, "second multiply");
    }

    private void CreateCamera()
    {
        cameraObject = new GameObject("trail-persist-camera");
        camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 1f;
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = 100f;
        camera.transform.position = new Vector3(0f, 40f, 0f);
        camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.clear;
        camera.cullingMask = 0;
        camera.cameraType = CameraType.Game;
        cameraTarget = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
        camera.targetTexture = cameraTarget;
    }

    private static Color ReadCenter()
    {
        AsyncGPUReadbackRequest request = AsyncGPUReadback.Request(M3DTrailPersistProbe.Target);
        request.WaitForCompletion();
        Assert.IsFalse(request.hasError, "persist probe readback failed");
        Unity.Collections.NativeArray<ushort> raw = request.GetData<ushort>();
        int pixel = (Size / 2) * Size + (Size / 2);
        int texel = pixel * 4;
        return new Color(
            Mathf.HalfToFloat(raw[texel]),
            Mathf.HalfToFloat(raw[texel + 1]),
            Mathf.HalfToFloat(raw[texel + 2]),
            Mathf.HalfToFloat(raw[texel + 3]));
    }

    private static void AssertColor(Color expected, Color actual, string label)
    {
        Assert.LessOrEqual(Mathf.Abs(actual.r - expected.r), Tolerance, label + " r " + Format(actual));
        Assert.LessOrEqual(Mathf.Abs(actual.g - expected.g), Tolerance, label + " g " + Format(actual));
        Assert.LessOrEqual(Mathf.Abs(actual.b - expected.b), Tolerance, label + " b " + Format(actual));
        Assert.LessOrEqual(Mathf.Abs(actual.a - expected.a), Tolerance, label + " a " + Format(actual));
    }

    private static string Format(Color color)
    {
        return color.r.ToString("G9") + " " + color.g.ToString("G9") + " "
            + color.b.ToString("G9") + " " + color.a.ToString("G9");
    }
}
