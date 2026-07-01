using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public class RandomizedPrimsGenerator : MonoBehaviour
{
    [Header("Prefab")]
    public GameObject cellPrefab;

    [Header("Grid")]
    public int width = 20;
    public int height = 20;

    [Header("Spacing")]
    public float spacingX = 1f;
    public float spacingZ = 1f;

    [Header("Blocked Cells")]
    [Range(0f, 1f)]
    public float blockedChance = 0.1f;
    public float blockedHeight = 1f;
    public Color blockedColor = Color.red;

    [Header("Prim Setup")]
    public Vector2Int startPosition = Vector2Int.zero;
    public bool randomStart = true;
    public float stepDelay = 0.01f;

    [Header("Visuals")]
    public Color carvedColor = new Color(0.75f, 0.9f, 1f);
    public Color uncarvedColor = Color.white;

    [Header("Carve Floor Animation")]
    public bool animateCarveFloor = true;
    [Min(0f)] public float carveLiftHeight = 0.25f;
    [Min(0f)] public float carveLiftDuration = 0.06f;
    [Min(0f)] public float carveSlamDuration = 0.08f;

    [Header("Stats GUI")]
    public bool showStatsGUI = true;
    public Vector2 statsGuiPosition = new Vector2(10f, 10f);
    public Vector2 statsGuiSize = new Vector2(340f, 230f);

    private Cell[,] grid;
    private bool isCarving;
    private int totalCells;
    private int blockedCells;
    private int walkableCells;
    private int carvedCells;
    private int frontierCount;
    private int edgesProcessed;
    private Vector2Int currentCellPosition;
    private bool hasCurrentCell;
    private readonly Dictionary<Transform, Coroutine> activeFloorAnimations = new Dictionary<Transform, Coroutine>();

    private static readonly Vector2Int[] Directions =
    {
        Vector2Int.up,
        Vector2Int.down,
        Vector2Int.left,
        Vector2Int.right
    };

    private class Cell
    {
        public Transform floor;

        public GameObject north;
        public GameObject south;
        public GameObject east;
        public GameObject west;

        public bool carved;
        public bool blocked;
        public Vector2Int pos;
    }

    private struct FrontierEdge
    {
        public Vector2Int from;
        public Vector2Int to;

        public FrontierEdge(Vector2Int from, Vector2Int to)
        {
            this.from = from;
            this.to = to;
        }
    }

    public void GenerateGrid()
    {
        StopAllCoroutines();
        isCarving = false;
        ResetStatsState();

        Clear();

        grid = new Cell[width, height];
        totalCells = Mathf.Max(0, width) * Mathf.Max(0, height);

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
                grid[x, y] = CreateCell(x, y);
        }

        SetupBlockedCells();
    }

    public void StartCarving()
    {
        if (grid == null)
        {
            Debug.LogWarning("Grid is null. Generate first.");
            return;
        }

        StopAllCoroutines();
        StartCoroutine(CarveRoutine());
    }

    public void ResetGridVisuals()
    {
        if (grid == null)
            return;

        StopAllCoroutines();
        isCarving = false;
        carvedCells = 0;
        frontierCount = 0;
        edgesProcessed = 0;
        hasCurrentCell = false;

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                Cell c = grid[x, y];
                if (c == null)
                    continue;

                c.carved = false;

                if (c.north != null) c.north.SetActive(true);
                if (c.south != null) c.south.SetActive(true);
                if (c.east != null) c.east.SetActive(true);
                if (c.west != null) c.west.SetActive(true);

                if (c.floor != null)
                    c.floor.localPosition = Vector3.zero;

                if (c.blocked)
                    ApplyBlockedVisual(c);
                else
                    SetFloorColor(c, uncarvedColor);
            }
        }
    }

    IEnumerator CarveRoutine()
    {
        isCarving = true;
        frontierCount = 0;
        edgesProcessed = 0;
        hasCurrentCell = false;

        Vector2Int preferredStart = randomStart
            ? new Vector2Int(Random.Range(0, width), Random.Range(0, height))
            : ClampToGrid(startPosition);

        if (!TryGetWalkableStart(preferredStart, out Vector2Int start))
        {
            Debug.LogWarning("No walkable cells available for carving.");
            isCarving = false;
            yield break;
        }

        List<FrontierEdge> frontier = new List<FrontierEdge>(Mathf.Max(8, walkableCells));

        CarveCell(start);
        currentCellPosition = start;
        hasCurrentCell = true;
        AddFrontierEdgesFrom(start, frontier);

        while (frontier.Count > 0)
        {
            int pickIndex = Random.Range(0, frontier.Count);
            FrontierEdge edge = frontier[pickIndex];
            frontier[pickIndex] = frontier[frontier.Count - 1];
            frontier.RemoveAt(frontier.Count - 1);

            frontierCount = frontier.Count;
            edgesProcessed++;

            if (!CanWalk(edge.to))
                continue;

            if (grid[edge.to.x, edge.to.y].carved)
                continue;

            CarvePassage(edge.from, edge.to);
            CarveCell(edge.to);
            currentCellPosition = edge.to;
            hasCurrentCell = true;

            AddFrontierEdgesFrom(edge.to, frontier);
            frontierCount = frontier.Count;

            if (stepDelay > 0f)
                yield return new WaitForSeconds(stepDelay);
        }

        isCarving = false;
        hasCurrentCell = false;
    }

    void AddFrontierEdgesFrom(Vector2Int carved, List<FrontierEdge> frontier)
    {
        for (int i = 0; i < Directions.Length; i++)
        {
            Vector2Int neighbor = carved + Directions[i];
            if (!CanWalk(neighbor))
                continue;

            if (grid[neighbor.x, neighbor.y].carved)
                continue;

            frontier.Add(new FrontierEdge(carved, neighbor));
        }
    }

    void CarvePassage(Vector2Int from, Vector2Int to)
    {
        Cell a = grid[from.x, from.y];
        Cell b = grid[to.x, to.y];

        Vector2Int d = to - from;

        if (d == Vector2Int.up)
        {
            if (a.north != null) a.north.SetActive(false);
            if (b.south != null) b.south.SetActive(false);
            return;
        }

        if (d == Vector2Int.down)
        {
            if (a.south != null) a.south.SetActive(false);
            if (b.north != null) b.north.SetActive(false);
            return;
        }

        if (d == Vector2Int.right)
        {
            if (a.east != null) a.east.SetActive(false);
            if (b.west != null) b.west.SetActive(false);
            return;
        }

        if (d == Vector2Int.left)
        {
            if (a.west != null) a.west.SetActive(false);
            if (b.east != null) b.east.SetActive(false);
        }
    }

    void CarveCell(Vector2Int p)
    {
        if (!CanWalk(p))
            return;

        Cell c = grid[p.x, p.y];
        if (!c.carved)
            carvedCells++;

        c.carved = true;
        SetFloorColor(c, carvedColor);

        if (animateCarveFloor && c.floor != null)
            PlayCarveFloorAnimation(c.floor, Vector3.zero);
    }

    void PlayCarveFloorAnimation(Transform floor, Vector3 baseLocalPosition)
    {
        if (floor == null)
            return;

        if (activeFloorAnimations.TryGetValue(floor, out Coroutine running) && running != null)
            StopCoroutine(running);

        Coroutine routine = StartCoroutine(AnimateFloorLiftAndSlam(floor, baseLocalPosition));
        activeFloorAnimations[floor] = routine;
    }

    IEnumerator AnimateFloorLiftAndSlam(Transform floor, Vector3 baseLocalPosition)
    {
        float liftDuration = Mathf.Max(0f, carveLiftDuration);
        float slamDuration = Mathf.Max(0f, carveSlamDuration);
        float liftHeight = Mathf.Max(0f, carveLiftHeight);

        Vector3 liftTarget = baseLocalPosition + new Vector3(0f, liftHeight, 0f);

        if (liftDuration <= 0f && slamDuration <= 0f)
        {
            floor.localPosition = baseLocalPosition;
            activeFloorAnimations.Remove(floor);
            yield break;
        }

        float t = 0f;
        while (t < liftDuration)
        {
            t += Time.deltaTime;
            float alpha = liftDuration > 0f ? Mathf.Clamp01(t / liftDuration) : 1f;
            alpha = 1f - Mathf.Pow(1f - alpha, 2f);
            floor.localPosition = Vector3.LerpUnclamped(baseLocalPosition, liftTarget, alpha);
            yield return null;
        }

        floor.localPosition = liftTarget;

        t = 0f;
        while (t < slamDuration)
        {
            t += Time.deltaTime;
            float alpha = slamDuration > 0f ? Mathf.Clamp01(t / slamDuration) : 1f;
            alpha = alpha * alpha;
            floor.localPosition = Vector3.LerpUnclamped(liftTarget, baseLocalPosition, alpha);
            yield return null;
        }

        floor.localPosition = baseLocalPosition;
        activeFloorAnimations.Remove(floor);
    }

    void SetFloorColor(Cell c, Color color)
    {
        if (c == null || c.floor == null)
            return;

        Renderer renderer = c.floor.GetComponent<Renderer>();
        if (renderer != null)
            renderer.material.color = color;
    }

    Cell CreateCell(int x, int y)
    {
        GameObject obj = Instantiate(cellPrefab, transform);

        obj.name = $"Cell {x},{y}";
        obj.transform.localPosition = new Vector3(x * spacingX, 0f, y * spacingZ);

        Cell cell = new Cell
        {
            pos = new Vector2Int(x, y),
            floor = obj.transform.Find("Floor")
        };

        Transform north = obj.transform.Find("North Wall");
        Transform south = obj.transform.Find("South Wall");
        Transform east = obj.transform.Find("East Wall");
        Transform west = obj.transform.Find("West Wall");

        cell.north = north != null ? north.gameObject : null;
        cell.south = south != null ? south.gameObject : null;
        cell.east = east != null ? east.gameObject : null;
        cell.west = west != null ? west.gameObject : null;

        SetFloorColor(cell, uncarvedColor);

        return cell;
    }

    void SetupBlockedCells()
    {
        blockedCells = 0;

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                Cell c = grid[x, y];
                if (c == null)
                    continue;

                c.blocked = false;

                if (Random.value < blockedChance && c.pos != ClampToGrid(startPosition))
                {
                    c.blocked = true;
                    blockedCells++;
                    ApplyBlockedVisual(c);
                }
            }
        }

        walkableCells = Mathf.Max(0, totalCells - blockedCells);
    }

    void ApplyBlockedVisual(Cell c)
    {
        if (c == null)
            return;

        if (c.floor != null)
            c.floor.localPosition = new Vector3(0f, blockedHeight, 0f);

        SetFloorColor(c, blockedColor);
    }

    bool TryGetWalkableStart(Vector2Int preferredStart, out Vector2Int start)
    {
        preferredStart = ClampToGrid(preferredStart);
        if (CanWalk(preferredStart))
        {
            start = preferredStart;
            return true;
        }

        List<Vector2Int> walkable = new List<Vector2Int>();
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                Vector2Int p = new Vector2Int(x, y);
                if (CanWalk(p))
                    walkable.Add(p);
            }
        }

        if (walkable.Count == 0)
        {
            start = Vector2Int.zero;
            return false;
        }

        start = walkable[Random.Range(0, walkable.Count)];
        return true;
    }

    Vector2Int ClampToGrid(Vector2Int p)
    {
        int clampedX = Mathf.Clamp(p.x, 0, Mathf.Max(0, width - 1));
        int clampedY = Mathf.Clamp(p.y, 0, Mathf.Max(0, height - 1));
        return new Vector2Int(clampedX, clampedY);
    }

    bool Inside(Vector2Int p)
    {
        return p.x >= 0 && p.y >= 0 && p.x < width && p.y < height;
    }

    bool IsBlocked(Vector2Int p)
    {
        return grid[p.x, p.y].blocked;
    }

    bool CanWalk(Vector2Int p)
    {
        return Inside(p) && !IsBlocked(p);
    }

    void ResetStatsState()
    {
        totalCells = 0;
        blockedCells = 0;
        walkableCells = 0;
        carvedCells = 0;
        frontierCount = 0;
        edgesProcessed = 0;
        hasCurrentCell = false;
    }

    void OnGUI()
    {
        if (!showStatsGUI)
            return;

        Rect panelRect = new Rect(statsGuiPosition.x, statsGuiPosition.y, statsGuiSize.x, statsGuiSize.y);
        GUILayout.BeginArea(panelRect, GUI.skin.box);
        GUILayout.Label("Prim Maze Stats", GUI.skin.label);

        StringBuilder sb = new StringBuilder(256);
        float carvedRatio = walkableCells > 0 ? (float)carvedCells / walkableCells : 0f;

        sb.AppendLine("Status: " + (isCarving ? "Carving" : "Idle"));
        sb.AppendLine("Cells: " + totalCells + " total | " + walkableCells + " walkable | " + blockedCells + " blocked");
        sb.AppendLine("Carved: " + carvedCells + " / " + walkableCells + " (" + (carvedRatio * 100f).ToString("F1") + "%)");
        sb.AppendLine("Frontier Edges: " + frontierCount);
        sb.AppendLine("Processed Edges: " + edgesProcessed);

        if (hasCurrentCell)
            sb.AppendLine("Current Cell: (" + currentCellPosition.x + ", " + currentCellPosition.y + ")");

        GUILayout.Label(sb.ToString(), GUI.skin.label);
        GUILayout.EndArea();
    }

    void Clear()
    {
        activeFloorAnimations.Clear();

        for (int i = transform.childCount - 1; i >= 0; i--)
            DestroyImmediate(transform.GetChild(i).gameObject);
    }
}
