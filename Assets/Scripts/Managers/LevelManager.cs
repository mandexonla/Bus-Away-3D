using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace BusAway
{

public class LevelManager : MonoBehaviour
{
    [SerializeField] private LevelCatalog levelCatalog;

    private const string LegacyLevelKey = "Level_";
    private const string SelectedLevelKey = "BusAway_SelectedLevel";
    private const string UnlockedLevelKey = "BusAway_UnlockedLevel";
    private const string EditorTestLevelKey = "BusAway_TestLevel";
    [SerializeField] private int currentLevel;
    [SerializeField] private int unlockedLevel;
    private bool _hasPendingEditorTestLevel;
    
    public LevelCatalog Catalog => levelCatalog;

    public int CurrentLevel => currentLevel;
    public int UnlockedLevel => unlockedLevel;

    public static LevelManager Instance { get; private set; }
    private void Awake()
    {
        
        if (Instance != null && Instance != this)
            Destroy(this);

        else
            Instance = this;

        unlockedLevel = GetUnlockedLevel();
        currentLevel = GetSelectedLevel();
        currentLevel = Mathf.Clamp(currentLevel, 0, GetMaxPlayableLevelIndex());

        if (PlayerPrefs.HasKey(EditorTestLevelKey))
        {
            currentLevel = Mathf.Clamp(PlayerPrefs.GetInt(EditorTestLevelKey), 0, Mathf.Max(0, levelCatalog.gameLevels.Count - 1));
            _hasPendingEditorTestLevel = true;
            PlayerPrefs.DeleteKey(EditorTestLevelKey);
            PlayerPrefs.Save();
        }
    }
    
    public void SaveLevel()
    {
        SaveSelection();
        SaveProgress();
    }

    public void IncreaseLevel()
    {
        if (currentLevel < levelCatalog.gameLevels.Count - 1)
        {
            currentLevel++;
            unlockedLevel = Mathf.Max(unlockedLevel, currentLevel);
        }
        else
        {
            Debug.Log("All levels are finished.");
        }

        SaveLevel();
    }

    public void SetCurrentLevel(int levelIndex, bool saveLevel = true)
    {
        var maxLevelIndex = saveLevel ? GetMaxPlayableLevelIndex() : Mathf.Max(0, levelCatalog.gameLevels.Count - 1);
        currentLevel = Mathf.Clamp(levelIndex, 0, maxLevelIndex);
        if (saveLevel)
        {
            SaveSelection();
        }
    }

    public bool TryConsumePendingEditorTestLevel(out int levelIndex)
    {
        if (!_hasPendingEditorTestLevel)
        {
            levelIndex = -1;
            return false;
        }

        _hasPendingEditorTestLevel = false;
        levelIndex = currentLevel;
        return true;
    }

    public bool IsLevelUnlocked(int levelIndex)
    {
        return levelIndex >= 0 && levelIndex <= GetMaxPlayableLevelIndex();
    }

    private void SaveSelection()
    {
        PlayerPrefs.SetInt(SelectedLevelKey, currentLevel);
        PlayerPrefs.Save();
    }

    private void SaveProgress()
    {
        PlayerPrefs.SetInt(UnlockedLevelKey, unlockedLevel);
        PlayerPrefs.SetInt(LegacyLevelKey, unlockedLevel);
        PlayerPrefs.Save();
    }

    private int GetSelectedLevel()
    {
        if (PlayerPrefs.HasKey(SelectedLevelKey))
        {
            return PlayerPrefs.GetInt(SelectedLevelKey);
        }

        return GetUnlockedLevel();
    }

    private int GetUnlockedLevel()
    {
        if (PlayerPrefs.HasKey(UnlockedLevelKey))
        {
            return Mathf.Clamp(PlayerPrefs.GetInt(UnlockedLevelKey), 0, Mathf.Max(0, levelCatalog.gameLevels.Count - 1));
        }

        if (PlayerPrefs.HasKey(LegacyLevelKey))
        {
            return Mathf.Clamp(PlayerPrefs.GetInt(LegacyLevelKey), 0, Mathf.Max(0, levelCatalog.gameLevels.Count - 1));
        }

        return 0;
    }

    private int GetMaxPlayableLevelIndex()
    {
        return Mathf.Clamp(unlockedLevel, 0, Mathf.Max(0, levelCatalog.gameLevels.Count - 1));
    }
}
}