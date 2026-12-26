using UnityEngine;

/// <summary>Translucent fire zone, visible without bloom.</summary>
public sealed class InkFireVisual : MonoBehaviour
{
    private Transform ring;
    private Material material;
    private MeshRenderer meshRenderer;
    private Mesh ringMesh;
    private bool ensureFailed;

    public void Ensure()
    {
        if (ring != null || ensureFailed)
        {
            return;
        }

        GameObject go = new GameObject("InkFireRing");
        go.transform.SetParent(transform, false);
        MeshFilter filter = go.AddComponent<MeshFilter>();
        ringMesh = CreateCylinderMesh();
        filter.sharedMesh = ringMesh;
        ring = go.transform;
        meshRenderer = go.AddComponent<MeshRenderer>();
        material = CreateRingMaterial();
        if (material == null || meshRenderer == null)
        {
            ensureFailed = true;
            Debug.LogWarning("INK_FIRE visual missing shader");
            Hide();
            return;
        }

        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", 1f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
        }

        material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.renderQueue = 3000;
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Hide();
    }

    public void Show(Vector2 center, float radius, float charge01, bool flash, bool burning)
    {
        Ensure();
        if (ring == null || material == null)
        {
            return;
        }

        ring.gameObject.SetActive(true);
        ring.position = new Vector3(center.x, 0.05f, center.y);
        ring.localScale = new Vector3(radius * 2f, 0.02f, radius * 2f);
        Color color;
        if (flash)
        {
            color = new Color(1f, 0.95f, 0.55f, 0.25f);
        }
        else if (burning)
        {
            color = new Color(1f, 0.45f, 0.12f, 0.14f);
        }
        else
        {
            float a = Mathf.Lerp(0.06f, 0.16f, charge01);
            color = new Color(1f, 0.7f, 0.2f, a);
        }

        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        material.color = color;
    }

    public void Hide()
    {
        if (ring != null)
        {
            ring.gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (material != null)
        {
            Destroy(material);
        }

        if (ringMesh != null)
        {
            Destroy(ringMesh);
        }
    }

    private static Mesh CreateCylinderMesh()
    {
        const int segments = 24;
        var mesh = new Mesh { name = "InkFireRing" };
        var vertices = new Vector3[segments * 2 + 2];
        var triangles = new int[segments * 12];
        vertices[0] = new Vector3(0f, 0.5f, 0f);
        vertices[1] = new Vector3(0f, -0.5f, 0f);
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            float x = Mathf.Cos(angle) * 0.5f;
            float z = Mathf.Sin(angle) * 0.5f;
            vertices[2 + i] = new Vector3(x, 0.5f, z);
            vertices[2 + segments + i] = new Vector3(x, -0.5f, z);
        }

        int t = 0;
        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;
            int top = 2 + i;
            int topNext = 2 + next;
            int bot = 2 + segments + i;
            int botNext = 2 + segments + next;
            triangles[t++] = 0;
            triangles[t++] = topNext;
            triangles[t++] = top;
            triangles[t++] = 1;
            triangles[t++] = bot;
            triangles[t++] = botNext;
            triangles[t++] = top;
            triangles[t++] = topNext;
            triangles[t++] = botNext;
            triangles[t++] = top;
            triangles[t++] = botNext;
            triangles[t++] = bot;
        }

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Material CreateRingMaterial()
    {
        Material loaded = Resources.Load<Material>("InkFireRing");
        if (loaded != null)
        {
            return new Material(loaded) { name = "InkFireRing" };
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            shader = Shader.Find("Unlit/Color");
        }

        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        if (shader == null)
        {
            return null;
        }

        return new Material(shader) { name = "InkFireRing" };
    }
}
