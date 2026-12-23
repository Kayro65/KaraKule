using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dead Space inspired floor holographic path locator activated with [V].
/// Guides the player through station corridors & stairs toward the current active objective.
/// </summary>
public class WayfinderLocator : MonoBehaviour
{
    public static WayfinderLocator Instance { get; private set; }

    private LineRenderer lineRenderer;
    private Material beamMaterial;
    private float activeTimer = 0f;
    private const float DisplayDuration = 3.0f;
    private readonly List<Vector3> cachedPoints = new List<Vector3>();

    private struct Node
    {
        public Vector3 pos;
        public int[] neighbors;
    }

    // Walkable corridor spine waypoints matching OutdoorsScene geometry
    private static readonly Node[] CorridorNodes =
    {
        new Node { pos = new Vector3(4.3f, 0.35f, 18.0f), neighbors = new[] { 1 } },                // 0: Start corridor
        new Node { pos = new Vector3(4.3f, 0.35f, 31.0f), neighbors = new[] { 0, 2 } },             // 1: Before yellow gate
        new Node { pos = new Vector3(4.3f, 0.35f, 46.5f), neighbors = new[] { 1, 3, 7, 13 } },      // 2: Central 4-Way Hub
        // West wing -> Medbay & West Upper Stairs
        new Node { pos = new Vector3(-7.5f, 0.35f, 46.6f), neighbors = new[] { 2, 4, 5, 19 } },     // 3: West Door Hall
        new Node { pos = new Vector3(-8.5f, 0.35f, 54.0f), neighbors = new[] { 3, 6 } },            // 4: NW Store Hall
        new Node { pos = new Vector3(-7.5f, 0.35f, 39.5f), neighbors = new[] { 3 } },               // 5: Medbay
        new Node { pos = new Vector3(-13.5f, 0.35f, 54.5f), neighbors = new[] { 4 } },              // 6: NW Crate Corner
        // North wing -> Generator & Control Room
        new Node { pos = new Vector3(4.3f, 0.35f, 60.0f), neighbors = new[] { 2, 8 } },             // 7: North Hall South
        new Node { pos = new Vector3(4.3f, 0.35f, 75.5f), neighbors = new[] { 7, 9 } },             // 8: North Hall North
        new Node { pos = new Vector3(-4.0f, 0.35f, 79.5f), neighbors = new[] { 8, 10 } },           // 9: North Corner West
        new Node { pos = new Vector3(-13.5f, 0.35f, 78.5f), neighbors = new[] { 9, 11 } },          // 10: Generator Hall
        new Node { pos = new Vector3(-20.5f, 0.35f, 76.5f), neighbors = new[] { 10, 12 } },         // 11: Control Room Door
        new Node { pos = new Vector3(-26.5f, 0.35f, 76.5f), neighbors = new[] { 11 } },             // 12: Control Room Inside
        // East wing -> Blue Card, Hangar, Cooling
        new Node { pos = new Vector3(13.2f, 0.36f, 46.6f), neighbors = new[] { 2, 14 } },           // 13: East Incline Bottom
        new Node { pos = new Vector3(19.6f, 3.22f, 46.6f), neighbors = new[] { 13, 15 } },          // 14: East Incline Top
        new Node { pos = new Vector3(31.5f, 3.22f, 46.6f), neighbors = new[] { 14, 16, 17 } },      // 15: East Tee
        new Node { pos = new Vector3(34.0f, 3.22f, 35.5f), neighbors = new[] { 15 } },              // 16: East Hangar Deadend
        new Node { pos = new Vector3(34.0f, 3.22f, 62.0f), neighbors = new[] { 15, 18 } },          // 17: East Passthrough
        new Node { pos = new Vector3(32.5f, 3.22f, 74.5f), neighbors = new[] { 17 } },              // 18: Cooling Room
        // West Upper -> Escape Pod
        new Node { pos = new Vector3(-11.5f, 0.32f, 46.65f), neighbors = new[] { 3, 20 } },         // 19: West Incline Bottom
        new Node { pos = new Vector3(-21.2f, 6.32f, 46.65f), neighbors = new[] { 19, 21 } },        // 20: West Incline Top
        new Node { pos = new Vector3(-32.5f, 6.32f, 43.0f), neighbors = new[] { 20, 22 } },         // 21: West Upper Hall
        new Node { pos = new Vector3(-35.5f, 6.32f, 29.0f), neighbors = new[] { 21 } }              // 22: Escape Pod Hangar
    };

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        SetupLineRenderer();
    }

    private void SetupLineRenderer()
    {
        lineRenderer = gameObject.AddComponent<LineRenderer>();
        lineRenderer.enabled = false;
        lineRenderer.useWorldSpace = true;
        lineRenderer.numCapVertices = 4;
        lineRenderer.numCornerVertices = 4;
        lineRenderer.startWidth = 0.085f;
        lineRenderer.endWidth = 0.045f;
        lineRenderer.textureMode = LineTextureMode.Stretch;

        var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
        beamMaterial = new Material(sh);
        lineRenderer.sharedMaterial = beamMaterial;
    }

    public void PulseToCurrentObjective(Transform player)
    {
        if (player == null) return;
        if (!TryGetCurrentTargetPosition(out Vector3 targetPos, out string targetLabel))
            return;

        BuildFloorPath(player.position, targetPos);
        if (cachedPoints.Count < 2) return;

        lineRenderer.positionCount = cachedPoints.Count;
        lineRenderer.SetPositions(cachedPoints.ToArray());
        lineRenderer.enabled = true;
        activeTimer = DisplayDuration;

        AudioDirector.Instance?.PlayWayfinderPulse();
        GameHUDController.Instance?.ShowToast($"Yol İzi: {targetLabel}", Palette.CyanAccent);
    }

    private void Update()
    {
        if (activeTimer <= 0f) return;
        activeTimer -= Time.deltaTime;
        if (activeTimer <= 0f)
        {
            lineRenderer.enabled = false;
            return;
        }

        float norm = activeTimer / DisplayDuration;
        float alpha = norm < 0.25f ? norm / 0.25f : 1f;
        float pulse = 0.72f + 0.28f * Mathf.Sin(Time.time * 9f);
        Color startCol = new Color(0.28f, 0.85f, 1.0f, 0.92f * alpha * pulse);
        Color endCol = new Color(0.95f, 0.65f, 0.25f, 0.96f * alpha);

        lineRenderer.startColor = startCol;
        lineRenderer.endColor = endCol;
    }

    private bool TryGetCurrentTargetPosition(out Vector3 targetPos, out string label)
    {
        targetPos = Vector3.zero;
        label = "";

        var pg = PowerGridSystem.Instance;
        var inv = PlayerInventory.Instance;
        var keys = FindFirstObjectByType<PlayerKeycards>();
        if (pg == null) return false;

        if (pg.IsPodReadyToBoard || pg.IsCountdownActive)
        {
            var pod = FindFirstObjectByType<EscapePodController>();
            if (pod != null) { targetPos = pod.transform.position; label = "Kaçış Kapsülü"; return true; }
        }

        if (!pg.IsYellowGateOpened)
        {
            if (keys == null || !keys.HasKeycard("GuvenlikKarti"))
            {
                var card = GameObject.Find("Card_GateYellow");
                if (card != null) { targetPos = card.transform.position; label = "Sarı Güvenlik Kartı"; return true; }
            }
            var term = GameObject.Find("Gate Access Machine");
            if (term != null) { targetPos = term.transform.position; label = "Sektör A Çıkış Terminali"; return true; }
        }

        if (!pg.IsMainPowerOn)
        {
            if (inv == null || !inv.HasItem("Kablo"))
            {
                var go = GameObject.Find("Pickup_Cable");
                if (go != null && go.activeInHierarchy) { targetPos = go.transform.position; label = "Yüksek Voltaj Kablosu"; return true; }
            }
            if (inv == null || !inv.HasItem("GucHucresi"))
            {
                var cell = GameObject.Find("Pickup_PowerCell");
                if (inv == null || !inv.HasItem("PasliAnahtar"))
                {
                    var key = GameObject.Find("Pickup_RustyKey");
                    if (key != null && key.activeInHierarchy) { targetPos = key.transform.position; label = "Revir Anahtarı"; return true; }
                }
                if (cell != null && cell.activeInHierarchy) { targetPos = cell.transform.position; label = "Güç Çekirdeği Pili"; return true; }
            }
            if (inv == null || !inv.HasItem("AktarmaDislisi"))
            {
                var gear = GameObject.Find("Pickup_Gear");
                if (gear != null && gear.activeInHierarchy) { targetPos = gear.transform.position; label = "Aktarma Dişlisi"; return true; }
            }
            var gen = FindFirstObjectByType<GeneratorConsole>();
            if (gen != null) { targetPos = gen.transform.position; label = "Ana Jeneratör"; return true; }
        }

        if (keys == null || !keys.HasKeycard("KirmiziKart"))
        {
            var red = GameObject.Find("Card_RedCommand");
            if (red != null) { targetPos = red.transform.position; label = "Kırmızı Komuta Kartı"; return true; }
        }

        if (!pg.IsCoolingPressurized || inv == null || !inv.HasItem("KapsulCipi"))
        {
            if (keys == null || !keys.HasKeycard("MaviKart"))
            {
                var blue = GameObject.Find("Card_BlueEast");
                if (blue != null && blue.activeInHierarchy) { targetPos = blue.transform.position; label = "Mavi Güvenlik Kartı"; return true; }
            }
            if (!pg.IsCoolingPressurized && (inv == null || !inv.HasItem("BasincVanasi")))
            {
                var valveItem = GameObject.Find("Pickup_Valve");
                if (valveItem != null && valveItem.activeInHierarchy) { targetPos = valveItem.transform.position; label = "Basınç Vanası"; return true; }
            }
            if (!pg.IsCoolingPressurized)
            {
                var console = FindFirstObjectByType<ValveStation>();
                if (console != null) { targetPos = console.transform.position; label = "Soğutma Basınç Konsolu"; return true; }
            }
            var chip = GameObject.Find("Pickup_LaunchChip");
            if (chip != null && chip.activeInHierarchy) { targetPos = chip.transform.position; label = "Kapsül Başlatma Çipi"; return true; }
        }

        var escapePod = FindFirstObjectByType<EscapePodController>();
        if (escapePod != null) { targetPos = escapePod.transform.position; label = "Kaçış Kapsülü Hangarı"; return true; }
        return false;
    }

    private void BuildFloorPath(Vector3 startPos, Vector3 endPos)
    {
        cachedPoints.Clear();
        int startNode = FindClosestNode(startPos);
        int endNode = FindClosestNode(endPos);

        List<Vector3> rawAnchors = new List<Vector3> { startPos };
        if (startNode >= 0 && endNode >= 0)
        {
            List<int> nodePath = FindShortestNodePath(startNode, endNode);
            for (int i = 0; i < nodePath.Count; i++)
            {
                Vector3 wp = CorridorNodes[nodePath[i]].pos;
                if (i == 0 && Vector3.Distance(startPos, wp) < 2.2f) continue;
                if (i == nodePath.Count - 1 && Vector3.Distance(endPos, wp) < 2.2f) continue;
                rawAnchors.Add(wp);
            }
        }
        rawAnchors.Add(endPos);

        // Subdivide & hug the floor/ramp height via downward raycasts
        for (int s = 0; s < rawAnchors.Count - 1; s++)
        {
            Vector3 a = rawAnchors[s];
            Vector3 b = rawAnchors[s + 1];
            float dist = Vector3.Distance(a, b);
            int steps = Mathf.Max(2, Mathf.CeilToInt(dist / 0.65f));
            for (int k = 0; k < steps; k++)
            {
                if (s > 0 && k == 0) continue;
                float t = k / (float)steps;
                Vector3 pt = Vector3.Lerp(a, b, t);
                cachedPoints.Add(SnapToFloor(pt));
            }
        }
        cachedPoints.Add(SnapToFloor(rawAnchors[rawAnchors.Count - 1]));
    }

    private static Vector3 SnapToFloor(Vector3 pt)
    {
        if (Physics.Raycast(pt + Vector3.up * 1.4f, Vector3.down, out RaycastHit hit, 3.2f, 1 << 6, QueryTriggerInteraction.Ignore))
            return hit.point + Vector3.up * 0.14f;
        return pt + Vector3.up * 0.14f;
    }

    private static int FindClosestNode(Vector3 pos)
    {
        int best = -1;
        float bestScore = float.MaxValue;
        for (int i = 0; i < CorridorNodes.Length; i++)
        {
            float dy = Mathf.Abs(CorridorNodes[i].pos.y - pos.y);
            float d = Vector3.Distance(CorridorNodes[i].pos, pos) + dy * 1.5f;
            if (d < bestScore)
            {
                bestScore = d;
                best = i;
            }
        }
        return best;
    }

    private static List<int> FindShortestNodePath(int start, int goal)
    {
        int n = CorridorNodes.Length;
        float[] dist = new float[n];
        int[] prev = new int[n];
        bool[] visited = new bool[n];
        for (int i = 0; i < n; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
        dist[start] = 0f;

        for (int iter = 0; iter < n; iter++)
        {
            int u = -1;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (!visited[i] && dist[i] < best) { best = dist[i]; u = i; }
            }
            if (u == -1 || u == goal) break;
            visited[u] = true;

            foreach (int v in CorridorNodes[u].neighbors)
            {
                float w = Vector3.Distance(CorridorNodes[u].pos, CorridorNodes[v].pos);
                if (dist[u] + w < dist[v])
                {
                    dist[v] = dist[u] + w;
                    prev[v] = u;
                }
            }
        }

        var path = new List<int>();
        for (int cur = goal; cur != -1; cur = prev[cur])
            path.Add(cur);
        path.Reverse();
        return path;
    }
}
