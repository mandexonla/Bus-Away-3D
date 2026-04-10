using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

namespace BusAway
{

public class CountDown : MonoBehaviour
{
    [SerializeField] private int defaultHeartCount = 5;
    [SerializeField] private float defaultSeconds = 30 * 60;
    
    
    [SerializeField] private TMP_Text heartLeftText;
    [SerializeField] private int heartLeft;
    
    [SerializeField] private TMP_Text healthCount;

    [SerializeField] private int levelRepeatCount = 0;
    [SerializeField] private float _secondsPassedInGame;
    [SerializeField] private int earnedStars = 3;
    private DateTime _savedTime;
    private bool _showGameplayTimer;
    private int _lastDisplayedGameplaySecond = int.MinValue;

    public int HeartLeft => heartLeft;
    public int EarnedStars => earnedStars;

    public int LevelRepeatCount
    {
        get => levelRepeatCount;
        set => levelRepeatCount = value;
    }

    public static CountDown Instance { get; private set; }

    private void Awake() 
    { 
        // If there is an instance, and it's not me, delete myself.
    
        if (Instance != null && Instance != this) 
        { 
            Destroy(this); 
        } 
        else 
        { 
            Instance = this; 
        } 
    }
    void OnApplicationQuit()
    {
        // Convert the current time to a long, then to a string, and save it
        string savedTime = DateTime.Now.ToBinary().ToString();
        PlayerPrefs.SetString("SavedTime", savedTime);
        PlayerPrefs.SetInt("Heart", heartLeft);
        PlayerPrefs.SetFloat("SecondsPassed", _secondsPassedInGame);
    }

    void Start()
    {
        SetHeartCount();

        SetSeconds();
        
        StartCoroutine(CountTime());
    }

    private void SetHeartCount()
    {
        heartLeft = PlayerPrefs.HasKey("Heart") ? PlayerPrefs.GetInt("Heart") : defaultHeartCount;
        heartLeftText.SetText(heartLeft.ToString());
    }

    private void SetSeconds()
    {
        if (!PlayerPrefs.HasKey("SecondsPassed"))
        {
            _secondsPassedInGame = defaultSeconds;
            DisplayHeartTimer();
        }
        else
        {
            if(heartLeft != defaultHeartCount)
                _secondsPassedInGame = PlayerPrefs.GetFloat("SecondsPassed");
            else
            {
                _secondsPassedInGame = defaultSeconds;
            }
        }

        if (heartLeft >= 5) return;
        if (!PlayerPrefs.HasKey("SavedTime")) return;
        
        // Get the saved time string, convert it to a long, then to a DateTime
        string savedTime = PlayerPrefs.GetString("SavedTime");
        long savedTimeBinary = Convert.ToInt64(savedTime);
        DateTime lastTime = DateTime.FromBinary(savedTimeBinary);

        // Calculate the difference between the current time and the saved time
        TimeSpan timePassedSpan = DateTime.Now - lastTime;
        
        var timePassed = (int) timePassedSpan.TotalSeconds;
        var diff = timePassed - _secondsPassedInGame;
        
        if (diff > 0)
        {
            heartLeft = defaultHeartCount;
        }
        else
        {
            _secondsPassedInGame = Mathf.Abs(diff);
        }
    }

    private void Update()
    {
        if(heartLeft == 5) return;
        _secondsPassedInGame -= Time.deltaTime;
    }

    private IEnumerator CountTime()
    {
        while (true)
        {
            if (heartLeft < 5)
            {
                if (!_showGameplayTimer)
                {
                    DisplayHeartTimer();
                }

                if (_secondsPassedInGame <= 0)
                {
                    heartLeft = 5;
                    heartLeftText.SetText(heartLeft.ToString());
                    _secondsPassedInGame = defaultSeconds;
                    if (!_showGameplayTimer)
                    {
                        DisplayHeartTimer();
                    }
                }
            }
            yield return new WaitForSeconds(1);
        }

    }

    private void DisplayHeartTimer()
    {
        DisplaySeconds(_secondsPassedInGame);
    }

    public void StartGameplayTimer(BusAwayStarThresholds thresholds, float loseGraceSeconds)
    {
        SetEarnedStars(3);
        _showGameplayTimer = true;
        _lastDisplayedGameplaySecond = int.MinValue;
        UpdateGameplayTimer(0f, thresholds, loseGraceSeconds);
    }

    public void UpdateGameplayTimer(float elapsedSeconds, BusAwayStarThresholds thresholds, float loseGraceSeconds)
    {
        if (healthCount == null || thresholds == null)
        {
            return;
        }

        _showGameplayTimer = true;
        var loseDeadline = Mathf.Max(1f, thresholds.oneStarSeconds + Mathf.Max(0f, loseGraceSeconds));
        var remainingSeconds = Mathf.Max(0f, loseDeadline - Mathf.Max(0f, elapsedSeconds));
        var displayedSeconds = Mathf.CeilToInt(remainingSeconds);
        if (displayedSeconds == _lastDisplayedGameplaySecond)
        {
            return;
        }

        _lastDisplayedGameplaySecond = displayedSeconds;
        DisplaySeconds(displayedSeconds);
    }

    public void StopGameplayTimer(bool restoreHeartTimer = true)
    {
        _showGameplayTimer = false;
        _lastDisplayedGameplaySecond = int.MinValue;
        if (restoreHeartTimer)
        {
            DisplayHeartTimer();
        }
    }

    public void CompleteGameplayTimer(float elapsedSeconds, BusAwayStarThresholds thresholds, float loseGraceSeconds)
    {
        SetEarnedStars(CalculateStars(elapsedSeconds, thresholds, loseGraceSeconds));
        UpdateGameplayTimer(elapsedSeconds, thresholds, loseGraceSeconds);
        _showGameplayTimer = false;
    }

    public int CalculateStars(float elapsedSeconds, BusAwayStarThresholds thresholds, float loseGraceSeconds)
    {
        if (thresholds == null)
        {
            return 3;
        }

        var threeStarDeadline = Mathf.Max(0f, Mathf.Min(thresholds.threeStarSeconds, thresholds.twoStarSeconds, thresholds.oneStarSeconds));
        var twoStarDeadline = Mathf.Max(threeStarDeadline, Mathf.Min(thresholds.twoStarSeconds, thresholds.oneStarSeconds));
        var oneStarDeadline = Mathf.Max(twoStarDeadline, thresholds.oneStarSeconds + Mathf.Max(0f, loseGraceSeconds));
        var elapsed = Mathf.Max(0f, elapsedSeconds);

        if (elapsed <= threeStarDeadline)
        {
            return 3;
        }

        if (elapsed <= twoStarDeadline)
        {
            return 2;
        }

        if (elapsed <= oneStarDeadline)
        {
            return 1;
        }

        return 0;
    }

    public void SetEarnedStars(int starCount)
    {
        earnedStars = Mathf.Clamp(starCount, 0, 3);
    }

    private void DisplaySeconds(float secondsValue)
    {
        if (healthCount == null)
        {
            return;
        }

        var clampedSeconds = Mathf.Max(0, Mathf.CeilToInt(secondsValue));
        var minutes = clampedSeconds / 60;
        var seconds = clampedSeconds % 60;
        healthCount.text = $"{minutes:00}:{seconds:00}";
    }

    public void DecreaseHeart()
    {
        heartLeft--;
        levelRepeatCount++;
        SetEarnedStars(Mathf.Max(1, 3 - levelRepeatCount));
        heartLeftText.SetText(heartLeft.ToString());
    }

    public void ResetValues()
    {
        LevelRepeatCount = 0;
        SetEarnedStars(3);
    }

    public bool HasEnoughHeart()
    {
        return heartLeft > 0;
    }
}
}