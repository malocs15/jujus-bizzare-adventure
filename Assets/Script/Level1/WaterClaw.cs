using System.Collections.Generic;
using UnityEngine;

// Geb's claw: a hand of water bursting out of the sand, hooked fingers closing on its prey,
// then melting back down. The shape is built in code (arm, palm, four hooked fingers and a
// thumb, each a tapered tube), so it needs no model file; the fingers are separate pieces that
// open while the hand rises and snap shut at the top. Animated on WorldTime: the time stop
// freezes the hand and its water (JuJu/Water reads _WaterTime from here).
[ExecuteAlways]
public class WaterClaw : MonoBehaviour
{
    public Material material;
    public ParticleSystem drips;              // water running off the hand while it is out
    public ParticleSystem splash;             // burst of water when it comes out

    [Header("Timing (seconds)")]
    public float riseTime = 0.15f;
    public float closeTime = 0.15f;
    public float holdTime = 0.3f;
    public float sinkTime = 0.5f;

    [Header("Shape")]
    public float hiddenDepth = 3.2f;          // how far below the sand the hand waits
    public float openCurl = -30f;             // fingers bent back while rising (degrees)
    public float closedCurl = 75f;            // hooked shut at the top
    public float openSpread = 16f;
    public int sides = 10;

    float TotalTime => riseTime + closeTime + holdTime + sinkTime;

    float timer = float.MaxValue;
    float clock;
    Transform hand;
    readonly List<Transform> fingers = new List<Transform>();
    readonly List<float> fingerSpread = new List<float>();
    readonly List<Renderer> renderers = new List<Renderer>();
    readonly List<Mesh> meshes = new List<Mesh>();
    MaterialPropertyBlock block;
    float groundY;
    Vector3 strikePoint;
    bool buildQueued;

    // In the editor, children cannot be added or destroyed while the hierarchy is being
    // (de)activated: building and clearing wait for the next editor tick there
    void OnEnable()
    {
        if (Application.isPlaying) BuildAndPose();
        else QueueBuild();
    }

    void OnDisable()
    {
        if (Application.isPlaying)
        {
            Clear();
            return;
        }
        ReleaseMeshes();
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
            if (this != null && isActiveAndEnabled) BuildAndPose();
        };
#endif
    }

    void BuildAndPose()
    {
        Build();
        Pose(Application.isPlaying ? -1f : riseTime + closeTime);   // in the editor: shown closed
    }

    // Comes out of the sand here, its fingers reaching towards target
    public void Strike(Vector3 target)
    {
        Vector3 flat = target - transform.position;
        flat.y = 0f;
        if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
        groundY = transform.position.y;
        strikePoint = transform.position;
        timer = 0f;
        if (splash != null) splash.Play();
        if (drips != null) drips.Play();
    }

    void Update()
    {
        if (!Application.isPlaying) return;
        float dt = WorldTime.DeltaTime;
        clock += dt;
        if (timer < TotalTime)
        {
            transform.position = strikePoint;     // stays where it came out while Geb moves on
            timer += dt;
            if (timer >= riseTime + closeTime + holdTime && drips != null && drips.isEmitting) drips.Stop();
        }
        Pose(timer);
    }

    // Places the hand and fingers for a moment of the strike (negative or past the end: hidden)
    void Pose(float t)
    {
        if (hand == null) return;
        bool visible = t >= 0f && t < TotalTime;
        foreach (Renderer r in renderers) r.enabled = visible;
        if (!visible) return;

        float rise, curl;
        if (t < riseTime)
        {
            float k = t / riseTime;
            rise = 1f - (1f - k) * (1f - k);                       // bursts out, slows at the top
            curl = 0f;
        }
        else if (t < riseTime + closeTime)
        {
            rise = 1f;
            curl = Mathf.SmoothStep(0f, 1f, (t - riseTime) / closeTime);
        }
        else if (t < riseTime + closeTime + holdTime)
        {
            rise = 1f;
            curl = 1f;
        }
        else
        {
            float k = (t - riseTime - closeTime - holdTime) / sinkTime;
            rise = 1f - k * k;                                       // melts back, faster and faster
            curl = 1f - k * 0.4f;
        }

        // Swaying a little while it is out: water, not bone
        float sway = Mathf.Sin(clock * 9f) * 3f * rise;
        hand.localPosition = Vector3.down * hiddenDepth * (1f - rise);
        hand.localRotation = Quaternion.Euler(sway - 8f * curl, 0f, Mathf.Sin(clock * 6f) * 2f);
        for (int i = 0; i < fingers.Count; i++)
        {
            float bend = Mathf.Lerp(openCurl, closedCurl, curl) + Mathf.Sin(clock * 11f + i) * 4f;
            float spread = fingerSpread[i] * Mathf.Lerp(1f, 0.25f, curl);
            fingers[i].localRotation = Quaternion.Euler(bend, 0f, spread);
        }

        if (block == null) block = new MaterialPropertyBlock();
        foreach (Renderer r in renderers)
        {
            r.GetPropertyBlock(block);
            block.SetFloat("_WaterTime", clock);
            block.SetFloat("_GroundY", Application.isPlaying ? groundY : transform.position.y);
            r.SetPropertyBlock(block);
        }
    }

    // ---------- Shape ----------

    void ReleaseMeshes()
    {
        foreach (Mesh m in meshes) Release(m);
        meshes.Clear();
    }

    void Clear()
    {
        ReleaseMeshes();
        renderers.Clear();
        fingers.Clear();
        fingerSpread.Clear();
        Transform old = transform.Find("Hand");
        if (old != null) Release(old.gameObject);
        hand = null;
    }

    static void Release(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }

    void Build()
    {
        Clear();
        hand = NewPart("Hand", transform, Vector3.zero);

        // Arm rising out of the sand, leaning forward, then a flat wide palm
        AddTube(hand, new[]
        {
            new Vector3(0f, -1.6f, -0.1f), new Vector3(0f, 0f, 0f), new Vector3(0f, 0.55f, 0.08f),
            new Vector3(0f, 0.95f, 0.2f), new Vector3(0f, 1.2f, 0.3f), new Vector3(0f, 1.45f, 0.38f),
            new Vector3(0f, 1.56f, 0.4f)
        }, new[]
        {
            new Vector2(0.5f, 0.5f), new Vector2(0.36f, 0.36f), new Vector2(0.28f, 0.27f),
            new Vector2(0.27f, 0.23f), new Vector2(0.46f, 0.21f), new Vector2(0.5f, 0.19f),
            new Vector2(0.36f, 0.11f)
        });

        // Four long hooked fingers along the top of the palm (middle ones longer)
        float[] xs = { -0.36f, -0.12f, 0.12f, 0.36f };
        float[] lengths = { 1.2f, 1.5f, 1.45f, 1.15f };
        float[] spreads = { 1.6f, 0.5f, -0.5f, -1.6f };
        for (int i = 0; i < xs.Length; i++)
        {
            Transform knuckle = NewPart("Finger" + i, hand, new Vector3(xs[i], 1.5f, 0.4f));
            AddFinger(knuckle, lengths[i], 0.1f);
            fingers.Add(knuckle);
            fingerSpread.Add(spreads[i] * openSpread / 1.6f);
        }

        // Thumb, on the side, hooking inwards
        Transform thumb = NewPart("Thumb", hand, new Vector3(0.48f, 1.15f, 0.34f));
        thumb.localRotation = Quaternion.Euler(0f, -50f, -35f);
        Transform thumbJoint = NewPart("ThumbJoint", thumb, Vector3.zero);
        AddFinger(thumbJoint, 1f, 0.11f);
        fingers.Add(thumbJoint);
        fingerSpread.Add(0f);
    }

    Transform NewPart(string name, Transform parent, Vector3 position)
    {
        var go = new GameObject(name);
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        return go.transform;
    }

    // A finger: up, then curving forward into a sharp hook
    void AddFinger(Transform knuckle, float length, float radius)
    {
        var points = new[]
        {
            new Vector3(0f, -0.05f, 0f), new Vector3(0f, 0.3f, 0.04f), new Vector3(0f, 0.55f, 0.16f),
            new Vector3(0f, 0.72f, 0.38f), new Vector3(0f, 0.74f, 0.58f), new Vector3(0f, 0.62f, 0.74f)
        };
        for (int i = 0; i < points.Length; i++) points[i] *= length;
        var radii = new[]
        {
            Vector2.one * radius, Vector2.one * radius * 0.95f, Vector2.one * radius * 0.85f,
            Vector2.one * radius * 0.65f, Vector2.one * radius * 0.35f, Vector2.zero
        };
        AddTube(knuckle, points, radii);
    }

    // Tapered tube through the points (elliptic rings: x and z radius); a zero radius closes it
    void AddTube(Transform parent, Vector3[] points, Vector2[] radii)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        int n = Mathf.Max(3, sides);
        for (int p = 0; p < points.Length; p++)
        {
            Vector3 forward = (points[Mathf.Min(p + 1, points.Length - 1)] - points[Mathf.Max(p - 1, 0)]).normalized;
            Vector3 side = Vector3.Cross(forward, Vector3.forward).sqrMagnitude > 0.01f
                ? Vector3.Cross(Vector3.forward, forward).normalized : Vector3.right;
            Vector3 front = Vector3.Cross(side, forward).normalized;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                vertices.Add(points[p] + side * Mathf.Cos(a) * radii[p].x + front * Mathf.Sin(a) * radii[p].y);
            }
        }
        for (int p = 0; p < points.Length - 1; p++)
            for (int i = 0; i < n; i++)
            {
                int a = p * n + i, b = p * n + (i + 1) % n, c = a + n, d = b + n;
                triangles.AddRange(new[] { a, c, b, b, c, d });
            }
        // Close the bottom (only seen if the sand ever opens)
        int centre = vertices.Count;
        vertices.Add(points[0]);
        for (int i = 0; i < n; i++) triangles.AddRange(new[] { centre, i, (i + 1) % n });

        var mesh = new Mesh { name = "WaterClawPart" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        meshes.Add(mesh);

        var go = new GameObject("Mesh");
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderers.Add(renderer);
    }
}
