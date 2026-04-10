using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BusAway
{

public static class BusAwayLevelBuilder
{
    public static BusAwayBuiltLevel Build(GameDataSO levelData, int fallbackSeed)
    {
        var seed = levelData.routeSeed != 0 ? levelData.routeSeed : fallbackSeed + 1;
        var random = new System.Random(seed);
        var busColors = BuildBusColors(levelData);
        var builtLevel = new BusAwayBuiltLevel
        {
            width = Mathf.Max(levelData.width, 7),
            height = Mathf.Max(levelData.height, 8),
            totalPassengerCount = Mathf.Max(1, levelData.totalPassengerCount),
            waitingAreaCapacity = Mathf.Max(1, levelData.waitingAreaCapacity),
            sourceRowCount = Mathf.Max(1, levelData.sourceRowCount),
            minBusLoad = Mathf.Max(1, levelData.minBusLoad),
            maxBusLoad = Mathf.Max(levelData.minBusLoad, levelData.maxBusLoad),
            dockCount = ResolveDockCount(levelData, busColors),
            starThresholds = CloneStarThresholds(levelData.starThresholds)
        };

        builtLevel.pickupPoint = BusAwayRouteGenerator.ResolvePickupPoint(levelData, builtLevel.width, builtLevel.height);
        builtLevel.sharedRoute = ResolveSharedRoute(levelData, busColors, builtLevel, seed);
        builtLevel.waitingAreaPoint = ResolveWaitingAreaPoint(levelData, builtLevel.pickupPoint, builtLevel.height);
        builtLevel.sourceQueuePoint = ResolveSourceQueuePoint(levelData, builtLevel.waitingAreaPoint);
        builtLevel.passengerTotals = AllocatePassengerTotals(builtLevel.totalPassengerCount, busColors, random);

        builtLevel.docks = ResolveDocks(levelData, builtLevel.sharedRoute, busColors, builtLevel.dockCount, builtLevel.passengerTotals,
            builtLevel.minBusLoad, builtLevel.maxBusLoad, random);

        builtLevel.sourceQueueGroups = BuildSourceQueueGroups(builtLevel.passengerTotals, builtLevel.minBusLoad, random);

        return builtLevel;
    }

    private static List<GameColors> BuildBusColors(GameDataSO levelData)
    {
        var busColors = new List<GameColors>();
        if (levelData.busColorList != null)
        {
            foreach (var color in levelData.busColorList)
            {
                if (color == GameColors.DEFAULT || busColors.Contains(color))
                {
                    continue;
                }

                busColors.Add(color);
            }
        }

        if (busColors.Count == 0)
        {
            busColors.Add(GameColors.BLUE);
        }

        return busColors;
    }

    private static BusAwayRouteDefinition ResolveSharedRoute(GameDataSO levelData, IReadOnlyList<GameColors> busColors,
        BusAwayBuiltLevel builtLevel, int seed)
    {
        if (levelData.busAwayRoutes != null && levelData.busAwayRoutes.Count > 0 && levelData.busAwayRoutes[0] != null &&
            levelData.busAwayRoutes[0].HasValidPoints)
        {
            var storedRoute = levelData.busAwayRoutes[0];
            var closedPoints = BusAwayRouteMath.BuildExplicitClosedLoop(storedRoute.points);
            return new BusAwayRouteDefinition
            {
                vehicleColor = busColors[0],
                speed = Mathf.Max(2.5f, storedRoute.speed),
                pickupWaypointIndex = Mathf.Clamp(storedRoute.pickupWaypointIndex, 0, Mathf.Max(0, closedPoints.Count - 2)),
                unloadWaypointIndex = Mathf.Clamp(storedRoute.unloadWaypointIndex, 0, Mathf.Max(0, closedPoints.Count - 2)),
                points = closedPoints
            };
        }

        return BusAwayRouteGenerator.GenerateSharedLoopRoute(
            busColors,
            builtLevel.width,
            builtLevel.height,
            builtLevel.pickupPoint,
            Mathf.Max(levelData.routeStartPointCount, busColors.Count),
            seed,
            levelData.routeShape);
    }

    private static Dictionary<GameColors, int> AllocatePassengerTotals(int totalPassengerCount, IReadOnlyList<GameColors> colors,
        System.Random random)
    {
        var totals = new Dictionary<GameColors, int>();
        if (colors.Count == 0)
        {
            return totals;
        }

        var baseCount = totalPassengerCount / colors.Count;
        var remainder = totalPassengerCount % colors.Count;
        foreach (var color in colors)
        {
            totals[color] = Mathf.Max(1, baseCount);
        }

        for (var i = 0; i < remainder; i++)
        {
            totals[colors[i % colors.Count]]++;
        }

        for (var i = 0; i < colors.Count * 3; i++)
        {
            var fromIndex = random.Next(colors.Count);
            var toIndex = random.Next(colors.Count);
            if (fromIndex == toIndex)
            {
                continue;
            }

            var fromColor = colors[fromIndex];
            var toColor = colors[toIndex];
            if (totals[fromColor] <= 1)
            {
                continue;
            }

            totals[fromColor]--;
            totals[toColor]++;
        }

        return totals;
    }

    private static List<BusAwayDockDefinition> ResolveDocks(GameDataSO levelData, BusAwayRouteDefinition sharedRoute,
        IReadOnlyList<GameColors> colors, int dockCount, IReadOnlyDictionary<GameColors, int> passengerTotals, int minBusLoad, int maxBusLoad,
        System.Random random)
    {
        var generatedDocks = BusAwayRouteGenerator.GenerateDockDefinitions(sharedRoute, colors, dockCount);
        var docks = new List<BusAwayDockDefinition>(dockCount);
        var dispatchQueue = BuildDispatchQueue(passengerTotals, minBusLoad, maxBusLoad, random);
        var dispatchesByDock = new List<List<BusAwayDispatchDefinition>>(dockCount);

        for (var i = 0; i < dockCount; i++)
        {
            dispatchesByDock.Add(new List<BusAwayDispatchDefinition>());
        }

        for (var i = 0; i < dispatchQueue.Count; i++)
        {
            dispatchesByDock[i % dockCount].Add(dispatchQueue[i]);
        }

        for (var i = 0; i < dockCount; i++)
        {
            var fallbackColor = colors[i % colors.Count];
            var existingDock = levelData.busAwayDocks != null && i < levelData.busAwayDocks.Count
                ? levelData.busAwayDocks[i]
                : null;
            var fallbackDock = generatedDocks.Count > i ? generatedDocks[i] : new BusAwayDockDefinition { color = fallbackColor };
            var dockPoint = existingDock != null && existingDock.dockPoint != Vector3.zero
                ? existingDock.dockPoint
                : fallbackDock.dockPoint;
            var entryPoint = existingDock != null && existingDock.entryPoint != Vector3.zero
                ? existingDock.entryPoint
                : fallbackDock.entryPoint;

            var fallbackDirection = fallbackDock.dockPoint - fallbackDock.entryPoint;
            fallbackDirection.y = 0f;
            if (fallbackDirection.sqrMagnitude <= 0.0001f)
            {
                fallbackDirection = dockPoint - entryPoint;
                fallbackDirection.y = 0f;
            }

            if (fallbackDirection.sqrMagnitude <= 0.0001f)
            {
                fallbackDirection = Vector3.forward;
            }

            var dockOffset = dockPoint - entryPoint;
            dockOffset.y = 0f;
            if (dockOffset.magnitude < 4f)
            {
                dockPoint = entryPoint + fallbackDirection.normalized * 4.35f;
            }

            var dockDispatches = dispatchesByDock[i]
                .Select(dispatch => new BusAwayDispatchDefinition
                {
                    color = dispatch.color,
                    targetLoad = dispatch.targetLoad
                })
                .ToList();
            var previewColor = dockDispatches.Count > 0
                ? dockDispatches[0].color
                : (existingDock != null && existingDock.color != GameColors.DEFAULT ? existingDock.color : fallbackDock.color);

            docks.Add(new BusAwayDockDefinition
            {
                color = previewColor,
                dockPoint = dockPoint,
                entryPoint = entryPoint,
                dispatchQueue = dockDispatches,
                busLoadQueue = new List<int>()
            });
        }

        return docks;
    }

    private static List<BusAwayDispatchDefinition> BuildDispatchQueue(
        IReadOnlyDictionary<GameColors, int> passengerTotals,
        int minBusLoad,
        int maxBusLoad,
        System.Random random)
    {
        var dispatchQueue = new List<BusAwayDispatchDefinition>();
        foreach (var passengerTotal in passengerTotals)
        {
            var loads = BuildBusLoadQueue(passengerTotal.Value, minBusLoad, maxBusLoad, random);
            for (var i = 0; i < loads.Count; i++)
            {
                dispatchQueue.Add(new BusAwayDispatchDefinition
                {
                    color = passengerTotal.Key,
                    targetLoad = loads[i]
                });
            }
        }

        dispatchQueue.Shuffle(random);
        return dispatchQueue;
    }

    private static List<int> BuildBusLoadQueue(int totalPassengers, int minBusLoad, int maxBusLoad, System.Random random)
    {
        minBusLoad = Mathf.Max(1, minBusLoad);
        maxBusLoad = Mathf.Max(minBusLoad, maxBusLoad);

        var minBusCount = Mathf.CeilToInt(totalPassengers / (float)maxBusLoad);
        var maxBusCount = Mathf.Max(1, Mathf.FloorToInt(totalPassengers / (float)minBusLoad));
        if (minBusCount > maxBusCount)
        {
            minBusCount = maxBusCount = Mathf.Max(1, minBusCount);
        }

        var busCount = minBusCount == maxBusCount
            ? minBusCount
            : random.Next(minBusCount, maxBusCount + 1);

        var loads = Enumerable.Repeat(minBusLoad, busCount).ToList();
        var remaining = totalPassengers - minBusLoad * busCount;
        if (remaining < 0)
        {
            loads.Clear();
            loads.Add(totalPassengers);
            return loads;
        }

        while (remaining > 0)
        {
            var index = random.Next(loads.Count);
            if (loads[index] >= maxBusLoad)
            {
                continue;
            }

            loads[index]++;
            remaining--;
        }

        loads.Shuffle(random);
        return loads;
    }

    private static List<int> BuildSourceGroups(int totalPassengers, int minBusLoad, System.Random random)
    {
        var groups = new List<int>();
        var remaining = totalPassengers;
        var minGroupSize = Mathf.Max(4, minBusLoad / 4);
        var maxGroupSize = Mathf.Max(minGroupSize, minBusLoad);

        while (remaining > 0)
        {
            var nextGroup = Mathf.Min(remaining, random.Next(minGroupSize, maxGroupSize + 1));
            groups.Add(nextGroup);
            remaining -= nextGroup;
        }

        groups.Shuffle(random);
        return groups;
    }

    private static List<BusAwaySourceGroupData> BuildSourceQueueGroups(
        IReadOnlyDictionary<GameColors, int> passengerTotals,
        int minBusLoad,
        System.Random random)
    {
        var queueGroups = new List<BusAwaySourceGroupData>();
        var nextGroupId = 1;

        foreach (var passengerTotal in passengerTotals)
        {
            var groups = BuildSourceGroups(passengerTotal.Value, minBusLoad, random);
            foreach (var group in groups)
            {
                queueGroups.Add(new BusAwaySourceGroupData
                {
                    id = nextGroupId++,
                    color = passengerTotal.Key,
                    count = group
                });
            }
        }

        queueGroups.Shuffle(random);
        return queueGroups;
    }

    private static Vector3 ResolveWaitingAreaPoint(GameDataSO levelData, Vector3 pickupPoint, int height)
    {
        if (levelData.waitingAreaPosition != Vector3.zero)
        {
            return levelData.waitingAreaPosition;
        }

        return new Vector3(pickupPoint.x, 0.6f, Mathf.Max(-2f, pickupPoint.z - Mathf.Max(4.2f, height * 0.48f)));
    }

    private static Vector3 ResolveSourceQueuePoint(GameDataSO levelData, Vector3 waitingAreaPoint)
    {
        if (levelData.sourceQueuePosition != Vector3.zero)
        {
            return levelData.sourceQueuePosition;
        }

        return waitingAreaPoint + new Vector3(0f, 0f, -3.7f);
    }

    private static BusAwayStarThresholds CloneStarThresholds(BusAwayStarThresholds source)
    {
        if (source == null)
        {
            return new BusAwayStarThresholds();
        }

        return new BusAwayStarThresholds
        {
            oneStarSeconds = Mathf.Max(1f, source.oneStarSeconds),
            twoStarSeconds = Mathf.Max(1f, source.twoStarSeconds),
            threeStarSeconds = Mathf.Max(1f, source.threeStarSeconds)
        };
    }

    private static int ResolveDockCount(GameDataSO levelData, IReadOnlyList<GameColors> busColors)
    {
        if (levelData.dockCount > 0)
        {
            return levelData.dockCount;
        }

        if (levelData.busAwayDocks != null && levelData.busAwayDocks.Count > 0)
        {
            return levelData.busAwayDocks.Count;
        }

        return Mathf.Max(1, busColors.Count);
    }
}

internal static class BusAwayLevelBuilderListExtensions
{
    public static void Shuffle<T>(this IList<T> list, System.Random random)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var swapIndex = random.Next(i + 1);
            (list[i], list[swapIndex]) = (list[swapIndex], list[i]);
        }
    }
}
}