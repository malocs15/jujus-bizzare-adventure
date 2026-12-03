using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The desert ground: a big procedural dune field built from one height function, rebuilt each
// time the scene loads (no heavy mesh asset). The playable areas are zones: inside them the
// ground follows the zone height with small bumps; outside them it rises into real dunes
// (gentle windward slopes, steep slip faces, sharp crests) out to the horizon.
// - Near the playable areas the mesh is fine (1 m) and has colliders; far away it is coarse.
// - Colliders are split per ground type: only the sand part carries SandSurface (Geb, noise,
//   footsteps); rock and oasis ground are silent.
// - Vertex colours tell the DesertSand shader what to draw: R = rock, G = oasis earth.
// SampleHeight gives the ground height anywhere (used in the editor to place the props).
[ExecuteAlways]
public class DesertTerrain : MonoBehaviour
{
    public enum Ground { Sand, Rock, Oasis }

    [Serializable]
    public class Zone
    {
        public string name;
        public Vector2 min;                      // world XZ rectangle (or circle centre when circle)
        public Vector2 max;
        public bool circle;                      // circle of radius max.x around min
        public float height;                     // ground height inside the zone
        public float bumps = 0.6f;               // amplitude of the small hills inside the zone
        public float blend = 12f;                // metres outside the zone to blend into the dunes
        public float priority = 1f;              // wins over overlapping zones (flat pads)
        public Ground ground = Ground.Sand;
        public bool walkable = true;             // gets colliders and fine mesh around it
    }

    // A rocky mesa outside the playable zones (the canyon walls are its cliffs)
    [Serializable]
    public class Plateau
    {
        public string name;
        public Vector2 min;
        public Vector2 max;
        public float height = 10f;               // above the dune base
        public float edge = 4f;                  // width of the slope around it
    }

    [Header("Playable zones")]
    public Zone[] zones;
    public Plateau[] plateaus;

    [Header("Mesh")]
    public Material material;
    public float chunkSize = 64f;
    public float fineStep = 1f;                  // metres between vertices near the playable areas
    public float midStep = 2f;
    public float farStep = 10f;
    public float fineMargin = 20f;               // fine mesh this far around walkable zones
    public float colliderMargin = 12f;           // colliders this far around walkable zones
    public Vector2 detailMin = new Vector2(-128f, -128f);   // mid/fine chunks inside this area
    public Vector2 detailMax = new Vector2(128f, 512f);
    public float farExtent = 500f;                // coarse dunes out to this distance (the fog hides the rest)

    [Header("Dunes")]
    public int seed = 7;
    public float duneHeight = 14f;
    public float duneWavelength = 120f;
    [Range(0.5f, 0.9f)] public float windwardShare = 0.72f;   // share of a dune that is the gentle slope
    public float windAngle = 25f;                // degrees, direction the wind blows towards (XZ)
    public float nearDuneHeight = 0.35f;         // share of duneHeight right at a zone's edge
    public float duneRiseDistance = 60f;         // full duneHeight this far from the zones
    public float hills = 6f;                     // slow large-scale undulation
    public float rimHeight = 3f;                 // the ground always rises this much around the zones
    public float rimWidth = 14f;

    float offX, offZ;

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
        ReleaseMeshes();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.delayCall += () => { if (this != null && !isActiveAndEnabled) Clear(); };
#endif
    }

    void OnValidate()
    {
        // Rebuild in the editor when a value changes (one build per tick, however many changes)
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

    // ---------- Height function ----------

    void Seed()
    {
        var random = new System.Random(seed);
        offX = (float)random.NextDouble() * 1000f;
        offZ = (float)random.NextDouble() * 1000f;
    }

    // Ground height at a world XZ point
    public float SampleHeight(float x, float z)
    {
        Sample(x, z, out float h, out _, out _);
        return h;
    }

    public float SampleHeight(Vector3 p) => SampleHeight(p.x, p.z);

    static float RectDistance(Vector2 min, Vector2 max, float x, float z)
    {
        float dx = Mathf.Max(min.x - x, 0f, x - max.x);
        float dz = Mathf.Max(min.y - z, 0f, z - max.y);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    float ZoneDistance(Zone zone, float x, float z)
    {
        if (zone.circle) return Mathf.Max(0f, new Vector2(x - zone.min.x, z - zone.min.y).magnitude - zone.max.x);
        return RectDistance(zone.min, zone.max, x, z);
    }

    // Height, plus how rocky / oasis-like the ground looks there (vertex colours)
    void Sample(float x, float z, out float height, out float rock, out float oasis)
    {
        float weightSum = 0f, heightSum = 0f, rockSum = 0f, oasisSum = 0f, mask = 0f;
        float baseSum = 0f, baseWeight = 0f, nearest = float.MaxValue;
        float bump = Bumps(x, z);
        if (zones != null)
        {
            foreach (Zone zone in zones)
            {
                float d = ZoneDistance(zone, x, z);
                if (zone.walkable) nearest = Mathf.Min(nearest, d);
                // Base of the dunes: smooth mix of the nearby zone heights
                float bw = 1f / ((d + 8f) * (d + 8f) * (d + 8f));
                baseSum += zone.height * bw;
                baseWeight += bw;

                float w = 1f - Mathf.SmoothStep(0f, 1f, d / Mathf.Max(zone.blend, 0.01f));
                if (w <= 0f) continue;
                mask = Mathf.Max(mask, w);
                float pw = w * zone.priority;
                weightSum += pw;
                heightSum += pw * (zone.height + zone.bumps * bump);
                rockSum += pw * (zone.ground == Ground.Rock ? 1f : 0f);
                oasisSum += pw * (zone.ground == Ground.Oasis ? 1f : 0f);
            }
        }
        float duneBase = baseWeight > 0f ? baseSum / baseWeight : 0f;
        if (nearest == float.MaxValue) nearest = 1000f;

        // Mesas: flat-topped rock, with a little relief on top
        float mesa = 0f, mesaMask = 0f;
        if (plateaus != null)
        {
            foreach (Plateau plateau in plateaus)
            {
                float d = RectDistance(plateau.min, plateau.max, x, z);
                float w = 1f - Mathf.SmoothStep(0f, 1f, d / Mathf.Max(plateau.edge, 0.01f));
                if (w <= mesaMask) continue;
                mesaMask = w;
                mesa = plateau.height * w;
            }
        }

        float rise = Mathf.Lerp(nearDuneHeight, 1f, Mathf.SmoothStep(0f, 1f, nearest / duneRiseDistance));
        float rim = rimHeight * Mathf.SmoothStep(0f, 1f, nearest / rimWidth);
        float dunes = duneBase + mesa + rim * (1f - mesaMask)
                    + Dunes(x, z) * duneHeight * rise * (1f - mesaMask * 0.85f);

        if (weightSum > 0f)
        {
            float play = heightSum / weightSum;
            height = Mathf.Lerp(dunes, play, mask);
            rock = Mathf.Max(rockSum / weightSum * mask, mesaMask * (1f - mask));
            oasis = oasisSum / weightSum * mask;
        }
        else
        {
            height = dunes;
            rock = mesaMask;
            oasis = 0f;
        }
    }

    // Small hills inside the playable zones (-1..1)
    float Bumps(float x, float z)
    {
        float a = Mathf.PerlinNoise(x * 0.06f + offX, z * 0.06f + offZ) * 2f - 1f;
        float b = Mathf.PerlinNoise(x * 0.15f + offZ, z * 0.15f + offX) * 2f - 1f;
        return Mathf.Clamp(a * 0.75f + b * 0.35f, -1f, 1f);
    }

    // 0..~1.3: transverse dunes across the wind, a second smaller set, and slow hills
    float Dunes(float x, float z)
    {
        float angle = windAngle * Mathf.Deg2Rad;
        float along = x * Mathf.Cos(angle) + z * Mathf.Sin(angle);       // with the wind
        float across = -x * Mathf.Sin(angle) + z * Mathf.Cos(angle);
        float main = DuneSet(along, across, duneWavelength, 0f);

        float angle2 = angle + 0.6f;
        float along2 = x * Mathf.Cos(angle2) + z * Mathf.Sin(angle2);
        float across2 = -x * Mathf.Sin(angle2) + z * Mathf.Cos(angle2);
        float small = DuneSet(along2, across2, duneWavelength * 0.42f, 50f);

        float slow = Mathf.PerlinNoise(x * 0.0025f + offZ, z * 0.0025f + offX);
        return main + small * 0.3f + slow * hills / Mathf.Max(duneHeight, 0.01f);
    }

    float DuneSet(float along, float across, float wavelength, float salt)
    {
        // The crests wander: the phase is pushed around by slow noise
        float warp = (Mathf.PerlinNoise(across * 0.006f + offX + salt, along * 0.004f + offZ) - 0.5f) * 1.6f;
        float phase = along / wavelength + warp;
        float ridge = Mathf.Floor(phase);
        float f = phase - ridge;
        float c = windwardShare;
        // Gentle climb on the windward side, short steep slip face, sharp crest
        float profile = f < c ? Smooth(f / c) : Smooth((1f - f) / (1f - c));
        // Each ridge rises and falls along its length: broken, crescent-like crests
        float strength = Mathf.PerlinNoise(across * 0.012f + ridge * 7.31f + salt, ridge * 3.7f + offX);
        strength = Mathf.SmoothStep(0.1f, 1f, strength);
        return profile * strength;
    }

    static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    // Which ground type a walkable point is (collider split)
    Ground GroundAt(float x, float z)
    {
        Ground best = Ground.Sand;
        float bestWeight = 0f;
        if (zones == null) return best;
        foreach (Zone zone in zones)
        {
            if (ZoneDistance(zone, x, z) > 0f) continue;
            if (zone.priority > bestWeight || (zone.priority == bestWeight && zone.ground != Ground.Sand))
            {
                bestWeight = zone.priority;
                best = zone.ground;
            }
        }
        return best;
    }

    float WalkableDistance(Vector2 min, Vector2 max)
    {
        // Distance from a chunk rectangle to the nearest walkable zone
        float best = float.MaxValue;
        if (zones == null) return best;
        foreach (Zone zone in zones)
        {
            if (!zone.walkable) continue;
            Vector2 zmin = zone.circle ? zone.min - Vector2.one * zone.max.x : zone.min;
            Vector2 zmax = zone.circle ? zone.min + Vector2.one * zone.max.x : zone.max;
            float dx = Mathf.Max(zmin.x - max.x, 0f, min.x - zmax.x);
            float dz = Mathf.Max(zmin.y - max.y, 0f, min.y - zmax.y);
            best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz));
        }
        return best;
    }

    // ---------- Mesh building ----------

    void Clear()
    {
        ReleaseMeshes();
        // Every chunk, including leftovers from an earlier build (script reload in the editor)
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child.name.StartsWith("Chunk")) Release(child.gameObject);
        }
    }

    // The meshes are built in code: free them with their chunks
    void ReleaseMeshes()
    {
        foreach (MeshFilter filter in GetComponentsInChildren<MeshFilter>(true)) Release(filter.sharedMesh);
        foreach (MeshCollider collider in GetComponentsInChildren<MeshCollider>(true)) Release(collider.sharedMesh);
    }

    static void Release(UnityEngine.Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }

    public void Build()
    {
        Clear();
        Seed();
        transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        transform.localScale = Vector3.one;

        // Detail area: 64 m chunks, fine or mid resolution
        for (float x = detailMin.x; x < detailMax.x - 0.01f; x += chunkSize)
            for (float z = detailMin.y; z < detailMax.y - 0.01f; z += chunkSize)
            {
                Vector2 min = new Vector2(x, z), max = min + Vector2.one * chunkSize;
                float distance = WalkableDistance(min, max);
                float step = distance <= fineMargin ? fineStep : midStep;
                BuildChunk(min, max, step, distance <= colliderMargin, 4f);
            }

        // Far ring: coarse chunks around the detail area, out to the horizon
        float far = chunkSize * 4f;
        Vector2 outerMin = detailMin - Vector2.one * farExtent;
        Vector2 outerMax = detailMax + Vector2.one * farExtent;
        for (float x = outerMin.x; x < outerMax.x - 0.01f; x += far)
            for (float z = outerMin.y; z < outerMax.y - 0.01f; z += far)
            {
                Vector2 min = new Vector2(x, z), max = min + Vector2.one * far;
                // Cut the part already covered by the detail area into up to 4 strips
                foreach (var piece in Subtract(min, max, detailMin, detailMax))
                    BuildChunk(piece.Item1, piece.Item2, farStep, false, 12f);
            }
    }

    static IEnumerable<Tuple<Vector2, Vector2>> Subtract(Vector2 min, Vector2 max, Vector2 holeMin, Vector2 holeMax)
    {
        bool overlaps = min.x < holeMax.x && max.x > holeMin.x && min.y < holeMax.y && max.y > holeMin.y;
        if (!overlaps)
        {
            yield return Tuple.Create(min, max);
            yield break;
        }
        if (min.x < holeMin.x) yield return Tuple.Create(min, new Vector2(holeMin.x, max.y));
        if (max.x > holeMax.x) yield return Tuple.Create(new Vector2(holeMax.x, min.y), max);
        float x0 = Mathf.Max(min.x, holeMin.x), x1 = Mathf.Min(max.x, holeMax.x);
        if (min.y < holeMin.y) yield return Tuple.Create(new Vector2(x0, min.y), new Vector2(x1, holeMin.y));
        if (max.y > holeMax.y) yield return Tuple.Create(new Vector2(x0, holeMax.y), new Vector2(x1, max.y));
    }

    void BuildChunk(Vector2 min, Vector2 max, float step, bool withCollider, float skirtDepth)
    {
        int nx = Mathf.Max(1, Mathf.RoundToInt((max.x - min.x) / step));
        int nz = Mathf.Max(1, Mathf.RoundToInt((max.y - min.y) / step));
        float sx = (max.x - min.x) / nx, sz = (max.y - min.y) / nz;
        int gridCount = (nx + 1) * (nz + 1);
        int edgeCount = 2 * (nx + nz);

        var vertices = new Vector3[gridCount + edgeCount];
        var normals = new Vector3[vertices.Length];
        var colors = new Color32[vertices.Length];
        var heights = new float[gridCount];

        // Heights with a one-vertex border: the normals come from the neighbours, and the border
        // makes them match the next chunk (same function, same spacing along the edge)
        int bx = nx + 3;
        var border = new float[bx * (nz + 3)];
        for (int j = -1; j <= nz + 1; j++)
            for (int i = -1; i <= nx + 1; i++)
            {
                float x = min.x + i * sx, z = min.y + j * sz;
                bool inside = i >= 0 && i <= nx && j >= 0 && j <= nz;
                float h;
                if (inside)
                {
                    Sample(x, z, out h, out float rock, out float oasis);
                    colors[j * (nx + 1) + i] = new Color32((byte)(rock * 255f), (byte)(oasis * 255f), 0, 255);
                }
                else h = SampleHeight(x, z);
                border[(j + 1) * bx + (i + 1)] = h;
            }
        for (int j = 0; j <= nz; j++)
            for (int i = 0; i <= nx; i++)
            {
                int k = j * (nx + 1) + i, c = (j + 1) * bx + (i + 1);
                float h = border[c];
                heights[k] = h;
                vertices[k] = new Vector3(min.x + i * sx, h, min.y + j * sz);
                float hx = (border[c + 1] - border[c - 1]) / (2f * sx);
                float hz = (border[c + bx] - border[c - bx]) / (2f * sz);
                normals[k] = new Vector3(-hx, 1f, -hz).normalized;
            }

        var triangles = new List<int>(nx * nz * 6 + edgeCount * 6);
        var sandTriangles = withCollider ? new List<int>() : null;
        var hardTriangles = withCollider ? new List<int>() : null;
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                // Split each quad along the diagonal that follows the ground best
                bool flip = Mathf.Abs(heights[a] - heights[d]) > Mathf.Abs(heights[b] - heights[c]);
                AddQuad(triangles, a, b, c, d, flip);
                if (!withCollider) continue;
                Ground ground = GroundAt(min.x + (i + 0.5f) * sx, min.y + (j + 0.5f) * sz);
                AddQuad(ground == Ground.Sand ? sandTriangles : hardTriangles, a, b, c, d, flip);
            }

        // Skirt: a strip hanging down along the border hides the cracks between chunks of
        // different resolutions
        var rim = new List<int>(edgeCount);
        for (int i = 0; i < nx; i++) rim.Add(i);
        for (int j = 0; j < nz; j++) rim.Add(j * (nx + 1) + nx);
        for (int i = nx; i > 0; i--) rim.Add(nz * (nx + 1) + i);
        for (int j = nz; j > 0; j--) rim.Add(j * (nx + 1));
        for (int e = 0; e < rim.Count; e++)
        {
            int top = rim[e];
            int low = gridCount + e;
            vertices[low] = vertices[top] - Vector3.up * skirtDepth;
            normals[low] = normals[top];
            colors[low] = colors[top];
        }
        for (int e = 0; e < rim.Count; e++)
        {
            int t0 = rim[e], t1 = rim[(e + 1) % rim.Count];
            int l0 = gridCount + e, l1 = gridCount + (e + 1) % rim.Count;
            triangles.Add(t0); triangles.Add(t1); triangles.Add(l0);
            triangles.Add(t1); triangles.Add(l1); triangles.Add(l0);
        }

        var mesh = new Mesh { name = "DesertChunk", indexFormat = IndexFormat.UInt32 };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.colors32 = colors;
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();

        var go = new GameObject("Chunk " + min.x + "," + min.y);
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.On;

        if (!withCollider) return;
        AddCollider(go, "Sand", vertices, gridCount, sandTriangles, true);
        AddCollider(go, "Hard", vertices, gridCount, hardTriangles, false);
    }

    static void AddQuad(List<int> list, int a, int b, int c, int d, bool flip)
    {
        if (flip)
        {
            list.Add(a); list.Add(c); list.Add(b);
            list.Add(b); list.Add(c); list.Add(d);
        }
        else
        {
            list.Add(a); list.Add(c); list.Add(d);
            list.Add(a); list.Add(d); list.Add(b);
        }
    }

    static void AddCollider(GameObject parent, string name, Vector3[] vertices, int gridCount, List<int> triangles, bool sand)
    {
        if (triangles.Count == 0) return;
        var mesh = new Mesh { name = "DesertCollider" + name, indexFormat = IndexFormat.UInt32 };
        var grid = new Vector3[gridCount];
        Array.Copy(vertices, grid, gridCount);
        mesh.vertices = grid;
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        var go = new GameObject(name);
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(parent.transform, false);
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        if (sand) go.AddComponent<SandSurface>();
    }


}
