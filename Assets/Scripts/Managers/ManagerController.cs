using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using BusAway.CameraSystem;

namespace BusAway
{

public class ManagerController : MonoBehaviour
{
    [SerializeField] private LevelCatalog levelCatalog;
    [SerializeField] private TMP_Text levelCount;
    [SerializeField] private CountDown countDownSc;
    
    private bool _sessionStarted;
    
    public static ManagerController Instance { get; private set; }

    public TMP_Text LevelCount
    {
        get => levelCount;
        set => levelCount = value;
    }

    public bool HasSessionStarted => _sessionStarted;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        levelCount.SetText((LevelManager.Instance.CurrentLevel + 1).ToString());
        if (LevelManager.Instance.TryConsumePendingEditorTestLevel(out var testLevelIndex))
        {
            LoadSpecificLevel(testLevelIndex, false);
        }
    }

    public void LoadGameData()
    {
        if (_sessionStarted && UIManager.Instance != null && UIManager.Instance.IsSettingsOpen)
        {
            ReturnToLevelSelection();
            return;
        }

        if (!_sessionStarted)
        {
            UIManager.Instance.ShowLevelSelection(levelCatalog, LevelManager.Instance.CurrentLevel, HandleLevelSelected);
            return;
        }

        LoadCurrentLevel();
    }

    public void LoadSpecificLevel(int levelIndex)
    {
        LoadSpecificLevel(levelIndex, true);
    }

    public void LoadSpecificLevel(int levelIndex, bool persistSelection)
    {
        LevelManager.Instance.SetCurrentLevel(levelIndex, persistSelection);
        _sessionStarted = true;
        UIManager.Instance.HideLevelSelection();
        UIManager.Instance.HideStartButton();
        LoadCurrentLevel();
    }

    private void HandleLevelSelected(int levelIndex)
    {
        LoadSpecificLevel(levelIndex, true);
    }

    public void ReturnToLevelSelection()
    {
        ClearLevel();
        _sessionStarted = false;

        if (UIManager.Instance != null)
        {
            UIManager.Instance.CloseSettingsPanel();
            UIManager.Instance.HideStartButton();
            UIManager.Instance.ShowLevelSelection(levelCatalog, LevelManager.Instance.CurrentLevel, HandleLevelSelected);
        }
    }

    private void LoadCurrentLevel()
    {
        if (countDownSc.HeartLeft <= 0)
        {
            Debug.Log("No Heart Left");
        }

        ClearLevel();
        
        var level = levelCatalog.gameLevels[LevelManager.Instance.CurrentLevel];
        LevelCount.SetText((LevelManager.Instance.CurrentLevel + 1).ToString());
        
        GridManager.Instance.SetGameData(level);
        BookerManager.Instance.SetGameData(level);
        VehicleManager.Instance.SetGameData(level);
        SelectionManager.Instance.ClickedBookerCount = 0;
        
        InitializeLevels(level);
    }

    private void InitializeLevels(GameDataSO level)
    {
        if (!level.legacyGameplay)
        {
            BusAwayGameController.GetOrCreate().LoadLevel(level, LevelManager.Instance.CurrentLevel);
            return;
        }

        GridManager.Instance.InitializeLevel();
        BookerManager.Instance.InitializeLevel();
        VehicleManager.Instance.InitializeLevel();
        LineManager.Instance.Initialize();
        GridManager.Instance.CheckSubwayObstacle();
        CameraController.Instance.IntegrateProperties();
    }

    private void ClearLevel()
    {
        BusAwayGameController.GetOrCreate().ClearLevel();
        LineManager.Instance.ClearLevel();
        VehicleManager.Instance.ClearVehicle();
        BookerManager.Instance.ClearBookers();
        ClearTiles();
        
    }

    private static void ClearTiles()
    {
        if (GridManager.Instance.Tiles == null) return;
        var destroyedObj = new List<Tile>();

        foreach (var tile in GridManager.Instance.Tiles.Values)
        {
            destroyedObj.Add(tile);
        }
        
        var length = destroyedObj.Count;
        
        for (int i = 0; i < length; i++)
        {
            Destroy(destroyedObj[i].gameObject);
        }

        var subwayList = GridManager.Instance.subwayStations;
        for (int i = 0; i < subwayList.Count; i++)
        {
            Destroy(subwayList[i].gameObject);
        }
        subwayList.Clear();
        
        GridManager.Instance.Tiles?.Clear();
    }
}
}