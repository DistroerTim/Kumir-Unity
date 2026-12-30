using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Persistent, distance-sampled wheel tread on the horizontal board.</summary>
public sealed class RobotWheelTrail : MonoBehaviour
{
    [SerializeField] private bool trailEnabled = true;
    [SerializeField, Min(.01f)] private float treadSpacing = .22f;
    [SerializeField, Min(.01f)] private float wheelWidth = .32f;
    [SerializeField, Min(0)] private float surfaceOffset = .015f;
    [SerializeField] private Color treadColor = new Color(.12f, .12f, .12f, .8f);
    [SerializeField] private Material treadMaterial;
    [SerializeField, Min(100)] private int maxStamps = 20000;

    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<int> triangles = new List<int>();
    private Mesh mesh;
    private Material ownedMaterial;
    private GameObject surface;
    private Vector3 previous;
    private float remaining;
    private float height;
    private bool moving, dirty;
    private int stamps;

    private void Awake()
    {
        surface = new GameObject("Robot wheel trail", typeof(MeshFilter), typeof(MeshRenderer));
        // World space keeps old marks in place when the robot moves or teleports.
        surface.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        mesh = new Mesh { name = "Wheel tread mesh", indexFormat = IndexFormat.UInt32 };
        mesh.MarkDynamic();
        surface.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = surface.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        if (treadMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                ownedMaterial = new Material(shader);
                if (ownedMaterial.HasProperty("_BaseColor")) ownedMaterial.SetColor("_BaseColor", treadColor);
                if (ownedMaterial.HasProperty("_Color")) ownedMaterial.SetColor("_Color", treadColor);
                if (ownedMaterial.HasProperty("_Cull")) ownedMaterial.SetFloat("_Cull", 0);
                renderer.sharedMaterial = ownedMaterial;
            }
        }
        else renderer.sharedMaterial = treadMaterial;
    }

    public void BeginMove(Vector3 position, float groundHeight)
    {
        previous = position;
        height = groundHeight + surfaceOffset;
        remaining = 0;
        moving = trailEnabled;
    }

    private void LateUpdate()
    {
        if (moving) Sample(transform.position);
        Upload();
    }

    public void EndMove(Vector3 position)
    {
        if (moving) Sample(position);
        moving = false;
        Upload();
    }

    public void StopSampling() => moving = false;

    public void ClearTrail()
    {
        moving = false;
        vertices.Clear();
        triangles.Clear();
        stamps = 0;
        dirty = false;
        if (mesh != null) mesh.Clear();
    }

    private void Sample(Vector3 position)
    {
        Vector3 delta = position - previous;
        delta.y = 0;
        float distance = delta.magnitude;
        if (distance < .00001f) return;
        Vector3 direction = delta / distance;
        float spacing = Mathf.Max(.01f, treadSpacing);
        float offset = remaining;
        while (offset <= distance && stamps < maxStamps)
        {
            Vector3 center = previous + direction * offset;
            center.y = height;
            Stamp(center, direction, spacing);
            offset += spacing;
        }
        remaining = Mathf.Max(0, offset - distance);
        previous = position;
    }

    private void Stamp(Vector3 center, Vector3 forward, float spacing)
    {
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        float half = wheelWidth * .5f;
        // Two angled tread blocks leave a narrow groove down the center.
        AddBlock(center - right * half * .53f, (right * .88f + forward * .48f).normalized, half * .43f, spacing * .27f);
        AddBlock(center + right * half * .53f, (right * .88f - forward * .48f).normalized, half * .43f, spacing * .27f);
        stamps++;
        dirty = true;
    }

    private void AddBlock(Vector3 center, Vector3 across, float width, float length)
    {
        Vector3 along = Vector3.Cross(across, Vector3.up);
        int i = vertices.Count;
        vertices.Add(center - across * width - along * length);
        vertices.Add(center - across * width + along * length);
        vertices.Add(center + across * width + along * length);
        vertices.Add(center + across * width - along * length);
        triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
        triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
    }

    private void Upload()
    {
        if (!dirty || mesh == null) return;
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        dirty = false;
    }

    private void OnDestroy()
    {
        if (surface != null) Destroy(surface);
        if (mesh != null) Destroy(mesh);
        if (ownedMaterial != null) Destroy(ownedMaterial);
    }
}
