using UnityEditor;
using UnityEngine;
using BusAway;

namespace BusAway.EditorTools
{

public class BusAwayLevelTestWindow : EditorWindow
{
    private const string EditorTestLevelKey = "BusAway_TestLevel";

    private LevelCatalog _levelCatalog;
    private int _selectedLevel = 1;

    [MenuItem("Tools/Bus Away/Level Tester")]
    public static void Open()
    {
        GetWindow<BusAwayLevelTestWindow>("Bus Away Level Tester");
    }

    private void OnEnable()
    {
        if (_levelCatalog == null)
        {
            _levelCatalog = FindDefaultCatalog();
        }
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Bus Away Level Tester", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        _levelCatalog = (LevelCatalog)EditorGUILayout.ObjectField("Level Catalog", _levelCatalog, typeof(LevelCatalog), false);
        if (_levelCatalog == null || _levelCatalog.gameLevels == null || _levelCatalog.gameLevels.Count == 0)
        {
            EditorGUILayout.HelpBox("Chon LevelCatalog de test level.", MessageType.Info);
            return;
        }

        _selectedLevel = EditorGUILayout.IntSlider("Level", Mathf.Clamp(_selectedLevel, 1, _levelCatalog.gameLevels.Count), 1, _levelCatalog.gameLevels.Count);
        var selectedAsset = _levelCatalog.gameLevels[_selectedLevel - 1];
        EditorGUILayout.ObjectField("Level Asset", selectedAsset, typeof(GameDataSO), false);

        EditorGUILayout.Space();
        if (GUILayout.Button("Open Level Asset"))
        {
            Selection.activeObject = selectedAsset;
            EditorGUIUtility.PingObject(selectedAsset);
        }

        if (GUILayout.Button(EditorApplication.isPlaying ? "Load Level In Play Mode" : "Play Test Selected Level"))
        {
            StartLevelTest(_selectedLevel - 1);
        }
    }

    private static void StartLevelTest(int levelIndex)
    {
        levelIndex = Mathf.Max(0, levelIndex);
        if (EditorApplication.isPlaying)
        {
            if (ManagerController.Instance != null)
            {
                ManagerController.Instance.LoadSpecificLevel(levelIndex, false);
            }

            return;
        }

        PlayerPrefs.SetInt(EditorTestLevelKey, levelIndex);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }

    private static LevelCatalog FindDefaultCatalog()
    {
        var guids = AssetDatabase.FindAssets("t:LevelCatalog");
        if (guids.Length == 0)
        {
            return null;
        }

        var assetPath = AssetDatabase.GUIDToAssetPath(guids[0]);
        return AssetDatabase.LoadAssetAtPath<LevelCatalog>(assetPath);
    }
}
}