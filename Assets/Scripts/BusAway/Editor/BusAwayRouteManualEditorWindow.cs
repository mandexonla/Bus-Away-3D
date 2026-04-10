using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using BusAway;

namespace BusAway.EditorTools
{

public class BusAwayRouteManualEditorWindow : EditorWindow
{
    private const float PointHeight = 0.6f;
    private const int MinimumRoutePointCount = 6;
    private static readonly Color WaitingPreviewFill = new(0.25f, 0.8f, 0.95f, 0.16f);
    private static readonly Color WaitingPreviewOutline = new(0.25f, 0.8f, 0.95f, 0.95f);
    private static readonly Color SourcePreviewFill = new(0.2f, 0.2f, 0.2f, 0.22f);
    private static readonly Color SourcePreviewOutline = new(0.12f, 0.12f, 0.12f, 1f);

    private GameDataSO _selectedLevel;
    private int _selectedPointIndex;
    private int _selectedDockIndex;
    private Vector2 _scroll;

    [MenuItem("Tools/Bus Away/Route Editor")]
    public static void Open()
    {
        var window = GetWindow<BusAwayRouteManualEditorWindow>("Bus Away Route Editor");
        window.TryUseSelection();
    }

    public static void Open(GameDataSO levelData)
    {
        var window = GetWindow<BusAwayRouteManualEditorWindow>("Bus Away Route Editor");
        window._selectedLevel = levelData;
        window.Repaint();
    }

    private void OnEnable()
    {
        SceneView.duringSceneGui += OnSceneGUI;
        TryUseSelection();
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Shared Loop Layout Editor", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        using (new EditorGUILayout.HorizontalScope())
        {
            _selectedLevel = (GameDataSO)EditorGUILayout.ObjectField("Level Data", _selectedLevel, typeof(GameDataSO), false);
            if (GUILayout.Button("Use Selection", GUILayout.Width(110f)))
            {
                TryUseSelection();
            }
        }

        if (_selectedLevel == null)
        {
            EditorGUILayout.HelpBox("Chon GameDataSO cua level de chinh shared loop va docks.", MessageType.Info);
            return;
        }

        if (_selectedLevel.busAwayRoutes == null || _selectedLevel.busAwayRoutes.Count == 0 || _selectedLevel.busAwayRoutes[0] == null)
        {
            EditorGUILayout.HelpBox("Level nay chua co shared loop. Hay generate layout truoc.", MessageType.Warning);
            if (GUILayout.Button("Generate Layout"))
            {
                BusAwayRouteGeneratorWindow.GenerateLayoutForLevel(_selectedLevel);
            }

            return;
        }

        EnsureSelection();

        DrawLevelSettings();
        EditorGUILayout.Space();
        DrawRouteSection();
        EditorGUILayout.Space();
        DrawRouteWarnings();
        EditorGUILayout.Space();
        DrawDockSection();
    }

    private void DrawLevelSettings()
    {
        EditorGUILayout.LabelField("Level Settings", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        var pickup = EditorGUILayout.Vector3Field("Pickup Point", _selectedLevel.pickupHubPosition);
        var waitingArea = EditorGUILayout.Vector3Field("Waiting Area", _selectedLevel.waitingAreaPosition);
        var sourceQueue = EditorGUILayout.Vector3Field("Source Queue", _selectedLevel.sourceQueuePosition);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(_selectedLevel, "Move Bus Away Anchors");
            _selectedLevel.pickupHubPosition = NormalizePoint(pickup);
            _selectedLevel.waitingAreaPosition = NormalizePoint(waitingArea);
            _selectedLevel.sourceQueuePosition = NormalizePoint(sourceQueue);
            SyncPickupPoint();
            MarkDirty();
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Regenerate Layout"))
            {
                BusAwayRouteGeneratorWindow.GenerateLayoutForLevel(_selectedLevel);
                EnsureSelection();
            }

            if (GUILayout.Button("Regenerate Docks"))
            {
                Undo.RecordObject(_selectedLevel, "Regenerate Docks");
                _selectedLevel.busAwayDocks = BusAwayRouteGenerator.GenerateDockDefinitions(
                    CurrentRoute,
                    BuildColors(_selectedLevel),
                    Mathf.Max(1, _selectedLevel.dockCount));
                MarkDirty();
            }

            if (GUILayout.Button("Save Asset"))
            {
                EditorUtility.SetDirty(_selectedLevel);
                AssetDatabase.SaveAssetIfDirty(_selectedLevel);
                AssetDatabase.Refresh();
            }
        }
    }

    private void DrawRouteSection()
    {
        EditorGUILayout.LabelField("Shared Loop Points", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Add Point After"))
            {
                InsertPointAfterSelection();
            }

            using (new EditorGUI.DisabledScope(!CanRemoveCurrentPoint()))
            {
                if (GUILayout.Button("Remove Point"))
                {
                    RemoveSelectedPoint();
                }
            }
        }

        _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.Height(220f));
        for (var i = 0; i < CurrentRoute.points.Count; i++)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Toggle(_selectedPointIndex == i, GetPointLabel(i), "Button", GUILayout.Width(110f)))
                {
                    _selectedPointIndex = i;
                    _selectedDockIndex = -1;
                }

                var newPoint = EditorGUILayout.Vector3Field(GUIContent.none, CurrentRoute.points[i]);
                if (newPoint != CurrentRoute.points[i])
                {
                    UpdateRoutePoint(i, newPoint);
                }
            }
        }
        EditorGUILayout.EndScrollView();
    }

    private void DrawDockSection()
    {
        if (_selectedLevel.busAwayDocks == null)
        {
            _selectedLevel.busAwayDocks = new List<BusAwayDockDefinition>();
        }

        EditorGUILayout.LabelField("Dock Points", EditorStyles.boldLabel);
        for (var i = 0; i < _selectedLevel.busAwayDocks.Count; i++)
        {
            var dock = _selectedLevel.busAwayDocks[i];
            using (new EditorGUILayout.VerticalScope("box"))
            {
                if (GUILayout.Toggle(_selectedDockIndex == i, GetDockLabel(i, dock), "Button", GUILayout.Width(140f)))
                {
                    _selectedDockIndex = i;
                    _selectedPointIndex = -1;
                }

                var newDockPoint = EditorGUILayout.Vector3Field("Dock Point", dock.dockPoint);
                if (newDockPoint != dock.dockPoint)
                {
                    Undo.RecordObject(_selectedLevel, "Move Dock Point");
                    dock.dockPoint = NormalizePoint(newDockPoint);
                    MarkDirty();
                }

                var newEntryPoint = EditorGUILayout.Vector3Field("Entry Point", dock.entryPoint);
                if (newEntryPoint != dock.entryPoint)
                {
                    Undo.RecordObject(_selectedLevel, "Move Dock Entry Point");
                    dock.entryPoint = NormalizePoint(newEntryPoint);
                    MarkDirty();
                }
            }
        }
    }

    private void DrawRouteWarnings()
    {
        if (CurrentRoute == null || CurrentRoute.points == null || CurrentRoute.points.Count < 2)
        {
            return;
        }

        var startPoint = CurrentRoute.points[0];
        var loopPoint = CurrentRoute.points[CurrentRoute.points.Count - 1];
        var closingDistance = Vector3.Distance(startPoint, loopPoint);
        if (closingDistance <= 0.65f)
        {
            EditorGUILayout.HelpBox("Loop point dang rat sat Start. Runtime se tu merge 2 diem nay de tranh mesh bi gay hoac mat.", MessageType.Info);
        }
        else if (closingDistance >= 3.5f)
        {
            EditorGUILayout.HelpBox("Loop point dang qua xa Start. Runtime van tu dong dong loop, nhung doan noi cuoi se dai va de lam road mesh xau hoac cua gap.", MessageType.Warning);
        }

        for (var i = 1; i < CurrentRoute.points.Count; i++)
        {
            if (Vector3.Distance(CurrentRoute.points[i - 1], CurrentRoute.points[i]) > 0.25f)
            {
                continue;
            }

            EditorGUILayout.HelpBox($"Point {i - 1} va Point {i} dang qua sat nhau. Day la nguyen nhan pho bien lam road mesh bi gap hoac mat mat.", MessageType.Warning);
            break;
        }
    }

    private void OnSceneGUI(SceneView sceneView)
    {
        if (_selectedLevel == null || _selectedLevel.busAwayRoutes == null || _selectedLevel.busAwayRoutes.Count == 0 || CurrentRoute == null)
        {
            return;
        }

        DrawSharedLoop();
        DrawAnchorFootprints();
        DrawRoutePointHandles();
        DrawDockHandles();
        DrawAnchorHandles();
    }

    private void DrawSharedLoop()
    {
        var sampled = BusAwayRouteMath.SampleClosedLoopCatmullRom(CurrentRoute.points, 12);
        Handles.color = new Color(0.24f, 0.55f, 1f, 1f);
        Handles.DrawAAPolyLine(5f, sampled);
    }

    private void DrawRoutePointHandles()
    {
        for (var i = 0; i < CurrentRoute.points.Count; i++)
        {
            var point = CurrentRoute.points[i];
            var color = i == CurrentRoute.pickupWaypointIndex
                ? new Color(1f, 0.86f, 0.25f, 1f)
                : (_selectedPointIndex == i ? Color.white : new Color(0.24f, 0.55f, 1f, 0.95f));
            Handles.color = color;

            var size = HandleUtility.GetHandleSize(point) * (_selectedPointIndex == i ? 0.16f : 0.12f);
            if (Handles.Button(point, Quaternion.identity, size, size, Handles.SphereHandleCap))
            {
                _selectedPointIndex = i;
                _selectedDockIndex = -1;
                Repaint();
            }

            Handles.Label(point + Vector3.up * 0.25f, GetPointLabel(i));

            if (_selectedPointIndex != i)
            {
                continue;
            }

            EditorGUI.BeginChangeCheck();
            var moved = Handles.PositionHandle(point, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                UpdateRoutePoint(i, moved);
            }
        }
    }

    private void DrawDockHandles()
    {
        if (_selectedLevel.busAwayDocks == null)
        {
            return;
        }

        for (var i = 0; i < _selectedLevel.busAwayDocks.Count; i++)
        {
            var dock = _selectedLevel.busAwayDocks[i];
            Handles.color = _selectedDockIndex == i ? Color.white : BusAwayColorPalette.Resolve(dock.color);
            var size = HandleUtility.GetHandleSize(dock.dockPoint) * (_selectedDockIndex == i ? 0.18f : 0.14f);
            if (Handles.Button(dock.dockPoint, Quaternion.identity, size, size, Handles.CubeHandleCap))
            {
                _selectedDockIndex = i;
                _selectedPointIndex = -1;
                Repaint();
            }

            Handles.Label(dock.dockPoint + Vector3.up * 0.25f, GetDockLabel(i, dock));
            Handles.DrawDottedLine(dock.dockPoint, dock.entryPoint, 4f);
            Handles.SphereHandleCap(0, dock.entryPoint, Quaternion.identity, size * 0.75f, EventType.Repaint);
            Handles.Label(dock.entryPoint + Vector3.up * 0.2f, $"Entry {i + 1}");

            if (_selectedDockIndex != i)
            {
                continue;
            }

            EditorGUI.BeginChangeCheck();
            var moved = Handles.PositionHandle(dock.dockPoint, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(_selectedLevel, "Move Dock Point");
                dock.dockPoint = NormalizePoint(moved);
                MarkDirty();
            }

            EditorGUI.BeginChangeCheck();
            var movedEntry = Handles.PositionHandle(dock.entryPoint, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(_selectedLevel, "Move Dock Entry Point");
                dock.entryPoint = NormalizePoint(movedEntry);
                MarkDirty();
            }
        }
    }

    private void DrawAnchorHandles()
    {
        DrawAnchorHandle(ref _selectedLevel.pickupHubPosition, "Pickup", new Color(1f, 0.86f, 0.25f, 1f), true);
        DrawAnchorHandle(ref _selectedLevel.waitingAreaPosition, "Waiting", new Color(0.25f, 0.8f, 0.95f, 1f), false);
        DrawAnchorHandle(ref _selectedLevel.sourceQueuePosition, "Source", new Color(0.35f, 0.35f, 0.35f, 1f), false);
    }

    private void DrawAnchorHandle(ref Vector3 anchorPoint, string label, Color color, bool syncPickup)
    {
        Handles.color = color;
        var size = HandleUtility.GetHandleSize(anchorPoint) * 0.16f;
        Handles.Label(anchorPoint + Vector3.up * 0.28f, label);

        EditorGUI.BeginChangeCheck();
        var moved = Handles.PositionHandle(anchorPoint, Quaternion.identity);
        if (!EditorGUI.EndChangeCheck())
        {
            return;
        }

        Undo.RecordObject(_selectedLevel, $"Move {label} Anchor");
        anchorPoint = NormalizePoint(moved);
        if (syncPickup)
        {
            SyncPickupPoint();
        }

        MarkDirty();
    }

    private void DrawAnchorFootprints()
    {
        DrawFootprint(
            _selectedLevel.waitingAreaPosition,
            GetWaitingPreviewSize(),
            WaitingPreviewFill,
            WaitingPreviewOutline,
            "Waiting Area");

        DrawFootprint(
            _selectedLevel.sourceQueuePosition,
            BusAwaySourceQueueController.GetPreviewSize(Mathf.Max(1, _selectedLevel.sourceRowCount)),
            SourcePreviewFill,
            SourcePreviewOutline,
            "Source Queue");
    }

    private Vector2 GetWaitingPreviewSize()
    {
        var width = Mathf.Max(3.1f, Mathf.Max(1, _selectedLevel.sourceRowCount) * 1.08f + 0.9f);
        var depth = Mathf.Max(2.4f, Mathf.Min(5.4f, Mathf.Max(1, _selectedLevel.waitingAreaCapacity) / 24f));
        return new Vector2(width, depth);
    }

    private static void DrawFootprint(Vector3 center, Vector2 size, Color fillColor, Color outlineColor, string label)
    {
        var halfWidth = size.x * 0.5f;
        var halfDepth = size.y * 0.5f;
        var drawY = center.y - 0.02f;
        var corners = new[]
        {
            new Vector3(center.x - halfWidth, drawY, center.z - halfDepth),
            new Vector3(center.x - halfWidth, drawY, center.z + halfDepth),
            new Vector3(center.x + halfWidth, drawY, center.z + halfDepth),
            new Vector3(center.x + halfWidth, drawY, center.z - halfDepth)
        };

        Handles.DrawSolidRectangleWithOutline(corners, fillColor, outlineColor);
        Handles.Label(center + new Vector3(0f, 0.06f, halfDepth + 0.22f), label);
    }

    private void UpdateRoutePoint(int pointIndex, Vector3 newPoint)
    {
        Undo.RecordObject(_selectedLevel, "Move Route Point");
        CurrentRoute.points[pointIndex] = NormalizePoint(newPoint);
        if (pointIndex == CurrentRoute.pickupWaypointIndex)
        {
            _selectedLevel.pickupHubPosition = CurrentRoute.points[pointIndex];
        }

        MarkDirty();
    }

    private void InsertPointAfterSelection()
    {
        Undo.RecordObject(_selectedLevel, "Insert Route Point");
        var insertIndex = Mathf.Clamp(_selectedPointIndex + 1, 0, CurrentRoute.points.Count);
        var newPoint = CurrentRoute.points[Mathf.Clamp(_selectedPointIndex, 0, CurrentRoute.points.Count - 1)];
        if (insertIndex < CurrentRoute.points.Count)
        {
            newPoint = (CurrentRoute.points[insertIndex - 1] + CurrentRoute.points[insertIndex]) * 0.5f;
        }
        else
        {
            newPoint += Vector3.forward;
        }

        CurrentRoute.points.Insert(insertIndex, NormalizePoint(newPoint));
        if (CurrentRoute.pickupWaypointIndex >= insertIndex)
        {
            CurrentRoute.pickupWaypointIndex++;
        }

        _selectedPointIndex = insertIndex;
        MarkDirty();
    }

    private void RemoveSelectedPoint()
    {
        Undo.RecordObject(_selectedLevel, "Remove Route Point");
        CurrentRoute.points.RemoveAt(_selectedPointIndex);
        if (CurrentRoute.pickupWaypointIndex > _selectedPointIndex)
        {
            CurrentRoute.pickupWaypointIndex--;
        }

        _selectedPointIndex = Mathf.Clamp(_selectedPointIndex - 1, 0, CurrentRoute.points.Count - 1);
        MarkDirty();
    }

    private bool CanRemoveCurrentPoint()
    {
        return _selectedPointIndex >= 0 &&
               _selectedPointIndex < CurrentRoute.points.Count &&
               CurrentRoute.points.Count > MinimumRoutePointCount &&
               _selectedPointIndex != CurrentRoute.pickupWaypointIndex;
    }

    private void SyncPickupPoint()
    {
        if (CurrentRoute.pickupWaypointIndex >= 0 && CurrentRoute.pickupWaypointIndex < CurrentRoute.points.Count)
        {
            CurrentRoute.points[CurrentRoute.pickupWaypointIndex] = NormalizePoint(_selectedLevel.pickupHubPosition);
        }
    }

    private void EnsureSelection()
    {
        if (_selectedPointIndex < 0)
        {
            _selectedPointIndex = 0;
        }

        if (CurrentRoute != null && CurrentRoute.points.Count > 0)
        {
            _selectedPointIndex = Mathf.Clamp(_selectedPointIndex, 0, CurrentRoute.points.Count - 1);
        }
        else
        {
            _selectedPointIndex = 0;
        }

        if (_selectedLevel.busAwayDocks != null && _selectedLevel.busAwayDocks.Count > 0)
        {
            _selectedDockIndex = Mathf.Clamp(_selectedDockIndex, -1, _selectedLevel.busAwayDocks.Count - 1);
        }
        else
        {
            _selectedDockIndex = -1;
        }
    }

    private void TryUseSelection()
    {
        if (Selection.activeObject is GameDataSO levelData)
        {
            _selectedLevel = levelData;
            Repaint();
        }
    }

    private void MarkDirty()
    {
        EditorUtility.SetDirty(_selectedLevel);
        Repaint();
        SceneView.RepaintAll();
    }

    private static List<GameColors> BuildColors(GameDataSO levelData)
    {
        var colors = new List<GameColors>();
        if (levelData.busColorList != null)
        {
            foreach (var color in levelData.busColorList)
            {
                if (color == GameColors.DEFAULT || colors.Contains(color))
                {
                    continue;
                }

                colors.Add(color);
            }
        }

        if (colors.Count == 0)
        {
            colors.Add(GameColors.BLUE);
        }

        return colors;
    }

    private string GetPointLabel(int pointIndex)
    {
        if (pointIndex == CurrentRoute.pickupWaypointIndex)
        {
            return $"{pointIndex}: Pickup";
        }

        if (pointIndex == 0)
        {
            return $"{pointIndex}: Start";
        }

        if (pointIndex == CurrentRoute.points.Count - 1)
        {
            return $"{pointIndex}: Loop";
        }

        return $"{pointIndex}: Point";
    }

    private static string GetDockLabel(int dockIndex, BusAwayDockDefinition dock)
    {
        var colorLabel = dock != null ? dock.color.ToString() : "None";
        return $"Dock {dockIndex + 1} ({colorLabel})";
    }

    private static Vector3 NormalizePoint(Vector3 point)
    {
        point.y = PointHeight;
        return point;
    }

    private BusAwayRouteDefinition CurrentRoute => _selectedLevel.busAwayRoutes[0];
}
}