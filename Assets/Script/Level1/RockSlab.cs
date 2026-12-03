using UnityEngine;

// Turns a grey box (rock island, rock under N'Doul) into a weathered sandstone slab:
// rounded, uneven outline, layered sides, flat walkable top at the height of the box.
// The BoxCollider stays as it is (gameplay unchanged); only the look is generated, each time
// the scene loads, so no mesh asset. Vertex colour red tells DesertSand to draw rock.
[ExecuteAlways]
[RequireComponent(typeof(BoxCollider))]
public class RockSlab : MonoBehaviour
{
    public Material material;
    public int seed = 1;
    public int around = 28;                // vertices around the outline
    public float roundness = 4f;           // superellipse exponent: 2 = ellipse, high = box
    public float outlineNoise = 0.12f;     // share of the size the outline wanders in and out
    public float sink = 1.2f;              // the sides go this far below the box bottom
    public float strata = 0.35f;           // height of the sandstone layers

    const string ChildName = "SlabMesh";

    bool buildQueued;

    // In the editor, children cannot be added or destroyed while the hierarchy is being
    // (de)activated: building and clearing wait for the next editor tick there
    void OnEnable()
    {
        if (Application.isPlaying) Build();
        else QueueBuild();
    }

    void OnDisable()
    {
        if (Application.isPlaying)
        {
            Clear();
            return;
        }
        ReleaseMesh();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.delayCall += () => { if (this != null && !isActiveAndEnabled) Clear(); };
#endif
    }

    void OnValidate()
    {
        if (!Application.isPlaying) QueueBuild();
    }

    void QueueBuild()
    {
#if UNITY_EDITOR
        if (buildQueued) return;
        buildQueued = true;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            buildQueued = false;
            if (this != null && isActiveAndEnabled) Build();
        };
#endif
    }

    void ReleaseMesh()
    {
        Transform old = transform.Find(ChildName);
        MeshFilter filter = old != null ? old.GetComponent<MeshFilter>() : null;
        if (filter != null) Release(filter.sharedMesh);
    }

    void Clear()
    {
        ReleaseMesh();
        Transform old = transform.Find(ChildName);
        if (old != null) Release(old.gameObject);
    }

    static void Release(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }

    public void Build()
    {
        Clear();
        BoxCollider box = GetComponent<BoxCollider>();
        Vector3 scale = transform.lossyScale;
        Vector3 size = Vector3.Scale(box.size, scale);
        Vector3 centre = Vector3.Scale(box.center, scale);
        float top = centre.y + size.y * 0.5f;
        float bottom = centre.y - size.y * 0.5f - sink;
        Vector2 half = new Vector2(size.x, size.z) * 0.5f;

        // Outline: superellipse with noise, a little inside the box so the edges never float
        var random = new System.Random(seed);
        float phase = (float)random.NextDouble() * 100f;
        var outline = new Vector2[around];
        for (int i = 0; i < around; i++)
        {
            float a = i * Mathf.PI * 2f / around;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            float r = Mathf.Pow(Mathf.Pow(Mathf.Abs(c), roundness) + Mathf.Pow(Mathf.Abs(s), roundness), -1f / roundness);
            float wobble = 1f - outlineNoise * Mathf.PerlinNoise(phase + i * 0.45f, phase * 0.3f);
            outline[i] = new Vector2(c * r * half.x, s * r * half.y) * wobble;
        }

        // Rings from the top down: bevelled lip, then layered sides leaning in and out
        int layers = Mathf.Max(2, Mathf.CeilToInt((top - bottom) / strata));
        var ringHeights = new System.Collections.Generic.List<float> { top, top - 0.08f };
        var ringScales = new System.Collections.Generic.List<float> { 0.96f, 0.99f };
        for (int k = 1; k <= layers; k++)
        {
            float y = top - 0.08f - (top - 0.08f - bottom) * k / layers;
            ringHeights.Add(y);
            ringScales.Add(0.92f + Mathf.PerlinNoise(phase + k * 1.7f, 3.1f) * 0.08f);   // never past the collider
        }

        int rings = ringHeights.Count;
        var vertices = new System.Collections.Generic.List<Vector3>();
        var triangles = new System.Collections.Generic.List<int>();

        // Top cap (flat, the walkable surface): centre + inner ring
        vertices.Add(new Vector3(centre.x, top, centre.z));
        for (int i = 0; i < around; i++)
            vertices.Add(new Vector3(centre.x + outline[i].x * ringScales[0], top, centre.z + outline[i].y * ringScales[0]));
        for (int i = 0; i < around; i++)
            triangles.AddRange(new[] { 0, 1 + (i + 1) % around, 1 + i });

        // Sides: separate vertices per ring (hard edges between layers look like strata)
        for (int r = 0; r < rings - 1; r++)
        {
            int start = vertices.Count;
            for (int i = 0; i <= around; i++)
            {
                int k = i % around;
                float jitterA = -Mathf.PerlinNoise(phase + k * 0.9f, r * 2.3f) * 0.06f;
                float jitterB = -Mathf.PerlinNoise(phase + k * 0.9f, (r + 1) * 2.3f) * 0.06f;
                float sa = ringScales[r] + jitterA * (r == 0 ? 0f : 1f);
                float sb = ringScales[r + 1] + jitterB;
                vertices.Add(new Vector3(centre.x + outline[k].x * sa, ringHeights[r], centre.z + outline[k].y * sa));
                vertices.Add(new Vector3(centre.x + outline[k].x * sb, ringHeights[r + 1], centre.z + outline[k].y * sb));
            }
            for (int i = 0; i < around; i++)
            {
                int a = start + i * 2, b = a + 1, c = a + 2, d = a + 3;
                triangles.AddRange(new[] { a, c, b, c, d, b });
            }
        }

        var mesh = new Mesh { name = "RockSlab" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        var colors = new Color32[vertices.Count];
        for (int i = 0; i < colors.Length; i++) colors[i] = new Color32(255, 0, 0, 255);
        mesh.colors32 = colors;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var go = new GameObject(ChildName);
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(transform, false);
        // Undo the box's scale: the mesh is built in metres, only the rotation is kept
        go.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
    }
}
