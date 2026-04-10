using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace BusAway
{

[CreateAssetMenu(fileName = "Data", menuName = "ScriptableObjects/GameData", order = 1)]
[System.Serializable]
public class GameDataSO : ScriptableObject
{
    public List<GameColors> busColorList;// DO NOT CHANGE NAME!!
    public List<ReservationVehicleAttributes> vehicleReservationList;

    //public Dictionary<Vector2, GameColors> bookerPositions;
    public List<CellData> charactersColorMap;

    [Header("Grid Width & Height")] 
    public int width;
    public int height;

    [Header("Bus Away Gameplay")]
    public bool legacyGameplay;
    public int routeStartPointCount;
    public int routeSeed;
    public BusAwayRouteShape routeShape = BusAwayRouteShape.Circle;
    public Vector3 pickupHubPosition;
    public Vector3 waitingAreaPosition;
    public Vector3 sourceQueuePosition;
    public int totalPassengerCount = 200;
    public int waitingAreaCapacity = 80;
    public int sourceRowCount = 3;
    public int minBusLoad = 12;
    public int maxBusLoad = 32;
    public int dockCount = 3;
    public BusAwayStarThresholds starThresholds = new();
    public List<BusAwayDockDefinition> busAwayDocks = new();
    public List<BusAwayRouteDefinition> busAwayRoutes = new();

}
}