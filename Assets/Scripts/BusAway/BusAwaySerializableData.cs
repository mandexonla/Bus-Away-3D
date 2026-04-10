using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusAway
{

[Serializable]
public enum BusAwayRouteShape
{
    Circle = 0,
    Square = 1
}

[Serializable]
public class BusAwayRouteDefinition
{
    public GameColors vehicleColor = GameColors.DEFAULT;
    public float speed = 4.5f;
    public int pickupWaypointIndex = 4;
    public int unloadWaypointIndex = 7;
    public List<Vector3> points = new();

    public bool HasValidPoints => points != null && points.Count >= 6;
}

[Serializable]
public class BusAwayDispatchDefinition
{
    public GameColors color;
    public int targetLoad;
}

[Serializable]
public class BusAwayDockDefinition
{
    public GameColors color;
    public Vector3 dockPoint;
    public Vector3 entryPoint;
    public List<BusAwayDispatchDefinition> dispatchQueue = new();
    public List<int> busLoadQueue = new();
}

[Serializable]
public class BusAwaySourceGroupData
{
    public int id;
    public GameColors color;
    public int count;
}

[Serializable]
public class BusAwayStarThresholds
{
    public float oneStarSeconds = 300f;
    public float twoStarSeconds = 180f;
    public float threeStarSeconds = 60f;
}

[Serializable]
public class BusAwayBuiltLevel
{
    public int width;
    public int height;
    public int totalPassengerCount;
    public int waitingAreaCapacity;
    public int sourceRowCount;
    public int minBusLoad;
    public int maxBusLoad;
    public int dockCount;
    public Vector3 pickupPoint;
    public Vector3 waitingAreaPoint;
    public Vector3 sourceQueuePoint;
    public BusAwayRouteDefinition sharedRoute;
    public Dictionary<GameColors, int> passengerTotals = new();
    public List<BusAwaySourceGroupData> sourceQueueGroups = new();
    public List<BusAwayDockDefinition> docks = new();
    public BusAwayStarThresholds starThresholds = new();
}
}