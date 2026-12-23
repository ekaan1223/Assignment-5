using UnityEngine;

/// <summary>
/// The view of one soldier on the ground. It has no size of its own: range and angle come from his EnemyGuard, the same
/// numbers he really sees with, and it stops at walls. Blue = calm, yellow turning red = he is about to be sure, red and longer = alarm.
/// It shows where he sees a standing Bond; crouching behind a low wall Bond is safe inside it too.
/// Every reference is assigned in the Inspector.
/// </summary>
public class GuardViewCone : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    [Tooltip("Bu askerin Enemy Guard'ı. Mesafe ve açı oradan gelir: View Distance, View Angle.")]
    public EnemyGuard guard;
    [Tooltip("Bu objedeki Mesh Filter.")]
    public MeshFilter shape;
    [Tooltip("Bu objedeki Mesh Renderer.")]
    public MeshRenderer shapeRenderer;

    [Header("Look")]
    public Color calmColor = new Color(0f, 0.7f, 1f, 0.2f);
    public Color suspiciousColor = new Color(1f, 0.8f, 0.1f, 0.35f);
    public Color watchOutColor = new Color(1f, 0.5f, 0.1f, 0.3f);
    public Color alertColor = new Color(1f, 0.15f, 0.1f, 0.35f);
    [Tooltip("Yerden yükseklik (metre).")]
    public float lift = 0.06f;
    [Tooltip("Bond bu kadar metreden uzaktaysa çizilmez.")]
    public float showDistance = 45f;
    [Tooltip("Kaç saniyede bir yeniden çizilir.")]
    public float drawInterval = 0.05f;

    private const int ViewSteps = 30;   // inside the view angle
    private const int BackSteps = 12;   // the small circle around him
    private const int Corners = ViewSteps + 1 + BackSteps - 1;
    private const int MaxRings = 5;     // outside the shape follows the ground
    private const float HeadHeight = 1.44f; // the head of a standing Bond

    private Mesh mesh;
    private Vector3[] vertices = new Vector3[1 + Corners * MaxRings];
    private MaterialPropertyBlock block;
    private float timer;
    private int rings;

    private void Start()
    {
        if (guard == null || guard.alarm == null || shape == null || shapeRenderer == null)
        {
            Debug.LogWarning("GuardViewCone: Guard, Shape ve Shape Renderer Inspector'dan atanmalı (Guard'da da Alarm). Görüş alanı çizilmez.", this);
            if (shapeRenderer != null) shapeRenderer.enabled = false;
            enabled = false;
            return;
        }
        block = new MaterialPropertyBlock();
        mesh = new Mesh();
        mesh.name = "ViewCone";
        mesh.MarkDynamic();
        shape.sharedMesh = mesh;
        timer = Random.Range(0f, drawInterval); // not all soldiers in the same frame
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    private void LateUpdate()
    {
        Vector3 toBond = guard.alarm.player.transform.position - guard.transform.position;
        bool isShown = guard.enabled && !guard.IsDown && guard.alarm.isRunning && toBond.sqrMagnitude < showDistance * showDistance;
        shapeRenderer.enabled = isShown;
        if (!isShown) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = drawInterval;

        Draw();
        block.SetColor("_BaseColor", guard.alarm.isAlert ? alertColor : guard.notice > 0f ? Color.Lerp(suspiciousColor, alertColor, guard.notice) : guard.alarm.isWatchOut ? watchOutColor : calmColor);
        shapeRenderer.SetPropertyBlock(block);
    }

    /// <summary>Makes the shape again.</summary>
    public void Draw()
    {
        int wantedRings = guard.walksOnDirt ? MaxRings : 1;
        vertices[0] = Vector3.up * lift;
        for (int i = 0; i < Corners; i++)
        {
            Vector3 direction = Quaternion.Euler(0f, CornerAngle(i), 0f) * guard.transform.forward;
            float reach = Reach(direction, i <= ViewSteps ? guard.CurrentViewDistance : guard.CurrentNearDistance);
            for (int ring = 0; ring < wantedRings; ring++)
            {
                Vector3 place = guard.transform.position + direction * (reach * (ring + 1) / wantedRings);
                if (guard.walksOnDirt) place.y = GroundHeight(place);
                vertices[1 + ring * Corners + i] = transform.InverseTransformPoint(place + Vector3.up * lift);
            }
        }

        if (rings != wantedRings) MakeTriangles(wantedRings);
        else mesh.SetVertices(vertices, 0, 1 + Corners * rings);
        mesh.RecalculateBounds();
    }

    // First the view from left to right, then the circle behind him back to the left.
    private float CornerAngle(int corner)
    {
        float half = guard.viewAngle * 0.5f;
        if (corner <= ViewSteps) return Mathf.Lerp(-half, half, corner / (float)ViewSteps);
        return Mathf.Lerp(half, 360f - half, (corner - ViewSteps) / (float)BackSteps);
    }

    // How far he sees in this direction: to the first wall. Bond himself does not cut the shape.
    private float Reach(Vector3 direction, float distance)
    {
        Vector3 eyes = guard.transform.position + Vector3.up * guard.eyeHeight;
        Vector3 end = guard.transform.position + direction * distance;
        if (guard.walksOnDirt) end.y = GroundHeight(end);
        end.y += HeadHeight;

        // Smoke stops the view like a wall.
        float smoke = guard.alarm.DistanceToSmoke(eyes, end);
        if (smoke < Mathf.Infinity) distance *= Mathf.Clamp01(smoke / Vector3.Distance(eyes, end));

        Vector3 from = eyes;
        for (int i = 0; i < 3; i++)
        {
            RaycastHit hit;
            if (!Physics.Linecast(from, end, out hit, guard.sightLayers, QueryTriggerInteraction.Ignore)) return distance;
            if (!hit.transform.IsChildOf(guard.alarm.player.transform))
            {
                Vector3 flat = hit.point - eyes;
                flat.y = 0f;
                return Mathf.Min(distance, flat.magnitude);
            }
            from = hit.point + (end - eyes).normalized * 0.1f;
        }
        return distance;
    }

    private float GroundHeight(Vector3 place)
    {
        RaycastHit hit;
        if (Physics.Raycast(place + Vector3.up * 3f, Vector3.down, out hit, 8f, guard.sightLayers, QueryTriggerInteraction.Ignore)) return hit.point.y;
        return place.y;
    }

    private void MakeTriangles(int count)
    {
        rings = count;
        int[] triangles = new int[Corners * 3 + Corners * 6 * (rings - 1)];
        int t = 0;
        for (int i = 0; i < Corners; i++)
        {
            int next = (i + 1) % Corners;
            triangles[t++] = 0;
            triangles[t++] = 1 + i;
            triangles[t++] = 1 + next;
            for (int ring = 1; ring < rings; ring++)
            {
                int inside = 1 + (ring - 1) * Corners;
                int outside = 1 + ring * Corners;
                triangles[t++] = inside + i;
                triangles[t++] = outside + i;
                triangles[t++] = outside + next;
                triangles[t++] = inside + i;
                triangles[t++] = outside + next;
                triangles[t++] = inside + next;
            }
        }
        mesh.Clear();
        mesh.SetVertices(vertices, 0, 1 + Corners * rings);
        mesh.SetTriangles(triangles, 0);
    }
}
