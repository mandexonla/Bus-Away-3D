using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace BusAway
{

public sealed class BusAwayBusController
{
    private readonly BusAwayGameController _owner;
    private readonly Vehicle _vehicle;
    private readonly BusAwayDockController _dock;
    private readonly GameColors _color;
    private readonly IReadOnlyList<Vector3> _routeSamples;
    private readonly IReadOnlyList<float> _routeCumulativeLengths;
    private readonly float _routeLoopLength;
    private readonly float _pickupDistance;
    private readonly float _entryDistance;
    private readonly int _targetLoad;
    private readonly float _speed;
    private readonly TextMeshPro _loadLabel;

    private Tween _enterTween;
    private bool _hasEnteredLoop;
    private bool _isEnteringLoop;
    private bool _isBoarding;
    private bool _isCompleting;
    private bool _isDisposed;
    private float _routeDistance;
    private float _distanceSinceFull = -1f;
    private float _distanceUntilDockReturn;

    public BusAwayBusController(
        BusAwayGameController owner,
        Vehicle vehicle,
        GameColors color,
        BusAwayRouteDefinition sharedRoute,
        BusAwayDockController dock,
        int targetLoad,
        IReadOnlyList<Vector3> routeSamples,
        IReadOnlyList<float> routeCumulativeLengths,
        float routeLoopLength,
        float pickupDistance,
        float entryDistance)
    {
        _owner = owner;
        _vehicle = vehicle;
        _dock = dock;
        _color = color;
        _routeSamples = routeSamples;
        _routeCumulativeLengths = routeCumulativeLengths;
        _routeLoopLength = routeLoopLength;
        _pickupDistance = pickupDistance;
        _entryDistance = entryDistance;
        _targetLoad = Mathf.Max(1, targetLoad);
        _speed = Mathf.Max(2.5f, sharedRoute.speed);

        _vehicle.PrepareForBusAway(_color, _targetLoad);
        _vehicle.transform.position = dock.DockPoint;
        var labelParent = _vehicle.BusAwayLabelAnchor;
        var labelOffset = labelParent == _vehicle.transform
            ? new Vector3(0f, 2.65f, 0f)
            : Vector3.zero;
        _loadLabel = BusAwayWorldTextFactory.CreateText("BusLoad", labelParent, labelOffset, 30f, UnityEngine.Color.white);
        RefreshLoadLabel();
    }

    public Vehicle Vehicle => _vehicle;
    public GameColors Color => _color;
    public int TargetLoad => _targetLoad;
    public int CurrentLoad => _vehicle.bookerCount;
    public bool IsBusy => _isEnteringLoop || _isBoarding || _isCompleting;
    public Vector3 Position => _vehicle != null ? _vehicle.transform.position : Vector3.zero;
    public bool ParticipatesInTraffic => (_hasEnteredLoop || _isEnteringLoop) && !_isCompleting && !_isDisposed;
    public float RouteDistance => _routeDistance;

    public void Start()
    {
        _owner.StartCoroutine(EnterLoop());
    }

    public void ForceClear()
    {
        _isDisposed = true;
        _hasEnteredLoop = false;
        _isEnteringLoop = false;
        _enterTween?.Kill();
        if (_vehicle != null)
        {
            _vehicle.transform.DOKill();
            Object.Destroy(_vehicle.gameObject);
        }
    }

    public void RefreshLoadLabel()
    {
        if (_loadLabel != null)
        {
            _loadLabel.text = $"{CurrentLoad}/{_targetLoad}";
        }
    }

    public void Tick(float deltaTime, float maxTravelDistance)
    {
        if (_isDisposed || _isCompleting || _isBoarding || _isEnteringLoop || !_hasEnteredLoop || _routeLoopLength <= 0.001f)
        {
            return;
        }

        var desiredTravel = Mathf.Min(_speed * deltaTime, Mathf.Max(0f, maxTravelDistance));
        if (desiredTravel <= 0.0001f)
        {
            return;
        }

        var previousDistance = _routeDistance;
        var nextDistance = BusAwayRouteMath.WrapDistance(previousDistance + desiredTravel, _routeLoopLength);

        if (CurrentLoad < _targetLoad &&
            _owner.HasWaitingPassengers(_color) &&
            BusAwayRouteMath.HasCrossedDistance(previousDistance, nextDistance, _pickupDistance, _routeLoopLength))
        {
            _routeDistance = _pickupDistance;
            UpdateTransformToRoute();
            _owner.StartCoroutine(HandlePickup());
            return;
        }

        _routeDistance = nextDistance;
        UpdateTransformToRoute();

        if (_distanceSinceFull >= 0f)
        {
            _distanceSinceFull += desiredTravel;
            if (_distanceSinceFull + 0.001f >= _distanceUntilDockReturn)
            {
                _owner.StartCoroutine(ReturnToDock());
            }
        }
    }

    private IEnumerator EnterLoop()
    {
        if (_routeLoopLength <= 0.001f)
        {
            yield break;
        }

        while (!_isDisposed && !_owner.IsLoopEntryClear(this, _entryDistance))
        {
            yield return null;
        }

        if (_isDisposed)
        {
            yield break;
        }

        _routeDistance = _entryDistance;
        _hasEnteredLoop = true;
        _isEnteringLoop = true;

        var entryPoint = BusAwayRouteMath.EvaluatePositionAtDistance(_routeSamples, _routeCumulativeLengths, _entryDistance, _routeLoopLength);
        var moveDirection = entryPoint - _vehicle.transform.position;
        OrientVehicle(moveDirection);

        var moveDuration = Mathf.Clamp(Vector3.Distance(_vehicle.transform.position, entryPoint) / 12f, 0.12f, 0.28f);
        _enterTween = _vehicle.transform.DOMove(entryPoint, moveDuration).SetEase(Ease.OutSine);
        while (_enterTween.active && _enterTween.IsPlaying())
        {
            yield return null;
        }

        if (_isDisposed)
        {
            yield break;
        }

        _vehicle.transform.position = entryPoint;
        _isEnteringLoop = false;
        UpdateTransformToRoute();
    }

    private IEnumerator HandlePickup()
    {
        if (_isBoarding || _isCompleting || _isDisposed)
        {
            yield break;
        }

        _isBoarding = true;
        _vehicle.SetDoorOpen(true);

        yield return _owner.BoardPassengers(this);

        _vehicle.SetDoorOpen(false);
        _isBoarding = false;

        if (CurrentLoad >= _targetLoad && _distanceSinceFull < 0f)
        {
            _distanceSinceFull = 0f;
            _distanceUntilDockReturn = BusAwayRouteMath.ForwardDistance(_routeDistance, _entryDistance, _routeLoopLength);
            if (_distanceUntilDockReturn <= 0.001f)
            {
                _distanceUntilDockReturn = _routeLoopLength;
            }
        }
    }

    private IEnumerator ReturnToDock()
    {
        if (_isCompleting || _isDisposed)
        {
            yield break;
        }

        _isCompleting = true;
        _hasEnteredLoop = false;
        _isEnteringLoop = false;
        _enterTween?.Kill();
        _vehicle.SetDoorOpen(false);

        OrientVehicle(_dock.DockPoint - _vehicle.transform.position);
        var exitDuration = Mathf.Clamp(Vector3.Distance(_vehicle.transform.position, _dock.DockPoint) / 11f, 0.24f, 0.45f);
        var exitTween = _vehicle.transform.DOMove(_dock.DockPoint, exitDuration).SetEase(Ease.InSine);
        while (exitTween.active && exitTween.IsPlaying())
        {
            yield return null;
        }

        if (_isDisposed)
        {
            yield break;
        }

        _owner.NotifyBusCompleted(this, _dock);
    }

    private void UpdateTransformToRoute()
    {
        var position = BusAwayRouteMath.EvaluatePositionAtDistance(_routeSamples, _routeCumulativeLengths, _routeDistance, _routeLoopLength);
        var forward = BusAwayRouteMath.EvaluateForwardAtDistance(_routeSamples, _routeCumulativeLengths, _routeDistance, _routeLoopLength);
        _vehicle.transform.position = position;
        OrientVehicle(forward);
    }

    private void OrientVehicle(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        _vehicle.transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
    }
}
}