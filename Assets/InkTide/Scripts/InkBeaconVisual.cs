using UnityEngine;

/// <summary>Beacon marker and the 3 m kill ring.</summary>
public sealed class InkBeaconVisual : MonoBehaviour
{
    [SerializeField] private float radius = 3f;

    private Transform core;
    private Transform ring;
    private Material coreMaterial;
    private Material ringMaterial;

    public void Configure(float killRadius)
    {
        radius = Mathf.Max(0.1f, killRadius);
        Ensure();
        ApplyScale();
    }

    private void Awake()
    {
        Ensure();
    }

    private void OnDestroy()
    {
        if (coreMaterial != null)
        {
            Destroy(coreMaterial);
        }

        if (ringMaterial != null)
        {
            Destroy(ringMaterial);
        }
    }

    private void Ensure()
    {
        if (core != null)
        {
            return;
        }

        core = CreateBody("InkBeaconCore", PrimitiveType.Sphere, new Color(1f, 0.92f, 0.45f, 1f), out coreMaterial);
        ring = CreateBody("InkBeaconRing", PrimitiveType.Cylinder, new Color(1f, 0.55f, 0.15f, 0.55f), out ringMaterial);
        ApplyScale();
    }

    private void ApplyScale()
    {
        if (core != null)
        {
            core.localScale = new Vector3(1.4f, 1.4f, 1.4f);
            core.position = new Vector3(0f, 0.7f, 0f);
        }

        if (ring != null)
        {
            ring.localScale = new Vector3(radius * 2f, 0.03f, radius * 2f);
            ring.position = new Vector3(0f, 0.04f, 0f);
        }
    }

    private Transform CreateBody(string name, PrimitiveType type, Color color, out Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(transform, false);
        Collider collider = go.GetComponent<Collider>();
        if (collider != null)
        {
            Destroy(collider);
        }

        material = CreateMaterial(color);
        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        return go.transform;
    }

    private static Material CreateMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            shader = Shader.Find("Unlit/Color");
        }

        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        var material = new Material(shader) { name = "InkBeacon" };
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        material.color = color;
        return material;
    }
}
