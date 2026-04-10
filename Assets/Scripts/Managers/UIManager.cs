using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BusAway
{

public class UIManager : MonoBehaviour
{
    [Header("UI Buttons")]
    [SerializeField] private GameObject levelButtons;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject levelLossButtons;
    [SerializeField] private Button skipButton;
    [SerializeField] private Button spendHeartButton;
    [SerializeField] private Button nextLevelButton;
    [SerializeField] private AudioSource audioSource;

    private const int LevelButtonsPerRow = 5;
    private const int MaxLevelCount = 40;
    private static readonly Vector2 SettingsActionButtonSize = new(570f, 185f);
    private static readonly Vector2 ResumeButtonPosition = new(-2.83f, -120f);
    private static readonly Vector2 LevelsButtonPosition = new(-2.83f, -345f);
    private static readonly Vector2 RestartButtonPosition = new(-2.83f, -570f);

    private static readonly Color OverlayTint = new(0.05f, 0.11f, 0.18f, 0.78f);
    private static readonly Color PanelTint = new(1f, 1f, 1f, 0.98f);
    private static readonly Color UnlockedTileTint = new(0.26f, 0.78f, 0.96f, 1f);
    private static readonly Color LockedTileTint = new(0.66f, 0.69f, 0.74f, 1f);
    private static readonly Color CloseButtonTint = new(0.36f, 0.96f, 0.28f, 1f);

    private readonly List<LevelSelectTileView> _runtimeLevelButtons = new();

    private Canvas _rootCanvas;
    private Button _startButton;
    private Button _settingsButton;
    private Button _resumeSettingsButton;
    private Button _restartSettingsButton;
    private Button _actionButtonTemplate;
    private TMP_Text _textTemplate;
    private GameObject _startButtonObject;
    private Image _panelImageTemplate;
    private Image _fallbackTileTemplate;
    public Image _ribbonTemplate;
    private GameObject _levelTilePrefab;
    private GameObject _levelSelectOverlay;
    private RectTransform _levelSelectContent;
    private TMP_Text _levelSelectTitle;
    private Action<int> _levelSelectedCallback;
    private LevelCatalog _cachedLevelCatalog;
    private Button _settingsLevelSelectButton;

    public static UIManager Instance { get; private set; }
    public bool IsLevelSelectionVisible => _levelSelectOverlay != null && _levelSelectOverlay.activeSelf;
    public bool IsSettingsOpen => settingsPanel != null && settingsPanel.activeSelf;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    public void GameEndsWithLose()
    {
        EnableButtons();
        levelLossButtons.SetActive(true);
        DisableButtonsIfNeeded();
    }

    public void GameEndsWithWin()
    {
        audioSource.Play();
        levelButtons.SetActive(true);
        nextLevelButton.enabled = true;
    }

    public void OpenSettings()
    {
        EnsureSettingsLevelSelectButton();
        NormalizeSettingsActionButtons();
        settingsPanel.gameObject.SetActive(true);
    }

    public void DisableAfterClick(GameObject go)
    {
        go.SetActive(false);
    }

    public void EnableButton(Button button)
    {
        button.enabled = true;
    }

    public void DisableButton(Button button)
    {
        button.enabled = false;
    }

    public void ShowLevelSelection(LevelCatalog catalog, int currentLevel, Action<int> onLevelSelected)
    {
        if (catalog == null || catalog.gameLevels == null || catalog.gameLevels.Count == 0)
        {
            return;
        }

        _cachedLevelCatalog = catalog;
        EnsureLevelSelectionOverlay();
        _levelSelectedCallback = onLevelSelected;

        var levelCount = Mathf.Min(MaxLevelCount, catalog.gameLevels.Count);
        PopulateLevelButtons(levelCount, currentLevel, LevelManager.Instance.UnlockedLevel);
        _levelSelectOverlay.SetActive(true);
    }

    public void HideLevelSelection()
    {
        if (_levelSelectOverlay != null)
        {
            _levelSelectOverlay.SetActive(false);
        }
    }

    public void HideStartButton()
    {
        CacheTemplates();
        if (_startButtonObject != null)
        {
            _startButtonObject.SetActive(false);
        }
    }

    public void ShowStartButton()
    {
        CacheTemplates();
        if (_startButtonObject != null)
        {
            _startButtonObject.SetActive(true);
        }

        if (_startButton != null)
        {
            _startButton.interactable = true;
            _startButton.enabled = true;
        }
    }

    public void OpenLevelSelectionFromSettings()
    {
        EnableSettingsButton();
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }

        ShowCachedLevelSelection();
    }

    public void CloseSettingsPanel()
    {
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }

        EnableSettingsButton();
    }

    private void DisableButtonsIfNeeded()
    {
        CoinManager.Instance.CheckHasEnoughCoin(50);
        if (!CoinManager.Instance.HasEnoughCoin)
        {
            skipButton.enabled = false;
        }

        if (!CountDown.Instance.HasEnoughHeart())
        {
            spendHeartButton.enabled = false;
        }
    }

    private void EnableButtons()
    {
        skipButton.enabled = true;
        spendHeartButton.enabled = true;
    }

    private void EnsureLevelSelectionOverlay()
    {
        if (_levelSelectOverlay != null)
        {
            return;
        }

        CacheTemplates();
        var canvasTransform = _rootCanvas != null ? _rootCanvas.transform : transform.root;

        _levelSelectOverlay = CreateUiObject("LevelSelectOverlay", canvasTransform);
        var overlayRect = _levelSelectOverlay.GetComponent<RectTransform>();
        StretchToParent(overlayRect);

        var overlayImage = _levelSelectOverlay.AddComponent<Image>();
        overlayImage.color = OverlayTint;
        _levelSelectOverlay.SetActive(false);

        var modalRoot = CreateUiObject("ModalRoot", _levelSelectOverlay.transform);
        var modalRect = modalRoot.GetComponent<RectTransform>();
        modalRect.anchorMin = new Vector2(0.5f, 0.5f);
        modalRect.anchorMax = new Vector2(0.5f, 0.5f);
        modalRect.pivot = new Vector2(0.5f, 0.5f);
        modalRect.sizeDelta = new Vector2(890f, 1420f);

        var panelImage = modalRoot.AddComponent<Image>();
        ApplyImageStyle(panelImage, _panelImageTemplate, PanelTint);

        var ribbonRoot = CreateUiObject("TitleRibbon", modalRoot.transform);
        var ribbonRect = ribbonRoot.GetComponent<RectTransform>();
        ribbonRect.anchorMin = new Vector2(0.5f, 1f);
        ribbonRect.anchorMax = new Vector2(0.5f, 1f);
        ribbonRect.pivot = new Vector2(0.5f, 0.5f);
        ribbonRect.anchoredPosition = new Vector2(0f, -110f);
        ribbonRect.sizeDelta = new Vector2(700, 200);

        var ribbonImage = ribbonRoot.AddComponent<Image>();
        ApplyImageStyle(ribbonImage, _ribbonTemplate, Color.green);

        _levelSelectTitle = CreateTitleText(ribbonRoot.transform);
        _levelSelectTitle.text = "SELECT LEVEL";

        _levelSelectContent = CreateUiObject("LevelGrid", modalRoot.transform).GetComponent<RectTransform>();
        _levelSelectContent.anchorMin = new Vector2(0.5f, 0.5f);
        _levelSelectContent.anchorMax = new Vector2(0.5f, 0.5f);
        _levelSelectContent.pivot = new Vector2(0.5f, 0.5f);
        _levelSelectContent.anchoredPosition = new Vector2(0f, -20f);
        _levelSelectContent.sizeDelta = new Vector2(760f, 1080f);

        var grid = _levelSelectContent.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(112f, 112f);
        grid.spacing = new Vector2(18f, 18f);
        grid.padding = new RectOffset(30, 30, 30, 30);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = LevelButtonsPerRow;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.childAlignment = TextAnchor.UpperCenter;

        var closeButton = CreateActionButton("CloseButton", modalRoot.transform, "CLOSE", new Vector2(0f, -620f), 250f, 160f);
        closeButton.image.color = Color.red;
        closeButton.onClick.AddListener(HandleLevelSelectionClosed);
    }

    private void PopulateLevelButtons(int levelCount, int currentLevel, int unlockedLevel)
    {
        if (_levelSelectContent == null)
        {
            return;
        }

        while (_runtimeLevelButtons.Count < levelCount)
        {
            var levelTile = CreateLevelTile(_levelSelectContent);
            _runtimeLevelButtons.Add(levelTile);
        }

        for (var i = 0; i < _runtimeLevelButtons.Count; i++)
        {
            var shouldShow = i < levelCount;
            var tile = _runtimeLevelButtons[i];
            tile.gameObject.SetActive(shouldShow);
            if (!shouldShow)
            {
                continue;
            }

            var levelIndex = i;
            var isUnlocked = levelIndex <= unlockedLevel;
            tile.Configure(
                levelIndex + 1,
                isUnlocked,
                UnlockedTileTint,
                LockedTileTint,
                () => HandleLevelSelected(levelIndex));
        }
    }

    private void HandleLevelSelected(int levelIndex)
    {
        if (!LevelManager.Instance.IsLevelUnlocked(levelIndex))
        {
            return;
        }

        HideLevelSelection();
        EnableSettingsButton();
        _levelSelectedCallback?.Invoke(levelIndex);
    }

    private void HandleLevelSelectionClosed()
    {
        HideLevelSelection();
        EnableSettingsButton();

        if (ManagerController.Instance != null && !ManagerController.Instance.HasSessionStarted)
        {
            ShowStartButton();
        }
    }

    private void ShowCachedLevelSelection()
    {
        var catalog = _cachedLevelCatalog != null ? _cachedLevelCatalog : (LevelManager.Instance != null ? LevelManager.Instance.Catalog : null);
        Action<int> callback = _levelSelectedCallback;
        if (callback == null && ManagerController.Instance != null)
        {
            callback = ManagerController.Instance.LoadSpecificLevel;
        }

        if (catalog == null || callback == null)
        {
            return;
        }

        ShowLevelSelection(catalog, LevelManager.Instance.CurrentLevel, callback);
    }

    private LevelSelectTileView CreateLevelTile(Transform parent)
    {
        CacheTemplates();

        GameObject tileObject;
        if (_levelTilePrefab != null)
        {
            tileObject = Instantiate(_levelTilePrefab, parent, false);
            tileObject.name = "LevelTile";
        }
        else
        {
            tileObject = CreateFallbackLevelTile(parent);
        }

        var rect = tileObject.GetComponent<RectTransform>();
        rect.localScale = Vector3.one;

        var tileView = tileObject.GetComponent<LevelSelectTileView>();
        if (tileView == null)
        {
            tileView = tileObject.AddComponent<LevelSelectTileView>();
        }

        tileView.EnsureReferences();
        var label = tileView.Label;
        if (label != null)
        {
            label.fontSize = 56f;
            label.enableAutoSizing = true;
            label.fontSizeMin = 30f;
            label.fontSizeMax = 58f;
            label.fontStyle = FontStyles.Bold;
        }

        return tileView;
    }

    private GameObject CreateFallbackLevelTile(Transform parent)
    {
        var buttonObject = CreateUiObject("LevelTile", parent);
        var image = buttonObject.AddComponent<Image>();
        ApplyImageStyle(image, _fallbackTileTemplate, UnlockedTileTint);

        var button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;

        var rect = buttonObject.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(112f, 112f);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);

        var text = CreateRuntimeText("LevelText", buttonObject.transform, Vector2.zero, 56f, TextAlignmentOptions.Center);
        text.raycastTarget = false;
        text.fontStyle = FontStyles.Bold;
        text.enableAutoSizing = true;
        text.fontSizeMin = 30f;
        text.fontSizeMax = 58f;
        text.rectTransform.sizeDelta = new Vector2(88f, 88f);
        return buttonObject;
    }

    private Button CreateActionButton(string name, Transform parent, string label, Vector2 anchoredPosition, float width, float height)
    {
        CacheTemplates();
        var buttonObject = CreateUiObject(name, parent);
        var image = buttonObject.AddComponent<Image>();
        var button = buttonObject.AddComponent<Button>();

        var templateButton = _actionButtonTemplate;
        ApplyImageStyle(image, templateButton != null ? templateButton.targetGraphic as Image : _fallbackTileTemplate, CloseButtonTint);

        if (templateButton != null)
        {
            button.transition = templateButton.transition;
            button.colors = templateButton.colors;
            button.spriteState = templateButton.spriteState;
            button.animationTriggers = templateButton.animationTriggers;
        }

        button.targetGraphic = image;

        var rect = buttonObject.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(width, height);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;

        var text = CreateRuntimeText("ActionLabel", buttonObject.transform, Vector2.zero, 38f, TextAlignmentOptions.Center);
        text.text = label;
        text.fontSize = 38f;
        text.enableAutoSizing = true;
        text.fontSizeMin = 26f;
        text.fontSizeMax = 40f;
        text.fontStyle = FontStyles.Bold;
        text.raycastTarget = false;
        text.rectTransform.sizeDelta = new Vector2(width - 40f, height - 16f);

        return button;
    }

    private void EnsureSettingsLevelSelectButton()
    {
        if (settingsPanel == null)
        {
            return;
        }

        var settingsTransform = settingsPanel.transform as RectTransform;
        if (settingsTransform == null)
        {
            return;
        }

        if (_settingsLevelSelectButton == null)
        {
            _settingsLevelSelectButton = CreateActionButton("LevelSelectButton", settingsTransform, "LEVELS", LevelsButtonPosition, SettingsActionButtonSize.x, SettingsActionButtonSize.y);
            _settingsLevelSelectButton.onClick.AddListener(OpenLevelSelectionFromSettings);
        }

        NormalizeSettingsActionButtons();
    }

    private void EnableSettingsButton()
    {
        CacheTemplates();
        if (_settingsButton == null)
        {
            return;
        }

        _settingsButton.enabled = true;
        _settingsButton.interactable = true;
    }

    private void NormalizeSettingsActionButtons()
    {
        CacheTemplates();

        ApplySettingsActionLayout(_resumeSettingsButton, ResumeButtonPosition);
        ApplySettingsActionLayout(_settingsLevelSelectButton, LevelsButtonPosition);
        ApplySettingsActionLayout(_restartSettingsButton, RestartButtonPosition);

        if (_settingsLevelSelectButton != null)
        {
            _settingsLevelSelectButton.transform.SetSiblingIndex(1);
        }
    }

    private void ApplySettingsActionLayout(Button button, Vector2 anchoredPosition)
    {
        if (button == null)
        {
            return;
        }

        var rect = button.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.sizeDelta = SettingsActionButtonSize;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.localScale = Vector3.one;
        }

        var label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            label.fontSize = 52f;
            label.enableAutoSizing = true;
            label.fontSizeMin = 32f;
            label.fontSizeMax = 54f;
            label.fontStyle = FontStyles.Bold;
            label.rectTransform.sizeDelta = new Vector2(SettingsActionButtonSize.x - 70f, SettingsActionButtonSize.y - 32f);
        }
    }

    private TMP_Text CreateTitleText(Transform parent)
    {
        var title = CreateRuntimeText("Title", parent, Vector2.zero, 74f, TextAlignmentOptions.Center);
        var rect = title.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(620f, 110f);
        title.fontStyle = FontStyles.Bold;
        title.enableAutoSizing = true;
        title.fontSizeMin = 42f;
        title.fontSizeMax = 76f;
        return title;
    }

    private TMP_Text CreateRuntimeText(string name, Transform parent, Vector2 anchoredPosition, float fontSize, TextAlignmentOptions alignment)
    {
        var textObject = CreateUiObject(name, parent);
        var rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = new Vector2(300f, 80f);

        var text = textObject.AddComponent<TextMeshProUGUI>();
        if (_textTemplate != null)
        {
            text.font = _textTemplate.font;
            text.fontSharedMaterial = _textTemplate.fontSharedMaterial;
            text.color = _textTemplate.color;
        }
        else
        {
            text.font = TMP_Settings.defaultFontAsset;
            text.color = Color.white;
        }

        text.fontSize = fontSize;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.text = string.Empty;
        return text;
    }

    private void CacheTemplates()
    {
        if (_rootCanvas == null)
        {
            _rootCanvas = FindAnyObjectByType<Canvas>(FindObjectsInactive.Include);
        }

        if (_rootCanvas == null)
        {
            return;
        }

        if (_startButtonObject == null)
        {
            var startButton = FindDescendant<Button>(_rootCanvas.transform, "START BUTTON");
            if (startButton != null)
            {
                _startButton = startButton;
                _startButtonObject = startButton.gameObject;
            }
        }
        else if (_startButton == null)
        {
            _startButton = _startButtonObject.GetComponent<Button>();
        }

        if (_settingsButton == null)
        {
            _settingsButton = FindDescendant<Button>(_rootCanvas.transform, "Settings Button");
        }

        if (_resumeSettingsButton == null)
        {
            _resumeSettingsButton = FindDescendant<Button>(_rootCanvas.transform, "Resume Button");
        }

        if (_restartSettingsButton == null)
        {
            _restartSettingsButton = FindDescendant<Button>(_rootCanvas.transform, "Restart Button");
        }

        if (_actionButtonTemplate == null)
        {
            _actionButtonTemplate = FindDescendant<Button>(_rootCanvas.transform, "Retry Button");
            if (_actionButtonTemplate == null)
            {
                _actionButtonTemplate = FindDescendant<Button>(_rootCanvas.transform, "START BUTTON");
            }
        }

        if (_panelImageTemplate == null)
        {
            _panelImageTemplate = FindDescendant<Image>(_rootCanvas.transform, "Image Pannel");
            if (_panelImageTemplate == null)
            {
                _panelImageTemplate = FindDescendant<Image>(_rootCanvas.transform, "End of Level Panel");
            }
        }

        if (_fallbackTileTemplate == null)
        {
            _fallbackTileTemplate = FindDescendant<Image>(_rootCanvas.transform, "Failed Field");
            if (_fallbackTileTemplate == null && _actionButtonTemplate != null)
            {
                _fallbackTileTemplate = _actionButtonTemplate.targetGraphic as Image;
            }
        }

        if (_ribbonTemplate == null)
        {
            _ribbonTemplate = FindDescendant<Image>(_rootCanvas.transform, "SquareUI");
        }

        if (_textTemplate == null)
        {
            var titleCandidate = FindDescendant<TMP_Text>(_rootCanvas.transform, "Level Count");
            _textTemplate = titleCandidate != null
                ? titleCandidate
                : FindAnyObjectByType<TMP_Text>(FindObjectsInactive.Include);
        }

        if (_levelTilePrefab == null)
        {
            _levelTilePrefab = Resources.Load<GameObject>("BusAway/LevelSelectTile");
        }
    }

    private static T FindDescendant<T>(Transform root, string name) where T : Component
    {
        if (root == null)
        {
            return null;
        }

        foreach (var component in root.GetComponentsInChildren<T>(true))
        {
            if (component.name == name)
            {
                return component;
            }
        }

        return null;
    }

    private static GameObject CreateUiObject(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void ApplyImageStyle(Image target, Image template, Color tint)
    {
        if (target == null)
        {
            return;
        }

        if (template != null)
        {
            target.sprite = template.sprite;
            target.type = template.type;
            target.preserveAspect = template.preserveAspect;
            target.material = template.material;
        }

        target.color = tint;
        target.raycastTarget = true;
    }

    private static void StretchToParent(RectTransform rectTransform)
    {
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
    }
}

public class LevelSelectTileView : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image background;
    [SerializeField] private TMP_Text label;

    public Button Button
    {
        get
        {
            EnsureReferences();
            return button;
        }
    }

    public TMP_Text Label
    {
        get
        {
            EnsureReferences();
            return label;
        }
    }

    public Image Background
    {
        get
        {
            EnsureReferences();
            return background;
        }
    }

    private void Awake()
    {
        EnsureReferences();
    }

    public void EnsureReferences()
    {
        if (button == null)
        {
            button = GetComponent<Button>();
        }

        if (background == null)
        {
            background = GetComponent<Image>();
        }

        if (label == null)
        {
            label = GetComponentInChildren<TMP_Text>(true);
        }
    }

    public void Configure(int levelNumber, bool unlocked, Color unlockedColor, Color lockedColor, UnityEngine.Events.UnityAction onClick)
    {
        EnsureReferences();

        if (label != null)
        {
            label.text = levelNumber.ToString();
            label.color = unlocked ? Color.white : new Color(0.88f, 0.9f, 0.93f, 1f);
        }

        if (background != null)
        {
            background.color = unlocked ? unlockedColor : lockedColor;
        }

        if (button == null)
        {
            return;
        }

        button.onClick.RemoveAllListeners();
        button.interactable = unlocked;
        if (unlocked && onClick != null)
        {
            button.onClick.AddListener(onClick);
        }
    }
}
}