using UnityEditor;
using UnityEngine;
using BusAway;

namespace BusAway.EditorTools
{

[CustomEditor(typeof(GameDataSO))]
public sealed class GameDataSOEditor : Editor
{
    private SerializedProperty _legacyGameplay;
    private SerializedProperty _busColorList;
    private SerializedProperty _vehicleReservationList;
    private SerializedProperty _charactersColorMap;
    private SerializedProperty _width;
    private SerializedProperty _height;
    private SerializedProperty _routeStartPointCount;
    private SerializedProperty _routeSeed;
    private SerializedProperty _routeShape;
    private SerializedProperty _pickupHubPosition;
    private SerializedProperty _waitingAreaPosition;
    private SerializedProperty _sourceQueuePosition;
    private SerializedProperty _totalPassengerCount;
    private SerializedProperty _waitingAreaCapacity;
    private SerializedProperty _sourceRowCount;
    private SerializedProperty _minBusLoad;
    private SerializedProperty _maxBusLoad;
    private SerializedProperty _dockCount;
    private SerializedProperty _starThresholds;
    private SerializedProperty _busAwayDocks;
    private SerializedProperty _busAwayRoutes;
    private bool _showStoredLayout;

    private void OnEnable()
    {
        _legacyGameplay = serializedObject.FindProperty(nameof(GameDataSO.legacyGameplay));
        _busColorList = serializedObject.FindProperty(nameof(GameDataSO.busColorList));
        _vehicleReservationList = serializedObject.FindProperty(nameof(GameDataSO.vehicleReservationList));
        _charactersColorMap = serializedObject.FindProperty(nameof(GameDataSO.charactersColorMap));
        _width = serializedObject.FindProperty(nameof(GameDataSO.width));
        _height = serializedObject.FindProperty(nameof(GameDataSO.height));
        _routeStartPointCount = serializedObject.FindProperty(nameof(GameDataSO.routeStartPointCount));
        _routeSeed = serializedObject.FindProperty(nameof(GameDataSO.routeSeed));
        _routeShape = serializedObject.FindProperty(nameof(GameDataSO.routeShape));
        _pickupHubPosition = serializedObject.FindProperty(nameof(GameDataSO.pickupHubPosition));
        _waitingAreaPosition = serializedObject.FindProperty(nameof(GameDataSO.waitingAreaPosition));
        _sourceQueuePosition = serializedObject.FindProperty(nameof(GameDataSO.sourceQueuePosition));
        _totalPassengerCount = serializedObject.FindProperty(nameof(GameDataSO.totalPassengerCount));
        _waitingAreaCapacity = serializedObject.FindProperty(nameof(GameDataSO.waitingAreaCapacity));
        _sourceRowCount = serializedObject.FindProperty(nameof(GameDataSO.sourceRowCount));
        _minBusLoad = serializedObject.FindProperty(nameof(GameDataSO.minBusLoad));
        _maxBusLoad = serializedObject.FindProperty(nameof(GameDataSO.maxBusLoad));
        _dockCount = serializedObject.FindProperty(nameof(GameDataSO.dockCount));
        _starThresholds = serializedObject.FindProperty(nameof(GameDataSO.starThresholds));
        _busAwayDocks = serializedObject.FindProperty(nameof(GameDataSO.busAwayDocks));
        _busAwayRoutes = serializedObject.FindProperty(nameof(GameDataSO.busAwayRoutes));
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(_legacyGameplay);
        EditorGUILayout.Space();

        if (_legacyGameplay.boolValue)
        {
            DrawLegacyInspector();
        }
        else
        {
            DrawBusAwayInspector();
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawLegacyInspector()
    {
        EditorGUILayout.HelpBox("Legacy mode uses the original grid-pathfinding gameplay setup.", MessageType.Info);
        EditorGUILayout.PropertyField(_width);
        EditorGUILayout.PropertyField(_height);
        EditorGUILayout.PropertyField(_busColorList, true);
        EditorGUILayout.PropertyField(_vehicleReservationList, true);
        EditorGUILayout.PropertyField(_charactersColorMap, true);
    }

    private void DrawBusAwayInspector()
    {
        var levelData = (GameDataSO)target;
        EditorGUILayout.HelpBox("Bus Away mode only shows the settings needed for the shared-loop flow. Use the tools below to place the route and docks visually.", MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Open Generator"))
            {
                BusAwayRouteGeneratorWindow.OpenWithLevel(levelData);
            }

            if (GUILayout.Button("Open Layout Editor"))
            {
                BusAwayRouteManualEditorWindow.Open(levelData);
            }
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Core Setup", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_busColorList, new GUIContent("Bus Colors"), true);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.PropertyField(_width);
            EditorGUILayout.PropertyField(_height);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Passenger Flow", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_totalPassengerCount, new GUIContent("Total Passengers"));
        EditorGUILayout.PropertyField(_waitingAreaCapacity, new GUIContent("Waiting Capacity"));
        EditorGUILayout.PropertyField(_sourceRowCount, new GUIContent("Source Rows"));
        EditorGUILayout.PropertyField(_minBusLoad, new GUIContent("Min Bus Load"));
        EditorGUILayout.PropertyField(_maxBusLoad, new GUIContent("Max Bus Load"));
        EditorGUILayout.PropertyField(_dockCount, new GUIContent("Dock Count"));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Route Layout", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_routeShape, new GUIContent("Route Shape"));
        EditorGUILayout.PropertyField(_routeStartPointCount, new GUIContent("Loop Points"));
        EditorGUILayout.PropertyField(_routeSeed, new GUIContent("Seed"));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Anchors", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_pickupHubPosition, new GUIContent("Pickup Point"));
        EditorGUILayout.PropertyField(_waitingAreaPosition, new GUIContent("Waiting Area"));
        EditorGUILayout.PropertyField(_sourceQueuePosition, new GUIContent("Source Queue"));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Star Thresholds", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_starThresholds, true);

        EditorGUILayout.Space();
        _showStoredLayout = EditorGUILayout.Foldout(_showStoredLayout, "Stored Route Data", true);
        if (_showStoredLayout)
        {
            EditorGUILayout.PropertyField(_busAwayDocks, true);
            EditorGUILayout.PropertyField(_busAwayRoutes, true);
        }
    }
}
}