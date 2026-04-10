using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace BusAway
{

[SelectionBase]
public class Vehicle : MonoBehaviour
{
    [SerializeField] private BusAttributes busAttributes;
    [SerializeField] private Transform vehicleDoor;
    [SerializeField] private List<GameObject> reservationFlags;

    [SerializeField] private GameObject planeWing;
    [SerializeField] private GameObject planeMotor;
    
    [Header("Booker Part")]
    //[SerializeField] private short bookerCount = 1;
    [SerializeField] public List<Booker> bookers;
    [SerializeField] private List<GameObject> bookersSittingInVehicle;
    [SerializeField] private List<GameObject> bookerSittingResHats;
    [SerializeField] public Renderer busRenderer;
    [SerializeField] private Animator doorAnim;
    [SerializeField] private Transform busAwayLabelAnchor;
    
    public bool isReserveRequired;
    public bool reservationArrive;
    [Range(1,3)] public short reservationInfo = 1; //Added reservation info
    public int noReservationCount = 0;
    public int reservationCount = 0;
    public int bookerCount = 0;
    private int _busAwayCapacity = 3;
    private BoxCollider _interactionCollider;
    private Transform _busAwayVisualRoot;
     
    private Transform stopPoint;
    private Transform exitPoint;
    private static readonly int DoorOpen = Animator.StringToHash("doorOpen");
    private const float BusAwayVisualYawOffset = -90f;

    public event Action<Vehicle> OnReach;
    public event Action<Vehicle> OnExit;
    
    public event Action<Vehicle> OnEnd;


    #region Getters&Setters
    public Transform StopPoint
    {
        get => stopPoint;
        set => stopPoint = value;
    }

    public Transform ExitPoint
    {
        get => exitPoint;
        set => exitPoint = value;
    }

    public BusAttributes Attributes
    {
        get => busAttributes;
        set => busAttributes = value;
    }

    public Animator DoorAnim
    {
        get => doorAnim;
        set => doorAnim = value;
    }

    public List<GameObject> BookersSittingInVehicle
    {
        get => bookersSittingInVehicle;
        set => bookersSittingInVehicle = value;
    }

    public Transform VehicleDoor => vehicleDoor;

    public List<GameObject> BookerSittingResHats
    {
        get => bookerSittingResHats;
        set => bookerSittingResHats = value;
    }

    public List<GameObject> ReservationFlags
    {
        get => reservationFlags;
        set => reservationFlags = value;
    }

    public Transform BusAwayLabelAnchor => busAwayLabelAnchor != null ? busAwayLabelAnchor : transform;

    public int BusAwayCapacity => _busAwayCapacity;
    public int RemainingBusAwaySeats => Mathf.Max(0, _busAwayCapacity - bookerCount);
    public bool HasBusAwayPassengers => bookerCount > 0;

    #endregion

    public void PrepareForBusAway(GameColors vehicleColor, int capacity)
    {
        _busAwayCapacity = Mathf.Max(1, capacity);
        Attributes.VehicleColor = vehicleColor;
        EnsureBusAwayVisualRoot();

        isReserveRequired = false;
        reservationArrive = true;
        reservationInfo = 1;
        noReservationCount = 0;
        reservationCount = 0;
        bookerCount = 0;
        bookers ??= new List<Booker>();
        bookers.Clear();

        foreach (var reservationFlag in reservationFlags)
        {
            reservationFlag.SetActive(false);
        }

        foreach (var seat in bookersSittingInVehicle)
        {
            seat.SetActive(false);
        }

        foreach (var reservationHatObject in bookerSittingResHats)
        {
            reservationHatObject.SetActive(false);
        }

        SetDoorOpen(false);
        EnsureInteractionCollider();
    }

    public void AttachBusAwayPassenger(Booker passenger)
    {
        if (bookerCount >= _busAwayCapacity)
        {
            return;
        }

        if (bookerCount < bookersSittingInVehicle.Count)
        {
            bookersSittingInVehicle[bookerCount].SetActive(true);
        }

        bookerCount++;
    }

    public void ClearBusAwayPassengers()
    {
        for (var i = 0; i < bookersSittingInVehicle.Count; i++)
        {
            bookersSittingInVehicle[i].SetActive(false);
        }

        for (var i = 0; i < bookerSittingResHats.Count; i++)
        {
            bookerSittingResHats[i].SetActive(false);
        }

        if (bookers != null)
        {
            bookers.Clear();
        }
        bookerCount = 0;
    }

    public void SetDoorOpen(bool isOpen)
    {
        if (doorAnim != null)
        {
            doorAnim.SetBool(DoorOpen, isOpen);
        }
    }

    public void MoveVehicleToLine()
    {
        transform.DOMove(stopPoint.position, 1f).OnComplete(() =>
        {
            OnReach?.Invoke(this);
            if (LevelManager.Instance.CurrentLevel >= 30 && LevelManager.Instance.CurrentLevel < 40)
            {
                planeMotor.SetActive(false);
                planeWing.SetActive(false);
            }
            
        }).SetEase(Ease.OutQuart);
    }

    public void HandleExit()
    {
        if (bookerCount != 3)
        {
            return;
        }

        foreach (var booker in bookers)
        {
            booker.gameObject.SetActive(false);
        }

        if (LevelManager.Instance.CurrentLevel >= 30 && LevelManager.Instance.CurrentLevel < 40)
        {
            planeMotor.SetActive(true);
            planeWing.SetActive(true);
        }
        transform.DOMove(exitPoint.position, .5f).OnComplete(() =>
        {
            OnExit?.Invoke(this);
            OnEnd?.Invoke(this);
        }).SetEase(Ease.InQuart);
        
    }

    private void EnsureInteractionCollider()
    {
        _interactionCollider = GetComponent<BoxCollider>();
        if (_interactionCollider == null)
        {
            _interactionCollider = gameObject.AddComponent<BoxCollider>();
        }

        var renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            _interactionCollider.center = Vector3.zero;
            _interactionCollider.size = Vector3.one;
            return;
        }

        var bounds = renderers[0].bounds;
        for (var i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        _interactionCollider.center = transform.InverseTransformPoint(bounds.center);
        _interactionCollider.size = Vector3.Max(bounds.size, new Vector3(0.75f, 0.75f, 0.75f));
    }

    private void EnsureBusAwayVisualRoot()
    {
        if (_busAwayVisualRoot == null)
        {
            _busAwayVisualRoot = transform.Find("BusAwayVisualRoot");
        }

        if (_busAwayVisualRoot == null)
        {
            _busAwayVisualRoot = new GameObject("BusAwayVisualRoot").transform;
            _busAwayVisualRoot.SetParent(transform, false);

            var childList = new List<Transform>();
            for (var i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child == _busAwayVisualRoot)
                {
                    continue;
                }

                childList.Add(child);
            }

            foreach (var child in childList)
            {
                child.SetParent(_busAwayVisualRoot, true);
            }
        }

        _busAwayVisualRoot.localPosition = Vector3.zero;
        _busAwayVisualRoot.localRotation = Quaternion.Euler(0f, BusAwayVisualYawOffset, 0f);
        _busAwayVisualRoot.localScale = Vector3.one;
    }
}
}