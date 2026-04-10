using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BusAway
{

public sealed class BusAwaySourceQueueController
{
    public const float MinimumLaneWidth = 5.8f;
    public const float MinimumLaneDepth = 8.2f;
    private const float LaneWidthPadding = 0.92f;
    private const float LaneDepthPadding = 1.15f;
    private const float RailSidePadding = 0.08f;
    private const float ColumnGap = 0.38f;
    private const float DepthGap = 0.44f;

    private readonly Transform _root;
    private readonly BusAwayWaitingAreaController _waitingArea;
    private readonly BusAwayPassengerPool _pool;
    private readonly int _columnCount;
    private readonly List<SourceGroupRuntime> _groups = new();
    private Transform _laneFloor;
    private Transform _laneRailLeft;
    private Transform _laneRailRight;

    public BusAwaySourceQueueController(Transform parent, Vector3 anchor, BusAwayWaitingAreaController waitingArea,
        BusAwayPassengerPool pool,
        IReadOnlyList<BusAwaySourceGroupData> sourceGroups,
        int rowCount)
    {
        _waitingArea = waitingArea;
        _pool = pool;
        _columnCount = Mathf.Max(1, rowCount);
        _root = new GameObject("BusAwaySourceQueue").transform;
        _root.SetParent(parent);
        _root.position = anchor;

        CreateLaneVisual();
        BuildViews(anchor, sourceGroups);
    }

    public static Vector2 GetPreviewSize(int sourceRowCount)
    {
        var width = Mathf.Max(MinimumLaneWidth, Mathf.Max(1, sourceRowCount) * 1.62f + 0.95f);
        return new Vector2(width, MinimumLaneDepth);
    }

    public int TotalRemaining => _groups.Sum(group => group.Count);

    public bool TryReleaseGroup(int groupId)
    {
        var groupIndex = _groups.FindIndex(group => group.Id == groupId);
        if (groupIndex < 0)
        {
            return false;
        }

        var group = _groups[groupIndex];
        if (!_waitingArea.CanAddGroup(group.Count))
        {
            return false;
        }

        group.View?.Clear();
        _waitingArea.TryAddGroup(group.Color, group.Count);
        if (group.View != null)
        {
            Object.Destroy(group.View.gameObject);
        }

        _groups.RemoveAt(groupIndex);
        RefreshLayout();
        return true;
    }

    public void Clear()
    {
        foreach (var group in _groups)
        {
            group.View?.Clear();
        }

        _groups.Clear();
        if (_root != null)
        {
            Object.Destroy(_root.gameObject);
        }
    }

    private void BuildViews(Vector3 anchor, IReadOnlyList<BusAwaySourceGroupData> sourceGroups)
    {
        if (sourceGroups == null || sourceGroups.Count == 0)
        {
            return;
        }

        for (var i = 0; i < sourceGroups.Count; i++)
        {
            var sourceGroup = sourceGroups[i];
            var stackRoot = new GameObject($"SourceStackRoot_{sourceGroup.id}_{sourceGroup.color}").transform;
            stackRoot.SetParent(_root);

            var stackView = stackRoot.gameObject.AddComponent<BusAwaySourceStackView>();
            stackView.Initialize(sourceGroup.id, sourceGroup.color, sourceGroup.count, _pool);

            _groups.Add(new SourceGroupRuntime
            {
                Id = sourceGroup.id,
                Color = sourceGroup.color,
                Count = sourceGroup.count,
                Root = stackRoot,
                View = stackView
            });
        }

        RefreshLayout();
    }

    private void RefreshLayout()
    {
        if (_groups.Count == 0)
        {
            RefreshLaneVisual(0f, 1f, 0f, 1f);
            return;
        }

        var columnDepths = new float[_columnCount];
        var columnWidths = new float[_columnCount];
        var minX = float.MaxValue;
        var maxX = float.MinValue;
        var minZ = float.MaxValue;
        var maxZ = float.MinValue;

        for (var i = 0; i < _groups.Count; i++)
        {
            var column = i % _columnCount;
            var layoutWidth = _groups[i].View != null ? _groups[i].View.LayoutWidth : 1.2f;
            columnWidths[column] = Mathf.Max(columnWidths[column], layoutWidth);
        }

        var usedColumns = 0;
        var totalWidth = 0f;
        for (var i = 0; i < columnWidths.Length; i++)
        {
            if (columnWidths[i] <= 0f)
            {
                continue;
            }

            if (usedColumns > 0)
            {
                totalWidth += ColumnGap;
            }

            totalWidth += columnWidths[i];
            usedColumns++;
        }

        var columnCenters = new float[_columnCount];
        var cursorX = -totalWidth * 0.5f;
        for (var i = 0; i < columnWidths.Length; i++)
        {
            if (columnWidths[i] <= 0f)
            {
                continue;
            }

            columnCenters[i] = cursorX + columnWidths[i] * 0.5f;
            cursorX += columnWidths[i] + ColumnGap;
        }

        for (var i = 0; i < _groups.Count; i++)
        {
            var column = i % _columnCount;
            var xOffset = columnCenters[column];
            var zOffset = -columnDepths[column];
            _groups[i].Root.position = _root.position + new Vector3(xOffset, 0.08f, zOffset);

            var layoutWidth = _groups[i].View != null ? _groups[i].View.LayoutWidth : 0.9f;
            var layoutDepth = _groups[i].View != null ? _groups[i].View.LayoutDepth : 1.2f;
            columnDepths[column] += layoutDepth + DepthGap;

            minX = Mathf.Min(minX, xOffset - layoutWidth * 0.5f);
            maxX = Mathf.Max(maxX, xOffset + layoutWidth * 0.5f);
            minZ = Mathf.Min(minZ, zOffset - layoutDepth * 0.5f);
            maxZ = Mathf.Max(maxZ, zOffset + layoutDepth * 0.5f);
        }

        RefreshLaneVisual(minX, maxX, minZ, maxZ);
    }

    private void CreateLaneVisual()
    {
        _laneFloor = CreateLanePiece("SourceLaneFloor");
        _laneRailLeft = CreateLanePiece("SourceLaneRailLeft");
        _laneRailRight = CreateLanePiece("SourceLaneRailRight");

        var neutralMaterial = VehicleManager.Instance != null
            ? VehicleManager.Instance.CreateBusAwayTintMaterial(new Color(0.84f, 0.87f, 0.92f), 0.1f)
            : null;
        var railMaterial = VehicleManager.Instance != null
            ? VehicleManager.Instance.CreateBusAwayTintMaterial(new Color(0.18f, 0.26f, 0.37f), 0.18f)
            : null;

        ApplyMaterial(_laneFloor, neutralMaterial);
        ApplyMaterial(_laneRailLeft, railMaterial);
        ApplyMaterial(_laneRailRight, railMaterial);
    }

    private void RefreshLaneVisual(float minX, float maxX, float minZ, float maxZ)
    {
        if (_laneFloor == null || _laneRailLeft == null || _laneRailRight == null)
        {
            return;
        }

        var previewSize = GetPreviewSize(_columnCount);
        var width = Mathf.Max(previewSize.x, maxX - minX + LaneWidthPadding);
        var depth = Mathf.Max(previewSize.y, maxZ - minZ + LaneDepthPadding);
        var centerX = (minX + maxX) * 0.5f;
        var centerZ = (minZ + maxZ) * 0.5f;

        _laneFloor.localPosition = new Vector3(centerX, -0.12f, centerZ);
        _laneFloor.localScale = new Vector3(width, 0.14f, depth);

        var railOffsetX = width * 0.5f + RailSidePadding;
        _laneRailLeft.localPosition = new Vector3(centerX - railOffsetX, 0.22f, centerZ);
        _laneRailLeft.localScale = new Vector3(0.14f, 0.56f, depth + RailSidePadding);

        _laneRailRight.localPosition = new Vector3(centerX + railOffsetX, 0.22f, centerZ);
        _laneRailRight.localScale = new Vector3(0.14f, 0.56f, depth + RailSidePadding);
    }

    private Transform CreateLanePiece(string name)
    {
        var piece = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        piece.name = name;
        piece.SetParent(_root, false);

        var collider = piece.GetComponent<Collider>();
        if (collider != null)
        {
            Object.Destroy(collider);
        }

        return piece;
    }

    private static void ApplyMaterial(Transform target, Material material)
    {
        if (target == null)
        {
            return;
        }

        var renderer = target.GetComponent<MeshRenderer>();
        if (renderer == null)
        {
            return;
        }

        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private sealed class SourceGroupRuntime
    {
        public int Id;
        public GameColors Color;
        public int Count;
        public Transform Root;
        public BusAwaySourceStackView View;
    }
}
}