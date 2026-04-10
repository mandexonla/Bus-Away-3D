using System.Collections.Generic;
using UnityEngine;

namespace BusAway
{

public static class BusAwayRouteGenerator
{
    public static BusAwayRouteDefinition GenerateSharedLoopRoute(
        IReadOnlyList<GameColors> busColors,
        int width,
        int height,
        Vector3 pickupPoint,
        int startPointCount,
        int seed,
        BusAwayRouteShape routeShape)
    {
        var fallbackColor = busColors != null && busColors.Count > 0 ? busColors[0] : GameColors.BLUE;
        var random = new System.Random(seed);
        var center = new Vector3((width - 1) * 0.5f, 0.6f, (height - 1) * 0.5f);
        var radiusX = Mathf.Max(3.25f, width * 0.5f - 0.35f);
        var radiusZ = Mathf.Max(3.25f, height * 0.5f - 0.55f);
        var shapeExponent = routeShape == BusAwayRouteShape.Square ? 8f : 2f;
        var jitterAmount = routeShape == BusAwayRouteShape.Square ? 0.06f : 0.12f;
        var dockingHalfLength = Mathf.Min(3.5f, width * 0.22f + 1.25f);
        var pickupEntry = pickupPoint + Vector3.left * dockingHalfLength;
        var pickupExit = pickupPoint + Vector3.right * dockingHalfLength;
        var routeCount = Mathf.Max(12, startPointCount * 4);

        var startAngle = -Mathf.PI * 0.5f;
        var approachAngle = startAngle - Mathf.Lerp(0.55f, 0.9f, (float)random.NextDouble());
        var unloadAngle = startAngle + Mathf.PI;
        var returnAngle = unloadAngle + Mathf.Lerp(0.55f, 0.9f, (float)random.NextDouble());
        var tailAngle = startAngle + Mathf.Lerp(0.3f, 0.55f, (float)random.NextDouble());

        var routePoints = new List<Vector3>
        {
            BuildShapePoint(center, radiusX, radiusZ, startAngle, shapeExponent, 0f),
            BuildShapePoint(center, radiusX, radiusZ,
                startAngle + Mathf.Lerp(0.18f, 0.32f, (float)random.NextDouble()),
                shapeExponent,
                RandomJitter(random, jitterAmount)),
            BuildShapePoint(center, radiusX, radiusZ, approachAngle, shapeExponent, RandomJitter(random, jitterAmount)),
            pickupEntry,
            pickupPoint,
            pickupExit
        };

        for (var i = 0; i < routeCount; i++)
        {
            var angle = ((Mathf.PI * 2f) / routeCount) * i - Mathf.PI * 0.5f;
            if (Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, startAngle * Mathf.Rad2Deg)) < 25f)
            {
                continue;
            }

            routePoints.Add(BuildShapePoint(center, radiusX, radiusZ, angle, shapeExponent, RandomJitter(random, jitterAmount)));
        }

        routePoints.Add(BuildShapePoint(center, radiusX * 0.84f, radiusZ * 0.84f, unloadAngle, shapeExponent,
            RandomJitter(random, routeShape == BusAwayRouteShape.Square ? 0.04f : 0.08f)));
        routePoints.Add(BuildShapePoint(center, radiusX, radiusZ, returnAngle, shapeExponent, RandomJitter(random, jitterAmount)));
        routePoints.Add(BuildShapePoint(center, radiusX, radiusZ, tailAngle, shapeExponent, RandomJitter(random, jitterAmount)));
        routePoints.Add(routePoints[0]);

        return new BusAwayRouteDefinition
        {
            vehicleColor = fallbackColor,
            speed = 4.5f + (float)random.NextDouble() * 1.5f,
            pickupWaypointIndex = 4,
            unloadWaypointIndex = Mathf.Max(6, routePoints.Count - 3),
            points = routePoints
        };
    }

    public static List<BusAwayDockDefinition> GenerateDockDefinitions(BusAwayRouteDefinition route, IReadOnlyList<GameColors> colors, int dockCount)
    {
        var docks = new List<BusAwayDockDefinition>();
        if (route == null || route.points == null || route.points.Count == 0 || colors == null || colors.Count == 0 || dockCount <= 0)
        {
            return docks;
        }

        var center = CalculateCenter(route.points);
        var usableCount = Mathf.Max(1, route.points.Count - 1);
        var pickupIndex = Mathf.Clamp(route.pickupWaypointIndex, 0, usableCount - 1);

        for (var i = 0; i < dockCount; i++)
        {
            var rawIndex = Mathf.RoundToInt(((float)i / dockCount) * usableCount);
            var routeIndex = (pickupIndex + 2 + rawIndex) % usableCount;
            if (Mathf.Abs(routeIndex - pickupIndex) <= 1)
            {
                routeIndex = (routeIndex + 2) % usableCount;
            }

            var loopPoint = route.points[routeIndex];
            var outward = loopPoint - center;
            outward.y = 0f;
            if (outward.sqrMagnitude <= 0.0001f)
            {
                outward = Vector3.right;
            }

            docks.Add(new BusAwayDockDefinition
            {
                color = colors[i % colors.Count],
                dockPoint = loopPoint + outward.normalized * 4.35f,
                entryPoint = loopPoint
            });
        }

        return docks;
    }

    public static int FindNearestRoutePointIndex(IReadOnlyList<Vector3> routePoints, Vector3 worldPoint)
    {
        if (routePoints == null || routePoints.Count == 0)
        {
            return 0;
        }

        var nearestIndex = 0;
        var nearestDistance = float.MaxValue;
        for (var i = 0; i < routePoints.Count; i++)
        {
            var distance = (routePoints[i] - worldPoint).sqrMagnitude;
            if (distance >= nearestDistance)
            {
                continue;
            }

            nearestDistance = distance;
            nearestIndex = i;
        }

        return nearestIndex;
    }

    public static List<BusAwayRouteDefinition> GenerateRoutes(
        IReadOnlyList<GameColors> busColors,
        int width,
        int height,
        Vector3 pickupPoint,
        int startPointCount,
        int seed,
        BusAwayRouteShape routeShape)
    {
        return new List<BusAwayRouteDefinition>
        {
            GenerateSharedLoopRoute(busColors, width, height, pickupPoint, startPointCount, seed, routeShape)
        };
    }

    public static Vector3 ResolvePickupPoint(GameDataSO levelData, int width, int height)
    {
        if (levelData != null && levelData.pickupHubPosition != Vector3.zero)
        {
            return levelData.pickupHubPosition;
        }

        return new Vector3((width - 1) * 0.5f, 0.6f, Mathf.Max(1.75f, height * 0.32f));
    }

    private static Vector3 BuildShapePoint(Vector3 center, float radiusX, float radiusZ, float angle, float exponent, float radialJitter)
    {
        var cos = Mathf.Cos(angle);
        var sin = Mathf.Sin(angle);
        var shapeX = Mathf.Sign(cos) * Mathf.Pow(Mathf.Abs(cos), 2f / exponent);
        var shapeZ = Mathf.Sign(sin) * Mathf.Pow(Mathf.Abs(sin), 2f / exponent);
        var point = new Vector3(center.x + shapeX * radiusX, 0.6f, center.z + shapeZ * radiusZ);

        if (Mathf.Abs(radialJitter) <= 0.0001f)
        {
            return point;
        }

        var outward = new Vector3(shapeX, 0f, shapeZ);
        if (outward.sqrMagnitude <= 0.0001f)
        {
            outward = new Vector3(cos, 0f, sin);
        }

        return point + outward.normalized * radialJitter;
    }

    private static float RandomJitter(System.Random random, float amount)
    {
        return ((float)random.NextDouble() * 2f - 1f) * amount;
    }

    private static Vector3 CalculateCenter(IReadOnlyList<Vector3> routePoints)
    {
        if (routePoints == null || routePoints.Count == 0)
        {
            return Vector3.zero;
        }

        var sum = Vector3.zero;
        for (var i = 0; i < routePoints.Count; i++)
        {
            sum += routePoints[i];
        }

        return sum / routePoints.Count;
    }
}
}