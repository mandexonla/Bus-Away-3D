using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace BusAway
{

public sealed class BusAwayWaitingAreaController
{
    private readonly BusAwayPassengerPool _pool;
    private readonly Transform _root;
    private readonly Vector3 _anchor;
    private readonly int _capacity;
    private readonly int _rowCount;
    private readonly Dictionary<GameColors, List<Booker>> _passengersByColor = new();
    private TextMeshPro _counterLabel;
    private bool _isCleared;

    public BusAwayWaitingAreaController(BusAwayPassengerPool pool, Transform parent, Vector3 anchor, int capacity, int rowCount,
        IEnumerable<GameColors> colors)
    {
        _pool = pool;
        _anchor = anchor;
        _capacity = capacity;
        _rowCount = Mathf.Max(1, rowCount);

        _root = new GameObject("BusAwayWaitingArea").transform;
        _root.SetParent(parent);
        _root.position = anchor;

        foreach (var color in colors)
        {
            if (!_passengersByColor.ContainsKey(color))
            {
                _passengersByColor.Add(color, new List<Booker>());
            }
        }

        CreateVisual();
        RefreshCounter();
    }

    public int TotalCount => _passengersByColor.Values.Sum(list => list.Count);

    public bool CanAddGroup(int count)
    {
        return TotalCount + count <= _capacity;
    }

    public bool TryAddGroup(GameColors color, int count)
    {
        if (_isCleared || count <= 0 || !CanAddGroup(count))
        {
            return false;
        }

        if (!_passengersByColor.TryGetValue(color, out var passengers))
        {
            passengers = new List<Booker>();
            _passengersByColor.Add(color, passengers);
        }

        for (var i = 0; i < count; i++)
        {
            var passenger = _pool.Get(color);
            passenger.transform.localScale = Vector3.one * 0.45f;
            passenger.PrepareForBusAwayLane(color, GetWaitingSlotPosition(color, passengers.Count));
            passenger.transform.SetParent(_root);
            passengers.Add(passenger);
        }

        RefreshAllColors();
        RefreshCounter();
        return true;
    }

    public IEnumerator BoardPassengers(Vehicle vehicle, GameColors color, Action onBoarded)
    {
        if (_isCleared || vehicle == null || !_passengersByColor.TryGetValue(color, out var passengers) || passengers.Count == 0)
        {
            yield break;
        }

        while (!_isCleared && vehicle != null && vehicle.RemainingBusAwaySeats > 0 && passengers.Count > 0)
        {
            if (passengers.Count == 0)
            {
                yield break;
            }

            var passenger = passengers[0];
            passengers.RemoveAt(0);
            RefreshColor(color);
            RefreshCounter();

            var completed = false;
            var tween = passenger.BoardBusAwayVehicle(vehicle, () =>
            {
                vehicle.AttachBusAwayPassenger(passenger);
                _pool.Return(passenger);
                onBoarded?.Invoke();
                completed = true;
            });

            while (!_isCleared && !completed && tween != null && tween.active)
            {
                yield return null;
            }

            if (_isCleared)
            {
                yield break;
            }

            yield return new WaitForSeconds(0.03f);
        }
    }

    public int GetColorCount(GameColors color)
    {
        return _passengersByColor.TryGetValue(color, out var passengers) ? passengers.Count : 0;
    }

    public void Clear()
    {
        _isCleared = true;

        foreach (var passengers in _passengersByColor.Values)
        {
            foreach (var passenger in passengers)
            {
                passenger.transform.localScale = Vector3.one;
                _pool.Return(passenger);
            }

            passengers.Clear();
        }

        if (_root != null)
        {
            UnityEngine.Object.Destroy(_root.gameObject);
        }
    }

    private void CreateVisual()
    {
        var platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
        platform.name = "WaitingPlatform";
        platform.transform.SetParent(_root);
        platform.transform.localPosition = new Vector3(0f, -0.18f, 0f);
        platform.transform.localScale = new Vector3(6.4f, 0.14f, 2.05f);

        var renderer = platform.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = VehicleManager.Instance != null
                ? VehicleManager.Instance.CreateBusAwayTintMaterial(new Color(0.8f, 0.89f, 0.95f), 0.08f)
                : null;
        }

        CreateFrameBar("FrameLeft", new Vector3(-3.15f, 0.42f, 0f), new Vector3(0.14f, 0.82f, 0.16f));
        CreateFrameBar("FrameRight", new Vector3(3.15f, 0.42f, 0f), new Vector3(0.14f, 0.82f, 0.16f));
        CreateFrameBar("FrameTop", new Vector3(0f, 0.78f, 0f), new Vector3(6.4f, 0.12f, 0.16f));
        _counterLabel = BusAwayWorldTextFactory.CreateText("WaitingCounter", _root, new Vector3(0f, 0.9f, 0f), 28f, Color.black);
    }

    private void RefreshAllColors()
    {
        foreach (var color in _passengersByColor.Keys.ToList())
        {
            RefreshColor(color);
        }
    }

    private void RefreshColor(GameColors color)
    {
        if (!_passengersByColor.TryGetValue(color, out var passengers))
        {
            return;
        }

        for (var i = 0; i < passengers.Count; i++)
        {
            passengers[i].MoveToBusAwayLaneSlot(GetWaitingSlotPosition(color, i), 0.16f);
        }
    }

    private void RefreshCounter()
    {
        if (_counterLabel != null)
        {
            _counterLabel.text = $"{TotalCount}/{_capacity}";
        }
    }

    private Vector3 GetWaitingSlotPosition(GameColors color, int index)
    {
        var colorIndex = Mathf.Max(0, _passengersByColor.Keys.OrderBy(value => value).ToList().IndexOf(color));
        var laneSpacing = 0.9f;
        var xOrigin = (colorIndex - (_passengersByColor.Count - 1) * 0.5f) * laneSpacing;
        var row = index % _rowCount;
        var column = index / _rowCount;
        return _anchor + new Vector3(xOrigin + column * 0.18f, 0.02f, row * 0.24f);
    }

    private void CreateFrameBar(string name, Vector3 localPosition, Vector3 localScale)
    {
        var frameBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        frameBar.name = name;
        frameBar.transform.SetParent(_root);
        frameBar.transform.localPosition = localPosition;
        frameBar.transform.localScale = localScale;

        var renderer = frameBar.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = VehicleManager.Instance != null
                ? VehicleManager.Instance.CreateBusAwayTintMaterial(new Color(0.22f, 0.31f, 0.45f), 0.18f)
                : null;
        }
    }
}
}