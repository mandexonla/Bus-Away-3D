using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using BusAway;

namespace BusAway.EditorTools
{

public class BusAwayRouteGeneratorWindow : EditorWindow
{
    private GameDataSO _selectedLevel;

    [MenuItem("Tools/Bus Away/Route Generator")]
    public static void Open()
    {
        GetWindow<BusAwayRouteGeneratorWindow>("Bus Away Routes");
    }

    public static void OpenWithLevel(GameDataSO levelData)
    {
        var window = GetWindow<BusAwayRouteGeneratorWindow>("Bus Away Routes");
        window._selectedLevel = levelData;
        window.Repaint();
    }

    public static void GenerateLayoutForLevel(GameDataSO levelData)
    {
        if (levelData == null)
        {
            return;
        }

        var colors = BuildColors(levelData);
        var width = Mathf.Max(levelData.width, 7);
        var height = Mathf.Max(levelData.height, 8);
        var pickupPoint = BusAwayRouteGenerator.ResolvePickupPoint(levelData, width, height);
        var seed = ResolveSeed(levelData);
        var route = BusAwayRouteGenerator.GenerateSharedLoopRoute(
            colors,
            width,
            height,
            pickupPoint,
            Mathf.Max(levelData.routeStartPointCount, colors.Count),
            seed,
            levelData.routeShape);

        Undo.RecordObject(levelData, "Generate Bus Away Layout");
        levelData.routeSeed = seed;
        levelData.routeStartPointCount = Mathf.Max(1, Mathf.Max(levelData.routeStartPointCount, colors.Count));
        levelData.pickupHubPosition = pickupPoint;
        levelData.waitingAreaPosition = pickupPoint + new Vector3(0f, 0f, -Mathf.Max(4.2f, height * 0.48f));
        levelData.sourceQueuePosition = levelData.waitingAreaPosition + new Vector3(0f, 0f, -3.7f);

        levelData.busAwayRoutes = new List<BusAwayRouteDefinition> { route };
        levelData.dockCount = Mathf.Max(1, levelData.dockCount);
        levelData.busAwayDocks = BusAwayRouteGenerator.GenerateDockDefinitions(route, colors, levelData.dockCount);
        EditorUtility.SetDirty(levelData);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Shared Loop Generator", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        _selectedLevel = (GameDataSO)EditorGUILayout.ObjectField("Level Data", _selectedLevel, typeof(GameDataSO), false);
        if (_selectedLevel == null)
        {
            EditorGUILayout.HelpBox("Chon GameDataSO de tao shared loop va dock layout.", MessageType.Info);
            return;
        }

        EditorGUI.BeginChangeCheck();
        _selectedLevel.routeShape = (BusAwayRouteShape)EditorGUILayout.EnumPopup("Route Shape", _selectedLevel.routeShape);
        _selectedLevel.routeStartPointCount = EditorGUILayout.IntSlider("Loop Points", Mathf.Max(1, _selectedLevel.routeStartPointCount), 3, 16);
        _selectedLevel.routeSeed = EditorGUILayout.IntField("Seed", ResolveSeed(_selectedLevel));
        _selectedLevel.totalPassengerCount = EditorGUILayout.IntField("Total Passengers", Mathf.Max(1, _selectedLevel.totalPassengerCount));
        _selectedLevel.waitingAreaCapacity = EditorGUILayout.IntField("Waiting Capacity", Mathf.Max(1, _selectedLevel.waitingAreaCapacity));
        _selectedLevel.sourceRowCount = EditorGUILayout.IntSlider("Source Rows", Mathf.Max(1, _selectedLevel.sourceRowCount), 1, 8);
        _selectedLevel.minBusLoad = EditorGUILayout.IntField("Min Bus Load", Mathf.Max(1, _selectedLevel.minBusLoad));
        _selectedLevel.maxBusLoad = EditorGUILayout.IntField("Max Bus Load", Mathf.Max(_selectedLevel.minBusLoad, _selectedLevel.maxBusLoad));
        _selectedLevel.dockCount = EditorGUILayout.IntSlider("Dock Count", Mathf.Max(1, _selectedLevel.dockCount), 1, 8);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Star Thresholds (seconds)", EditorStyles.boldLabel);
        _selectedLevel.starThresholds.oneStarSeconds = EditorGUILayout.FloatField("1 Star", Mathf.Max(1f, _selectedLevel.starThresholds.oneStarSeconds));
        _selectedLevel.starThresholds.twoStarSeconds = EditorGUILayout.FloatField("2 Stars", Mathf.Max(1f, _selectedLevel.starThresholds.twoStarSeconds));
        _selectedLevel.starThresholds.threeStarSeconds = EditorGUILayout.FloatField("3 Stars", Mathf.Max(1f, _selectedLevel.starThresholds.threeStarSeconds));
        if (EditorGUI.EndChangeCheck())
        {
            EditorUtility.SetDirty(_selectedLevel);
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("Generate Shared Layout"))
        {
            GenerateLayoutForLevel(_selectedLevel);
        }

        if (GUILayout.Button("Open Layout Editor"))
        {
            BusAwayRouteManualEditorWindow.Open(_selectedLevel);
        }

        if (GUILayout.Button("Clear Stored Layout"))
        {
            Undo.RecordObject(_selectedLevel, "Clear Bus Away Layout");
            _selectedLevel.busAwayRoutes = new List<BusAwayRouteDefinition>();
            _selectedLevel.busAwayDocks = new List<BusAwayDockDefinition>();
            EditorUtility.SetDirty(_selectedLevel);
            AssetDatabase.SaveAssets();
        }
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

    private static int ResolveSeed(GameDataSO levelData)
    {
        return levelData.routeSeed != 0 ? levelData.routeSeed : 1234;
    }
}
}