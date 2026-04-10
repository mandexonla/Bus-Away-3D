using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using BusAway.CameraSystem;

namespace BusAway
{

public class BusAwayGameController : MonoBehaviour
{
    private const float MinimumBusGap = 5.8f;
    private const float LoopEntryClearance = 6.2f;
    private const float RoadVisualWidth = 2.7f;
    private const float OneStarLoseGraceSeconds = 10f;

    private readonly List<BusAwayBusController> _activeBuses = new();
    private readonly List<BusAwayDockController> _docks = new();
    private readonly List<GameObject> _routeVisuals = new();

    private BusAwayPassengerPool _passengerPool;
    private BusAwayWaitingAreaController _waitingArea;
    private BusAwaySourceQueueController _sourceQueue;
    private BusAwayBackgroundController _background;
    private Transform _runtimeRoot;
    private BusAwayBuiltLevel _currentLevel;
    private bool _winTriggered;
    private float _elapsedTime;
    private Vector3 _pickupPoint;
    private Vector3[] _routeSamples = System.Array.Empty<Vector3>();
    private float[] _routeCumulativeLengths = System.Array.Empty<float>();
    private float _routeLoopLength;
    private float _pickupDistance;

    public static BusAwayGameController Instance { get; private set; }

    public bool IsActiveMode { get; private set; }

    public static BusAwayGameController GetOrCreate()
    {
        if (Instance != null)
        {
            return Instance;
        }

        var gameObject = new GameObject("BusAwayGameController");
        Instance = gameObject.AddComponent<BusAwayGameController>();
        DontDestroyOnLoad(gameObject);
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Update()
    {
        if (!IsActiveMode)
        {
            return;
        }

        if (!_winTriggered)
        {
            _elapsedTime += Time.deltaTime;
            UpdateGameplayTimer();
            if (HasTimedOut())
            {
                TriggerLoseByTime();
                return;
            }
        }

        var travelAllowances = BuildTravelAllowances();
        for (var i = 0; i < _activeBuses.Count; i++)
        {
            var activeBus = _activeBuses[i];
            if (activeBus == null)
            {
                continue;
            }

            var maxTravelDistance = float.PositiveInfinity;
            if (travelAllowances != null && travelAllowances.TryGetValue(activeBus, out var allowance))
            {
                maxTravelDistance = allowance;
            }

            activeBus.Tick(Time.deltaTime, maxTravelDistance);
        }
    }

    public void LoadLevel(GameDataSO levelData, int levelIndex)
    {
        ClearLevel();

        IsActiveMode = true;
        _winTriggered = false;
        _elapsedTime = 0f;
        _currentLevel = BusAwayLevelBuilder.Build(levelData, levelIndex + 11);
        _pickupPoint = _currentLevel.pickupPoint;
        CacheRouteSamples(_currentLevel.sharedRoute);
        CountDown.Instance?.StartGameplayTimer(_currentLevel.starThresholds, OneStarLoseGraceSeconds);

        GridManager.Instance.width = _currentLevel.width;
        GridManager.Instance.height = _currentLevel.height;
        GridManager.Instance.SetGameData(levelData);
        GridManager.Instance.InitializeBusAwayBoard();
        CameraController.Instance.ApplyBusAwayView(_currentLevel);

        _runtimeRoot = new GameObject("BusAwayRuntime").transform;
        _runtimeRoot.SetParent(transform);
        _background = new BusAwayBackgroundController(_runtimeRoot, _currentLevel);

        _passengerPool = new BusAwayPassengerPool(GridManager.Instance.bookerContainer, _runtimeRoot);
        _waitingArea = new BusAwayWaitingAreaController(
            _passengerPool,
            _runtimeRoot,
            _currentLevel.waitingAreaPoint,
            _currentLevel.waitingAreaCapacity,
            _currentLevel.sourceRowCount,
            _currentLevel.passengerTotals.Keys);

        _sourceQueue = new BusAwaySourceQueueController(
            _runtimeRoot,
            _currentLevel.sourceQueuePoint,
            _waitingArea,
            _passengerPool,
            _currentLevel.sourceQueueGroups,
            _currentLevel.sourceRowCount);

        CreateRouteVisual();

        foreach (var dockDefinition in _currentLevel.docks)
        {
            var dockController = new BusAwayDockController(_runtimeRoot, _currentLevel.sharedRoute, dockDefinition);
            _docks.Add(dockController);
        }

        foreach (var dockController in _docks)
        {
            TrySpawnBusFromDock(dockController);
        }
    }

    public void ClearLevel()
    {
        StopAllCoroutines();
        IsActiveMode = false;
        CountDown.Instance?.StopGameplayTimer();

        foreach (var activeBus in _activeBuses)
        {
            activeBus.ForceClear();
        }

        _activeBuses.Clear();

        foreach (var dock in _docks)
        {
            dock.Clear();
        }

        _docks.Clear();

        _sourceQueue?.Clear();
        _sourceQueue = null;

        _background?.Clear();
        _background = null;

        _waitingArea?.Clear();
        _waitingArea = null;

        _passengerPool?.Clear();
        _passengerPool = null;

        foreach (var routeVisual in _routeVisuals)
        {
            if (routeVisual != null)
            {
                Destroy(routeVisual);
            }
        }

        _routeVisuals.Clear();

        if (_runtimeRoot != null)
        {
            Destroy(_runtimeRoot.gameObject);
            _runtimeRoot = null;
        }

        _currentLevel = null;
        _winTriggered = false;
        _elapsedTime = 0f;
        _pickupPoint = Vector3.zero;
        _routeSamples = System.Array.Empty<Vector3>();
        _routeCumulativeLengths = System.Array.Empty<float>();
        _routeLoopLength = 0f;
        _pickupDistance = 0f;
    }

    public bool HandleClick(Vector3 screenPosition)
    {
        if (!IsActiveMode)
        {
            return false;
        }

        var cameraToUse = SelectionManager.Instance != null
            ? SelectionManager.Instance.MainCamera
            : Camera.main;
        if (cameraToUse == null)
        {
            return false;
        }

        var ray = cameraToUse.ScreenPointToRay(screenPosition);
        var hits = Physics.RaycastAll(ray, 200f);
        if (hits.Length == 0)
        {
            return false;
        }

        System.Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));
        foreach (var hit in hits)
        {
            var sourceStack = hit.collider.GetComponentInParent<BusAwaySourceStackView>();
            if (sourceStack == null)
            {
                continue;
            }

            return _sourceQueue != null && _sourceQueue.TryReleaseGroup(sourceStack.GroupId);
        }

        return false;
    }

    public IEnumerator BoardPassengers(BusAwayBusController busController)
    {
        if (_waitingArea == null || busController == null)
        {
            yield break;
        }

        yield return _waitingArea.BoardPassengers(busController.Vehicle, busController.Color, busController.RefreshLoadLabel);
        TryFinishLevel();
    }

    public void NotifyBusCompleted(BusAwayBusController busController, BusAwayDockController dockController)
    {
        _activeBuses.Remove(busController);
        dockController.NotifyBusCompleted();

        if (busController.Vehicle != null)
        {
            Destroy(busController.Vehicle.gameObject);
        }

        TrySpawnBusFromDock(dockController);
        TryFinishLevel();
    }

    public bool IsLoopEntryClear(BusAwayBusController requester, float entryDistance)
    {
        if (_routeLoopLength <= 0.001f)
        {
            return true;
        }

        for (var i = 0; i < _activeBuses.Count; i++)
        {
            var candidate = _activeBuses[i];
            if (candidate == null || candidate == requester || !candidate.ParticipatesInTraffic)
            {
                continue;
            }

            var gapAhead = BusAwayRouteMath.ForwardDistance(entryDistance, candidate.RouteDistance, _routeLoopLength);
            var gapBehind = BusAwayRouteMath.ForwardDistance(candidate.RouteDistance, entryDistance, _routeLoopLength);
            if (gapAhead < LoopEntryClearance || gapBehind < LoopEntryClearance)
            {
                return false;
            }
        }

        return true;
    }

    public bool HasWaitingPassengers(GameColors color)
    {
        return _waitingArea != null && _waitingArea.GetColorCount(color) > 0;
    }

    private void TrySpawnBusFromDock(BusAwayDockController dockController)
    {
        if (!dockController.TryDispatch(out var dispatch))
        {
            return;
        }

        var busView = VehicleManager.Instance.InstantiateBus(dispatch.color, _runtimeRoot);
        var entryDistance = CalculateRouteDistance(dockController.EntryPoint);
        var busController = new BusAwayBusController(
            this,
            busView,
            dispatch.color,
            _currentLevel.sharedRoute,
            dockController,
            dispatch.targetLoad,
            _routeSamples,
            _routeCumulativeLengths,
            _routeLoopLength,
            _pickupDistance,
            entryDistance);
        _activeBuses.Add(busController);
        busController.Start();
    }

    private void TryFinishLevel()
    {
        if (_winTriggered || !IsActiveMode || _currentLevel == null)
        {
            return;
        }

        if (_sourceQueue != null && _sourceQueue.TotalRemaining > 0)
        {
            return;
        }

        if (_waitingArea != null && _waitingArea.TotalCount > 0)
        {
            return;
        }

        if (_activeBuses.Count > 0)
        {
            return;
        }

        if (_docks.Any(dock => !dock.IsCompleted))
        {
            return;
        }

        _winTriggered = true;
        CountDown.Instance?.CompleteGameplayTimer(_elapsedTime, _currentLevel.starThresholds, OneStarLoseGraceSeconds);
        UIManager.Instance.GameEndsWithWin();
    }

    private void UpdateGameplayTimer()
    {
        if (_currentLevel == null)
        {
            return;
        }

        CountDown.Instance?.UpdateGameplayTimer(_elapsedTime, _currentLevel.starThresholds, OneStarLoseGraceSeconds);
    }

    private bool HasTimedOut()
    {
        if (_currentLevel?.starThresholds == null)
        {
            return false;
        }

        return _elapsedTime > _currentLevel.starThresholds.oneStarSeconds + OneStarLoseGraceSeconds;
    }

    private void TriggerLoseByTime()
    {
        if (_winTriggered)
        {
            return;
        }

        _winTriggered = true;
        IsActiveMode = false;
        StopAllCoroutines();
        CountDown.Instance?.CompleteGameplayTimer(_elapsedTime, _currentLevel?.starThresholds, OneStarLoseGraceSeconds);
        UIManager.Instance.GameEndsWithLose();
    }

    private void CreateRouteVisual()
    {
        var routeRoot = new GameObject("SharedLoopRoad");
        routeRoot.transform.SetParent(_runtimeRoot);

        var roadMesh = BusAwayRouteMath.BuildRoadMesh(_routeSamples, RoadVisualWidth);
        if (roadMesh == null && _currentLevel?.sharedRoute?.points != null)
        {
            roadMesh = BusAwayRouteMath.BuildRoadMesh(_currentLevel.sharedRoute.points, RoadVisualWidth);
        }

        if (roadMesh != null)
        {
            CreateRoadMeshObject("RoadMesh", routeRoot.transform, roadMesh, _routeLoopLength);
        }

        if (_currentLevel?.docks != null)
        {
            for (var i = 0; i < _currentLevel.docks.Count; i++)
            {
                var connectorMesh = BuildDockConnectorMesh(_currentLevel.docks[i]);
                if (connectorMesh == null)
                {
                    continue;
                }

                var connectorLength = Vector3.Distance(_currentLevel.docks[i].dockPoint, _currentLevel.docks[i].entryPoint);
                CreateRoadMeshObject($"DockConnector_{i + 1}", routeRoot.transform, connectorMesh, connectorLength);
            }
        }

        _routeVisuals.Add(routeRoot);
    }

    private void CreateRoadMeshObject(string name, Transform parent, Mesh mesh, float roadLength)
    {
        if (mesh == null)
        {
            return;
        }

        var roadObject = new GameObject(name);
        roadObject.transform.SetParent(parent, false);
        var meshFilter = roadObject.AddComponent<MeshFilter>();
        meshFilter.sharedMesh = mesh;

        var meshRenderer = roadObject.AddComponent<MeshRenderer>();
        var baseRoadMaterial = VehicleManager.Instance.BusAwayRoadMaterial;
        if (baseRoadMaterial != null)
        {
            var roadMaterialInstance = new Material(baseRoadMaterial);
            var roadTileX = Mathf.Max(1f, roadLength * 0.22f);
            roadMaterialInstance.mainTextureScale = new Vector2(roadTileX, 1f);
            if (roadMaterialInstance.HasProperty("_Cull"))
            {
                roadMaterialInstance.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            }

            if (roadMaterialInstance.HasProperty("_CullMode"))
            {
                roadMaterialInstance.SetFloat("_CullMode", (float)UnityEngine.Rendering.CullMode.Off);
            }

            meshRenderer.sharedMaterial = roadMaterialInstance;
        }

        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
    }

    private Mesh BuildDockConnectorMesh(BusAwayDockDefinition dockDefinition)
    {
        if (dockDefinition == null)
        {
            return null;
        }

        var entryDistance = CalculateRouteDistance(dockDefinition.entryPoint);
        var entryForward = BusAwayRouteMath.EvaluateForwardAtDistance(_routeSamples, _routeCumulativeLengths, entryDistance, _routeLoopLength);
        var dockForward = (dockDefinition.entryPoint - dockDefinition.dockPoint).normalized;
        if (dockForward.sqrMagnitude <= 0.0001f)
        {
            dockForward = entryForward.sqrMagnitude > 0.0001f ? -entryForward : Vector3.forward;
        }

        if (entryForward.sqrMagnitude <= 0.0001f)
        {
            entryForward = dockForward;
        }

        var connectorPoints = new List<Vector3>
        {
            dockDefinition.dockPoint,
            dockDefinition.dockPoint + dockForward * 1.55f,
            dockDefinition.entryPoint - entryForward.normalized * 1.25f,
            dockDefinition.entryPoint
        };

        var sampledConnector = BusAwayRouteMath.SampleCatmullRom(connectorPoints, 10);
        return BusAwayRouteMath.BuildOpenRoadMesh(sampledConnector, RoadVisualWidth);
    }

    private Dictionary<BusAwayBusController, float> BuildTravelAllowances()
    {
        var trafficSnapshots = BuildTrafficSnapshots();
        if (trafficSnapshots.Count == 0)
        {
            return null;
        }

        var allowances = new Dictionary<BusAwayBusController, float>(trafficSnapshots.Count);
        if (trafficSnapshots.Count == 1)
        {
            allowances[trafficSnapshots[0].Bus] = float.PositiveInfinity;
            return allowances;
        }

        trafficSnapshots.Sort((left, right) => left.RouteDistance.CompareTo(right.RouteDistance));
        for (var i = 0; i < trafficSnapshots.Count; i++)
        {
            var current = trafficSnapshots[i];
            var next = trafficSnapshots[(i + 1) % trafficSnapshots.Count];
            var gapToFront = BusAwayRouteMath.ForwardDistance(current.RouteDistance, next.RouteDistance, _routeLoopLength);
            allowances[current.Bus] = Mathf.Max(0f, gapToFront - MinimumBusGap);
        }

        return allowances;
    }

    private List<TrafficSnapshot> BuildTrafficSnapshots()
    {
        var snapshots = new List<TrafficSnapshot>(_activeBuses.Count);
        for (var i = 0; i < _activeBuses.Count; i++)
        {
            var bus = _activeBuses[i];
            if (bus == null || !bus.ParticipatesInTraffic)
            {
                continue;
            }

            snapshots.Add(new TrafficSnapshot
            {
                Bus = bus,
                RouteDistance = bus.RouteDistance
            });
        }

        return snapshots;
    }

    private void CacheRouteSamples(BusAwayRouteDefinition route)
    {
        if (route?.points != null)
        {
            route.points = BusAwayRouteMath.BuildExplicitClosedLoop(route.points);
        }

        _routeSamples = route?.points != null
            ? BusAwayRouteMath.SampleClosedLoopCatmullRom(route.points, 40)
            : System.Array.Empty<Vector3>();
        _routeCumulativeLengths = BusAwayRouteMath.BuildCumulativeLengths(_routeSamples);
        _routeLoopLength = _routeCumulativeLengths.Length > 0 ? _routeCumulativeLengths[_routeCumulativeLengths.Length - 1] : 0f;
        _pickupDistance = CalculateRouteDistance(_pickupPoint);
    }

    private float CalculateRouteDistance(Vector3 position)
    {
        if (_routeSamples == null || _routeSamples.Length < 2 || _routeCumulativeLengths == null || _routeCumulativeLengths.Length < 2)
        {
            return 0f;
        }

        var bestDistance = float.MaxValue;
        var bestRouteDistance = 0f;
        var flattenedPosition = new Vector3(position.x, 0f, position.z);

        for (var i = 1; i < _routeSamples.Length; i++)
        {
            var segmentStart = new Vector3(_routeSamples[i - 1].x, 0f, _routeSamples[i - 1].z);
            var segmentEnd = new Vector3(_routeSamples[i].x, 0f, _routeSamples[i].z);
            var segment = segmentEnd - segmentStart;
            var segmentLengthSquared = segment.sqrMagnitude;
            if (segmentLengthSquared <= 0.0001f)
            {
                continue;
            }

            var t = Mathf.Clamp01(Vector3.Dot(flattenedPosition - segmentStart, segment) / segmentLengthSquared);
            var closestPoint = Vector3.Lerp(segmentStart, segmentEnd, t);
            var distance = (flattenedPosition - closestPoint).sqrMagnitude;
            if (distance >= bestDistance)
            {
                continue;
            }

            bestDistance = distance;
            var segmentLength = Mathf.Sqrt(segmentLengthSquared);
            bestRouteDistance = _routeCumulativeLengths[i - 1] + segmentLength * t;
        }

        return bestRouteDistance;
    }

    private struct TrafficSnapshot
    {
        public BusAwayBusController Bus;
        public float RouteDistance;
    }
}

internal sealed class BusAwayBackgroundController
{
    private readonly List<Material> _runtimeMaterials = new();
    private readonly Transform _root;

    public BusAwayBackgroundController(Transform parent, BusAwayBuiltLevel level)
    {
        _root = new GameObject("BusAwayBackground").transform;
        _root.SetParent(parent, false);

        ApplyCameraBackdrop();
        Build(level);
    }

    public void Clear()
    {
        if (_root != null)
        {
            Object.Destroy(_root.gameObject);
        }

        for (var i = 0; i < _runtimeMaterials.Count; i++)
        {
            if (_runtimeMaterials[i] != null)
            {
                Object.Destroy(_runtimeMaterials[i]);
            }
        }

        _runtimeMaterials.Clear();
    }

    private void Build(BusAwayBuiltLevel level)
    {
        if (level == null)
        {
            return;
        }

        var bounds = CollectBounds(level);
        var pavement = new Color(0.86f, 0.89f, 0.84f);
        var pavementLine = new Color(0.73f, 0.77f, 0.73f);
        var curb = new Color(0.68f, 0.64f, 0.58f);
        var facade = new Color(0.93f, 0.84f, 0.67f);
        var facadeShadow = new Color(0.72f, 0.60f, 0.43f);
        var trim = new Color(0.98f, 0.92f, 0.79f);
        var windowDark = new Color(0.25f, 0.19f, 0.15f);
        var windowGlass = new Color(0.90f, 0.91f, 0.86f);
        var treeDark = new Color(0.16f, 0.45f, 0.09f);
        var treeLight = new Color(0.20f, 0.69f, 0.16f);
        var planter = new Color(0.86f, 0.74f, 0.53f);
        var gardenGrass = new Color(0.60f, 0.76f, 0.50f);
        var gardenSoil = new Color(0.76f, 0.67f, 0.53f);

        var pavementMaterial = CreateMaterial(pavement, 0.04f);
        var pavementLineMaterial = CreateMaterial(pavementLine, 0.03f);
        var curbMaterial = CreateMaterial(curb, 0.06f);
        var facadeMaterial = CreateMaterial(facade, 0.06f);
        var facadeShadowMaterial = CreateMaterial(facadeShadow, 0.12f);
        var trimMaterial = CreateMaterial(trim, 0.05f);
        var windowDarkMaterial = CreateMaterial(windowDark, 0.08f);
        var windowGlassMaterial = CreateMaterial(windowGlass, 0.03f);
        var treeDarkMaterial = CreateMaterial(treeDark, 0.08f);
        var treeLightMaterial = CreateMaterial(treeLight, 0.06f);
        var planterMaterial = CreateMaterial(planter, 0.05f);
        var gardenGrassMaterial = CreateMaterial(gardenGrass, 0.05f);
        var gardenSoilMaterial = CreateMaterial(gardenSoil, 0.04f);

        var streetCenterX = bounds.CenterX;
        var streetStartZ = bounds.MinZ - 16f;
        var streetEndZ = bounds.MaxZ + 14f;
        var streetDepth = streetEndZ - streetStartZ;
        var streetWidth = Mathf.Max(12f, bounds.Width + 5.6f);
        var sidewalkWidth = streetWidth + 8.6f;
        var backdropRowZ = streetEndZ - 3.6f;
        var gardenZ = backdropRowZ - 5.3f;
        var buildingCount = 5;
        var buildingSpacing = Mathf.Min(5.4f, sidewalkWidth / Mathf.Max(1, buildingCount));

        CreatePavement(new Vector3(streetCenterX, -0.28f, streetStartZ + streetDepth * 0.5f), sidewalkWidth, streetDepth, pavementMaterial, pavementLineMaterial);
        CreateCube("RoadBorderLeft", _root, new Vector3(streetCenterX - streetWidth * 0.5f - 0.28f, -0.04f, streetStartZ + streetDepth * 0.5f),
            new Vector3(0.24f, 0.22f, streetDepth), curbMaterial);
        CreateCube("RoadBorderRight", _root, new Vector3(streetCenterX + streetWidth * 0.5f + 0.28f, -0.04f, streetStartZ + streetDepth * 0.5f),
            new Vector3(0.24f, 0.22f, streetDepth), curbMaterial);

        for (var i = 0; i < buildingCount; i++)
        {
            var x = streetCenterX + (i - (buildingCount - 1) * 0.5f) * buildingSpacing;
            var widthScale = i % 2 == 0 ? 4.3f : 3.9f;
            var heightScale = 7.6f + (i % 3) * 1.4f;
            var depthScale = 3.6f + (i % 2) * 0.5f;
            CreateBuilding(new Vector3(x, 0f, backdropRowZ), new Vector3(widthScale, heightScale, depthScale),
                facadeMaterial, facadeShadowMaterial, windowGlassMaterial, Mathf.RoundToInt(heightScale / 1.3f), 4);
            CreateCube($"BuildingTrimBase_{i}", _root, new Vector3(x, 0.72f, backdropRowZ - depthScale * 0.5f - 0.04f),
                new Vector3(widthScale * 1.04f, 0.18f, 0.08f), trimMaterial);
        }

        CreateGardenStrip(new Vector3(streetCenterX, 0f, gardenZ), sidewalkWidth * 0.72f, 3.2f, gardenSoilMaterial, gardenGrassMaterial);
        CreatePlanter(_root, new Vector3(streetCenterX - 4.2f, 0f, gardenZ + 0.15f), planterMaterial, treeLightMaterial, treeDarkMaterial, 1.8f, 0.72f);
        CreatePlanter(_root, new Vector3(streetCenterX + 4.15f, 0f, gardenZ - 0.05f), planterMaterial, treeLightMaterial, treeDarkMaterial, 1.85f, 0.74f);
        CreatePineTree(_root, new Vector3(streetCenterX - 1.8f, 0f, gardenZ + 0.25f), 2.9f, treeLightMaterial, treeDarkMaterial);
        CreatePineTree(_root, new Vector3(streetCenterX + 2.05f, 0f, gardenZ - 0.1f), 3.15f, treeLightMaterial, treeDarkMaterial);
        var gardenShrub = CreateShrub(_root, new Vector3(streetCenterX, 0.24f, gardenZ - 0.08f), treeLightMaterial, 2.25f, 0.7f);
        CreateSphere("GardenAccent", gardenShrub, new Vector3(0.4f, 0.24f, 0f), new Vector3(0.52f, 0.34f, 0.36f), treeDarkMaterial);

        var waitingLeft = level.waitingAreaPoint + new Vector3(-4.25f, 0f, -0.15f);
        var waitingRight = level.waitingAreaPoint + new Vector3(4.25f, 0f, -0.15f);
        var sourceLeft = level.sourceQueuePoint + new Vector3(-3.8f, 0f, -1.25f);
        var sourceRight = level.sourceQueuePoint + new Vector3(3.8f, 0f, -1.25f);

        CreatePineTree(_root, waitingLeft + new Vector3(0f, 0f, 0.8f), 2.45f, treeLightMaterial, treeDarkMaterial);
        CreatePineTree(_root, waitingRight + new Vector3(0f, 0f, 0.75f), 2.45f, treeLightMaterial, treeDarkMaterial);
        CreatePlanter(_root, waitingLeft + new Vector3(0.2f, 0f, -0.9f), planterMaterial, treeLightMaterial, treeDarkMaterial, 1.35f, 0.56f);
        CreatePlanter(_root, waitingRight + new Vector3(-0.2f, 0f, -0.85f), planterMaterial, treeLightMaterial, treeDarkMaterial, 1.35f, 0.56f);

        CreatePineTree(_root, sourceLeft, 2.75f, treeLightMaterial, treeDarkMaterial);
        CreatePineTree(_root, sourceRight, 2.75f, treeLightMaterial, treeDarkMaterial);
        CreatePlanter(_root, level.sourceQueuePoint + new Vector3(-2.1f, 0f, 0.65f), planterMaterial, treeLightMaterial, treeDarkMaterial, 1.2f, 0.52f);
        CreatePlanter(_root, level.sourceQueuePoint + new Vector3(2.1f, 0f, 0.65f), planterMaterial, treeLightMaterial, treeDarkMaterial, 1.2f, 0.52f);
    }

    private void ApplyCameraBackdrop()
    {
        var mainCamera = Camera.main;
        if (mainCamera == null)
        {
            return;
        }

        mainCamera.clearFlags = CameraClearFlags.SolidColor;
        mainCamera.backgroundColor = new Color(0.33f, 0.78f, 0.96f, 1f);
    }

    private BoundsData CollectBounds(BusAwayBuiltLevel level)
    {
        var minX = float.MaxValue;
        var maxX = float.MinValue;
        var minZ = float.MaxValue;
        var maxZ = float.MinValue;

        void Include(Vector3 point)
        {
            minX = Mathf.Min(minX, point.x);
            maxX = Mathf.Max(maxX, point.x);
            minZ = Mathf.Min(minZ, point.z);
            maxZ = Mathf.Max(maxZ, point.z);
        }

        if (level.sharedRoute?.points != null)
        {
            for (var i = 0; i < level.sharedRoute.points.Count; i++)
            {
                Include(level.sharedRoute.points[i]);
            }
        }

        if (level.docks != null)
        {
            for (var i = 0; i < level.docks.Count; i++)
            {
                Include(level.docks[i].dockPoint);
                Include(level.docks[i].entryPoint);
            }
        }

        Include(level.pickupPoint);
        Include(level.waitingAreaPoint);
        Include(level.sourceQueuePoint + new Vector3(0f, 0f, -Mathf.Max(3.8f, level.sourceRowCount * 1.8f)));

        if (minX == float.MaxValue)
        {
            minX = -8f;
            maxX = 8f;
            minZ = -8f;
            maxZ = 8f;
        }

        return new BoundsData(minX, maxX, minZ, maxZ);
    }

    private void CreatePavement(Vector3 center, float width, float depth, Material pavementMaterial, Material lineMaterial)
    {
        CreateCube("PavementBase", _root, center, new Vector3(width, 0.42f, depth), pavementMaterial);

        var tileSize = 1.18f;
        var usableWidth = width * 0.92f;
        var usableDepth = depth * 0.96f;
        var lineThickness = 0.04f;
        var columns = Mathf.Max(1, Mathf.RoundToInt(usableWidth / tileSize));
        var rows = Mathf.Max(1, Mathf.RoundToInt(usableDepth / tileSize));
        var widthStep = usableWidth / columns;
        var depthStep = usableDepth / rows;

        for (var col = 1; col < columns; col++)
        {
            var offsetX = -usableWidth * 0.5f + widthStep * col;
            CreateCube($"TileLineX_{col}", _root, center + new Vector3(offsetX, 0.03f, 0f),
                new Vector3(lineThickness, 0.02f, usableDepth), lineMaterial);
        }

        for (var row = 1; row < rows; row++)
        {
            var offsetZ = -usableDepth * 0.5f + depthStep * row;
            CreateCube($"TileLineZ_{row}", _root, center + new Vector3(0f, 0.03f, offsetZ),
                new Vector3(usableWidth, 0.02f, lineThickness), lineMaterial);
        }
    }

    private void CreateGardenStrip(Vector3 center, float width, float depth, Material soilMaterial, Material grassMaterial)
    {
        CreateCube("GardenSoil", _root, new Vector3(center.x, -0.1f, center.z), new Vector3(width, 0.18f, depth), soilMaterial);
        CreateCube("GardenGrass", _root, new Vector3(center.x, -0.02f, center.z), new Vector3(width * 0.94f, 0.08f, depth * 0.84f), grassMaterial);
        CreateCube("GardenBorderFront", _root, new Vector3(center.x, 0.08f, center.z - depth * 0.5f), new Vector3(width, 0.16f, 0.16f), soilMaterial);
        CreateCube("GardenBorderBack", _root, new Vector3(center.x, 0.08f, center.z + depth * 0.5f), new Vector3(width, 0.16f, 0.16f), soilMaterial);
    }

    private void CreateStreetFacade(Vector3 basePosition, Vector3 size, bool onRight, Material bodyMaterial, Material shadowMaterial,
        Material trimMaterial, Material windowDarkMaterial, Material windowGlassMaterial)
    {
        var root = new GameObject(onRight ? "RightFacade" : "LeftFacade").transform;
        root.SetParent(_root, false);
        root.position = basePosition;

        CreateCube("Body", root, new Vector3(0f, size.y * 0.5f, 0f), size, bodyMaterial);
        var sideOffset = onRight ? -size.x * 0.47f : size.x * 0.47f;
        CreateCube("SideShadow", root, new Vector3(sideOffset, size.y * 0.5f, 0f),
            new Vector3(size.x * 0.08f, size.y * 0.98f, size.z * 1.02f), shadowMaterial);

        var bandHeights = new[] { 1.1f, size.y * 0.34f, size.y * 0.66f, size.y - 0.25f };
        for (var i = 0; i < bandHeights.Length; i++)
        {
            CreateCube($"TrimBand_{i}", root, new Vector3(0f, bandHeights[i], -size.z * 0.5f - 0.025f),
                new Vector3(size.x * 1.02f, 0.12f, 0.04f), trimMaterial);
        }

        var windowRows = Mathf.Clamp(Mathf.RoundToInt(size.y / 2.05f), 3, 6);
        var windowColumns = Mathf.Clamp(Mathf.RoundToInt(size.z / 1.45f), 3, 4);
        var floorHeight = (size.y - 2.1f) / windowRows;
        for (var row = 0; row < windowRows; row++)
        {
            var y = 1.55f + floorHeight * row;
            for (var col = 0; col < windowColumns; col++)
            {
                var z = -size.z * 0.33f + col * (size.z * 0.66f / Mathf.Max(1, windowColumns - 1));
                var x = onRight ? -size.x * 0.43f : size.x * 0.43f;
                CreateWindowSet(root, new Vector3(x, y, z), onRight, windowDarkMaterial, windowGlassMaterial);
            }
        }

        var doorX = onRight ? -size.x * 0.42f : size.x * 0.42f;
        CreateCube("DoorFrame", root, new Vector3(doorX, 0.9f, size.z * 0.26f), new Vector3(0.12f, 1.75f, 1.08f), shadowMaterial);
        CreateCube("DoorGlass", root, new Vector3(doorX + (onRight ? 0.05f : -0.05f), 0.9f, size.z * 0.26f), new Vector3(0.06f, 1.48f, 0.8f), windowGlassMaterial);
    }

    private void CreateWindowSet(Transform parent, Vector3 localCenter, bool onRight, Material frameMaterial, Material glassMaterial)
    {
        var frameX = onRight ? -0.03f : 0.03f;
        CreateCube("WindowFrame", parent, localCenter + new Vector3(frameX, 0f, 0f), new Vector3(0.08f, 0.78f, 0.72f), frameMaterial);
        CreateCube("WindowGlass", parent, localCenter + new Vector3(onRight ? 0.015f : -0.015f, 0f, 0f), new Vector3(0.04f, 0.58f, 0.54f), glassMaterial);
        CreateCube("WindowSill", parent, localCenter + new Vector3(frameX, -0.42f, 0f), new Vector3(0.12f, 0.07f, 0.84f), frameMaterial);
        CreateCube("WindowCap", parent, localCenter + new Vector3(frameX, 0.44f, 0f), new Vector3(0.12f, 0.07f, 0.84f), frameMaterial);
    }

    private void CreateAwning(Vector3 position, bool onRight, Material primaryMaterial, Material trimMaterial)
    {
        var root = new GameObject("Awning").transform;
        root.SetParent(_root, false);
        root.position = position;

        CreateCube("TopBar", root, Vector3.zero, new Vector3(0.16f, 0.12f, 1.55f), trimMaterial);
        var canopy = CreateCube("Canopy", root, new Vector3(onRight ? -0.58f : 0.58f, -0.12f, 0f), new Vector3(1.08f, 0.08f, 1.45f), primaryMaterial);
        canopy.localRotation = Quaternion.Euler(0f, 0f, onRight ? 18f : -18f);
        CreateCube("FrontTrim", root, new Vector3(onRight ? -1.04f : 1.04f, -0.26f, 0f), new Vector3(0.12f, 0.08f, 1.35f), trimMaterial);
    }

    private void CreatePlanter(Transform parent, Vector3 position, Material planterMaterial, Material leafMaterial, Material leafShadowMaterial, float width, float height)
    {
        var root = new GameObject("Planter").transform;
        root.SetParent(parent, false);
        root.position = position;

        CreateCube("Base", root, new Vector3(0f, 0.24f, 0f), new Vector3(width, 0.48f, width * 0.52f), planterMaterial);
        var shrub = CreateShrub(root, Vector3.zero, leafMaterial, width * 0.72f, height);
        shrub.localPosition = new Vector3(0f, 0.26f, 0f);
        CreateSphere("LeafAccent", root, new Vector3(width * 0.12f, height * 0.65f, 0f), new Vector3(width * 0.3f, height * 0.55f, width * 0.24f), leafShadowMaterial);
    }

    private void CreatePineTree(Transform parent, Vector3 position, float height, Material leafMaterial, Material trunkMaterial)
    {
        var root = new GameObject("PineTree").transform;
        root.SetParent(parent, false);
        root.position = position;

        CreateCube("Trunk", root, new Vector3(0f, height * 0.18f, 0f), new Vector3(0.18f, height * 0.36f, 0.18f), trunkMaterial);
        CreateConeLike("Layer1", root, new Vector3(0f, height * 0.34f, 0f), new Vector3(height * 0.48f, height * 0.54f, height * 0.48f), leafMaterial);
        CreateConeLike("Layer2", root, new Vector3(0f, height * 0.58f, 0f), new Vector3(height * 0.38f, height * 0.44f, height * 0.38f), leafMaterial);
        CreateConeLike("Layer3", root, new Vector3(0f, height * 0.79f, 0f), new Vector3(height * 0.28f, height * 0.36f, height * 0.28f), leafMaterial);
    }

    private void CreateLampPost(Vector3 position, float height, Material poleMaterial, Material lightMaterial)
    {
        var root = new GameObject("LampPost").transform;
        root.SetParent(_root, false);
        root.position = position;

        CreateCube("Pole", root, new Vector3(0f, height * 0.5f, 0f), new Vector3(0.09f, height, 0.09f), poleMaterial);
        CreateCube("Arm", root, new Vector3(0.18f, height * 0.82f, 0f), new Vector3(0.38f, 0.06f, 0.06f), poleMaterial);
        CreateSphere("Light", root, new Vector3(0.34f, height * 0.72f, 0f), new Vector3(0.18f, 0.18f, 0.18f), lightMaterial);
        CreateCube("Base", root, new Vector3(0f, 0.08f, 0f), new Vector3(0.18f, 0.16f, 0.18f), poleMaterial);
    }

    private void CreateBench(Transform parent, Vector3 position, bool facingRight, Material woodMaterial, Material metalMaterial)
    {
        var root = new GameObject("Bench").transform;
        root.SetParent(parent, false);
        root.position = position;
        root.localRotation = Quaternion.Euler(0f, facingRight ? 18f : -18f, 0f);

        CreateCube("Seat", root, new Vector3(0f, 0.34f, 0f), new Vector3(0.86f, 0.08f, 0.28f), woodMaterial);
        CreateCube("Back", root, new Vector3(0f, 0.64f, -0.12f), new Vector3(0.86f, 0.08f, 0.28f), woodMaterial).localRotation = Quaternion.Euler(-20f, 0f, 0f);
        CreateCube("LegLeft", root, new Vector3(-0.32f, 0.18f, 0f), new Vector3(0.06f, 0.36f, 0.06f), metalMaterial);
        CreateCube("LegRight", root, new Vector3(0.32f, 0.18f, 0f), new Vector3(0.06f, 0.36f, 0.06f), metalMaterial);
        CreateCube("BackSupportLeft", root, new Vector3(-0.32f, 0.43f, -0.1f), new Vector3(0.06f, 0.38f, 0.06f), metalMaterial).localRotation = Quaternion.Euler(-18f, 0f, 0f);
        CreateCube("BackSupportRight", root, new Vector3(0.32f, 0.43f, -0.1f), new Vector3(0.06f, 0.38f, 0.06f), metalMaterial).localRotation = Quaternion.Euler(-18f, 0f, 0f);
    }

    private void CreatePocketPark(Vector3 position, float width, Material treeLightMaterial, Material treeDarkMaterial,
        Material planterMaterial, Material benchWoodMaterial, Material benchMetalMaterial)
    {
        var root = new GameObject("PocketPark").transform;
        root.SetParent(_root, false);
        root.position = position;

        CreateCube("ParkBase", root, new Vector3(0f, 0.04f, 0f), new Vector3(width, 0.08f, 2.2f), planterMaterial);
        CreatePlanter(root, new Vector3(-width * 0.26f, 0f, 0.18f), planterMaterial, treeLightMaterial, treeDarkMaterial, 1.45f, 0.85f);
        CreatePlanter(root, new Vector3(width * 0.24f, 0f, -0.08f), planterMaterial, treeLightMaterial, treeDarkMaterial, 1.55f, 0.92f);
        CreateBench(root, new Vector3(-width * 0.08f, 0f, 0.55f), false, benchWoodMaterial, benchMetalMaterial);
    }

    private void CreateBuilding(Vector3 basePosition, Vector3 size, Material bodyMaterial, Material sideMaterial,
        Material windowMaterial, int floorCount, int windowColumns)
    {
        var buildingRoot = new GameObject("Building").transform;
        buildingRoot.SetParent(_root, false);
        buildingRoot.position = basePosition;

        CreateCube("Body", buildingRoot, new Vector3(0f, size.y * 0.5f, 0f), size, bodyMaterial);
        CreateCube("SideShadow", buildingRoot, new Vector3(size.x * 0.48f, size.y * 0.5f, 0f),
            new Vector3(size.x * 0.08f, size.y * 0.98f, size.z * 1.02f), sideMaterial);

        var floorStep = size.y / Mathf.Max(1, floorCount);
        for (var floor = 0; floor < floorCount; floor++)
        {
            var y = floorStep * 0.5f + floor * floorStep;
            CreateCube($"FloorBand_{floor}", buildingRoot, new Vector3(0f, y, -size.z * 0.5f - 0.012f),
                new Vector3(size.x * 0.92f, floorStep * 0.78f, 0.025f), windowMaterial);
        }

        for (var column = 1; column < windowColumns; column++)
        {
            var normalized = column / (float)windowColumns - 0.5f;
            CreateCube($"Column_{column}", buildingRoot, new Vector3(normalized * size.x * 0.84f, size.y * 0.5f, -size.z * 0.5f - 0.02f),
                new Vector3(0.035f, size.y * 0.88f, 0.026f), sideMaterial);
        }

        CreateCube("RoofLip", buildingRoot, new Vector3(0f, size.y + 0.1f, 0f), new Vector3(size.x * 1.04f, 0.2f, size.z * 1.04f), sideMaterial);
    }

    private void CreateBridge(Vector3 basePosition, Material bridgeMaterial, Material bridgeDarkMaterial)
    {
        var bridgeRoot = new GameObject("Bridge").transform;
        bridgeRoot.SetParent(_root, false);
        bridgeRoot.position = basePosition;

        CreateCube("Deck", bridgeRoot, new Vector3(0f, 0.32f, 0f), new Vector3(4.4f, 0.26f, 1.4f), bridgeMaterial);
        CreateCube("SupportLeft", bridgeRoot, new Vector3(-1.8f, 0.55f, 0f), new Vector3(0.18f, 0.55f, 0.18f), bridgeMaterial);
        CreateCube("SupportRight", bridgeRoot, new Vector3(1.8f, 0.55f, 0f), new Vector3(0.18f, 0.55f, 0.18f), bridgeMaterial);
        CreateCube("Rail", bridgeRoot, new Vector3(0f, 0.78f, 0f), new Vector3(4.6f, 0.08f, 0.1f), bridgeDarkMaterial);
        CreateCube("BeamA", bridgeRoot, new Vector3(-0.9f, 0.68f, 0f), new Vector3(0.08f, 0.42f, 0.08f), bridgeDarkMaterial).localRotation = Quaternion.Euler(0f, 0f, 50f);
        CreateCube("BeamB", bridgeRoot, new Vector3(0f, 0.68f, 0f), new Vector3(0.08f, 0.42f, 0.08f), bridgeDarkMaterial).localRotation = Quaternion.Euler(0f, 0f, -50f);
        CreateCube("BeamC", bridgeRoot, new Vector3(0.9f, 0.68f, 0f), new Vector3(0.08f, 0.42f, 0.08f), bridgeDarkMaterial).localRotation = Quaternion.Euler(0f, 0f, 50f);
    }

    private Transform CreateShrub(Transform parent, Vector3 position, Material shrubMaterial, float width, float height)
    {
        var shrubRoot = new GameObject("Shrub").transform;
        shrubRoot.SetParent(parent, false);
        shrubRoot.position = position;

        CreateSphere("Left", shrubRoot, new Vector3(-width * 0.25f, height * 0.35f, 0f), new Vector3(width * 0.55f, height * 0.72f, width * 0.55f), shrubMaterial);
        CreateSphere("Center", shrubRoot, new Vector3(0f, height * 0.42f, 0f), new Vector3(width * 0.68f, height * 0.84f, width * 0.62f), shrubMaterial);
        CreateSphere("Right", shrubRoot, new Vector3(width * 0.24f, height * 0.35f, 0f), new Vector3(width * 0.52f, height * 0.72f, width * 0.55f), shrubMaterial);
        return shrubRoot;
    }

    private void CreateTree(Vector3 position, Material treeMaterial)
    {
        var root = new GameObject("Tree").transform;
        root.SetParent(_root, false);
        root.position = position;

        var trunkMaterial = CreateMaterial(new Color(0.58f, 0.48f, 0.34f), 0.1f);
        CreateCube("Trunk", root, new Vector3(0f, 0.42f, 0f), new Vector3(0.14f, 0.84f, 0.14f), trunkMaterial);
        CreateConeLike("LeafLower", root, new Vector3(0f, 1.02f, 0f), new Vector3(0.72f, 1.05f, 0.72f), treeMaterial);
        CreateConeLike("LeafUpper", root, new Vector3(0f, 1.56f, 0f), new Vector3(0.52f, 0.82f, 0.52f), treeMaterial);
    }

    private void CreateCloudCluster(Vector3 center, Material topMaterial, Material bottomMaterial)
    {
        var root = new GameObject("Cloud").transform;
        root.SetParent(_root, false);
        root.position = center;

        CreateSphere("TopA", root, new Vector3(-1.2f, 0.18f, 0f), new Vector3(1.25f, 0.78f, 0.88f), topMaterial);
        CreateSphere("TopB", root, new Vector3(-0.3f, 0.28f, 0f), new Vector3(1.55f, 0.92f, 0.92f), topMaterial);
        CreateSphere("TopC", root, new Vector3(0.95f, 0.22f, 0f), new Vector3(1.35f, 0.84f, 0.86f), topMaterial);
        CreateSphere("TopD", root, new Vector3(1.8f, 0.1f, 0f), new Vector3(0.95f, 0.62f, 0.76f), topMaterial);
        CreateCube("Bottom", root, new Vector3(0f, -0.12f, 0f), new Vector3(4.8f, 0.22f, 0.9f), bottomMaterial);
    }

    private Transform CreateCube(string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        cube.name = name;
        cube.SetParent(parent, false);
        cube.localPosition = localPosition;
        cube.localScale = localScale;
        ApplyMaterial(cube, material);
        return cube;
    }

    private void CreateSphere(string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
    {
        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
        sphere.name = name;
        sphere.SetParent(parent, false);
        sphere.localPosition = localPosition;
        sphere.localScale = localScale;
        ApplyMaterial(sphere, material);
    }

    private void CreateConeLike(string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
    {
        var coneRoot = new GameObject(name).transform;
        coneRoot.SetParent(parent, false);
        coneRoot.localPosition = localPosition;

        CreateCube("Body", coneRoot, new Vector3(0f, localScale.y * 0.5f, 0f), new Vector3(localScale.x * 0.28f, localScale.y, localScale.z * 0.28f), material);
        CreateCube("Left", coneRoot, new Vector3(-localScale.x * 0.18f, localScale.y * 0.4f, 0f), new Vector3(localScale.x * 0.18f, localScale.y * 0.72f, localScale.z * 0.22f), material).localRotation = Quaternion.Euler(0f, 0f, 28f);
        CreateCube("Right", coneRoot, new Vector3(localScale.x * 0.18f, localScale.y * 0.4f, 0f), new Vector3(localScale.x * 0.18f, localScale.y * 0.72f, localScale.z * 0.22f), material).localRotation = Quaternion.Euler(0f, 0f, -28f);
    }

    private Material CreateMaterial(Color color, float smoothness)
    {
        Material material;
        if (VehicleManager.Instance != null)
        {
            material = VehicleManager.Instance.CreateBusAwayTintMaterial(color, smoothness);
        }
        else
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader);
            material.color = color;
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", smoothness);
            }
        }

        _runtimeMaterials.Add(material);
        return material;
    }

    private static void ApplyMaterial(Transform target, Material material)
    {
        if (target == null)
        {
            return;
        }

        var collider = target.GetComponent<Collider>();
        if (collider != null)
        {
            Object.Destroy(collider);
        }

        var renderer = target.GetComponent<MeshRenderer>();
        if (renderer == null)
        {
            return;
        }

        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private readonly struct BoundsData
    {
        public BoundsData(float minX, float maxX, float minZ, float maxZ)
        {
            MinX = minX;
            MaxX = maxX;
            MinZ = minZ;
            MaxZ = maxZ;
        }

        public float MinX { get; }
        public float MaxX { get; }
        public float MinZ { get; }
        public float MaxZ { get; }
        public float CenterX => (MinX + MaxX) * 0.5f;
        public float CenterZ => (MinZ + MaxZ) * 0.5f;
        public float Width => Mathf.Max(1f, MaxX - MinX);
        public float Depth => Mathf.Max(1f, MaxZ - MinZ);
    }
}
}