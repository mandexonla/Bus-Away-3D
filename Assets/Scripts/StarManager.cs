using System;
using UnityEngine;

namespace BusAway
{

public class StarManager : MonoBehaviour
{
    [SerializeField] private Transform starL;
    [SerializeField] private Transform starM;
    [SerializeField] private Transform starR;

    [SerializeField] private CountDown countDown;

    private void OnEnable()
    {
        HandleStars();
    }


    public void HandleStars()
    {
        var starCount = countDown != null ? countDown.EarnedStars : 3;
        starL.gameObject.SetActive(starCount >= 1);
        starM.gameObject.SetActive(starCount >= 2);
        starR.gameObject.SetActive(starCount >= 3);
    }
    
}
}