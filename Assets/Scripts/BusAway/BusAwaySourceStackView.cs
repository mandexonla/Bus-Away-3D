using System.Collections.Generic;
using UnityEngine;

namespace BusAway
{

public class BusAwaySourceStackView : MonoBehaviour
{
    private const float SmallGroupScale = 0.46f;
    private const float MediumGroupScale = 0.42f;
    private const float LargeGroupScale = 0.38f;

    private int _groupId;
    private GameColors _color;
    private BusAwayPassengerPool _pool;
    private Transform _clickBase;
    private readonly List<Booker> _visualPassengers = new();
    private float _layoutWidth;
    private float _layoutDepth;

    public int GroupId => _groupId;
    public GameColors Color => _color;
    public float LayoutWidth => _layoutWidth;
    public float LayoutDepth => _layoutDepth;

    public void Initialize(int groupId, GameColors color, int remainingCount, BusAwayPassengerPool pool)
    {
        _groupId = groupId;
        _color = color;
        _pool = pool;
        name = $"SourceStack_{groupId}_{color}";

        _clickBase = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        _clickBase.SetParent(transform);
        _clickBase.localPosition = new Vector3(0f, 0.04f, 0f);
        _clickBase.localRotation = Quaternion.identity;

        var renderer = _clickBase.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.enabled = false;
        }

        var stackCollider = _clickBase.GetComponent<BoxCollider>();
        if (stackCollider != null)
        {
            stackCollider.center = Vector3.zero;
            stackCollider.size = Vector3.one;
        }

        BuildPassengerVisuals(remainingCount);
    }

    public void Clear()
    {
        for (var i = 0; i < _visualPassengers.Count; i++)
        {
            _pool?.Return(_visualPassengers[i]);
        }

        _visualPassengers.Clear();
    }

    private void BuildPassengerVisuals(int passengerCount)
    {
        var columnCount = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(passengerCount * 0.72f)), 3, 5);
        var rowCount = Mathf.CeilToInt(passengerCount / (float)columnCount);
        var visualScale = ResolvePassengerScale(passengerCount);
        var spacingX = visualScale * 0.72f;
        var spacingZ = visualScale * 0.76f;
        _layoutWidth = Mathf.Max(1.18f, (columnCount - 1) * spacingX + visualScale + 0.34f);
        _layoutDepth = Mathf.Max(1.36f, (rowCount - 1) * spacingZ + visualScale + 0.48f);

        if (_clickBase != null)
        {
            _clickBase.localScale = new Vector3(_layoutWidth, 0.2f, _layoutDepth);
        }

        for (var i = 0; i < passengerCount; i++)
        {
            var column = i % columnCount;
            var row = i / columnCount;
            var xOffset = (column - (columnCount - 1) * 0.5f) * spacingX;
            var zOffset = -row * spacingZ + (rowCount - 1) * spacingZ * 0.5f;
            var passenger = _pool.Get(_color);
            passenger.transform.SetParent(transform);
            passenger.transform.localScale = Vector3.one * visualScale;
            passenger.PrepareForBusAwayLane(_color, transform.TransformPoint(new Vector3(xOffset, 0.06f, zOffset)));
            _visualPassengers.Add(passenger);
        }
    }

    private static float ResolvePassengerScale(int passengerCount)
    {
        if (passengerCount <= 10)
        {
            return SmallGroupScale;
        }

        if (passengerCount <= 20)
        {
            return MediumGroupScale;
        }

        return LargeGroupScale;
    }
}
}