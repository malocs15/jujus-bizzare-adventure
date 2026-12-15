using UnityEngine;

// A box whose texture keeps its real size (mansion decor). Unity's cube stretches one texture over
// each face, so a 40 m wall would show 40 m bricks. This rebuilds the cube with texture coordinates
// in metres: walls can be resized freely in the editor, and neighbours line up.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter))]
public class TiledBox : MonoBehaviour
{
    public float metresPerTile = 4f;

    static readonly Vector3[] faces = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };

    Mesh mesh;

    void OnEnable() { Build(); }
    void OnValidate() { if (mesh != null) Build(); }
    void OnDestroy() { if (mesh != null) DestroyImmediate(mesh); }

    void Update()
    {
        // Only useful while a wall is being moved or resized in the editor
        if (Application.isPlaying || !transform.hasChanged) return;
        transform.hasChanged = false;
        Build();
    }

    void Build()
    {
        if (mesh == null) mesh = new Mesh { name = "TiledBox", hideFlags = HideFlags.DontSave };

        var vertices = new Vector3[24];
        var normals = new Vector3[24];
        var tangents = new Vector4[24];
        var uvs = new Vector2[24];
        var triangles = new int[36];
        Vector3 size = transform.lossyScale;
        Vector3 origin = Quaternion.Inverse(transform.rotation) * transform.position;

        for (int f = 0; f < 6; f++)
        {
            Vector3 normal = faces[f];
            Vector3 up = Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(up, -normal);

            for (int i = 0; i < 4; i++)   // bottom left, top left, top right, bottom right
            {
                int v = f * 4 + i;
                vertices[v] = (normal + right * (i < 2 ? -1f : 1f) + up * (i == 1 || i == 2 ? 1f : -1f)) * 0.5f;
                normals[v] = normal;
                tangents[v] = new Vector4(right.x, right.y, right.z, -1f);
                Vector3 metres = Vector3.Scale(vertices[v], size) + origin;
                uvs[v] = new Vector2(Vector3.Dot(metres, right), Vector3.Dot(metres, up)) / Mathf.Max(metresPerTile, 0.01f);
            }
            int t = f * 6, first = f * 4;
            triangles[t] = first; triangles[t + 1] = first + 1; triangles[t + 2] = first + 2;
            triangles[t + 3] = first; triangles[t + 4] = first + 2; triangles[t + 5] = first + 3;
        }

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.tangents = tangents;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }
}
