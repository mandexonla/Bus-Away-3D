using System.Collections.Generic;
using UnityEngine;

namespace BusAway
{

public static class BusAwayRouteMath
{
    private const float MinimumLoopPointSpacing = 0.12f;
    private const float ClosingMergeDistance = 0.65f;
    private const float CatmullAlpha = 0.5f;

    public static float WrapDistance(float distance, float loopLength)
    {
        if (loopLength <= 0.001f)
        {
            return 0f;
        }

        while (distance >= loopLength)
        {
            distance -= loopLength;
        }

        while (distance < 0f)
        {
            distance += loopLength;
        }

        return distance;
    }

    public static float ForwardDistance(float fromDistance, float toDistance, float loopLength)
    {
        if (loopLength <= 0.001f)
        {
            return 0f;
        }

        var wrappedFrom = WrapDistance(fromDistance, loopLength);
        var wrappedTo = WrapDistance(toDistance, loopLength);
        var delta = wrappedTo - wrappedFrom;
        if (delta < 0f)
        {
            delta += loopLength;
        }

        return delta;
    }

    public static bool HasCrossedDistance(float previousDistance, float nextDistance, float targetDistance, float loopLength)
    {
        if (loopLength <= 0.001f)
        {
            return false;
        }

        var travelled = ForwardDistance(previousDistance, nextDistance, loopLength);
        var distanceToTarget = ForwardDistance(previousDistance, targetDistance, loopLength);
        return distanceToTarget > 0f && distanceToTarget <= travelled + 0.0001f;
    }

    public static float[] BuildCumulativeLengths(IReadOnlyList<Vector3> points)
    {
        if (points == null || points.Count == 0)
        {
            return new float[0];
        }

        var cumulativeLengths = new float[points.Count];
        for (var i = 1; i < points.Count; i++)
        {
            cumulativeLengths[i] = cumulativeLengths[i - 1] + Vector3.Distance(points[i - 1], points[i]);
        }

        return cumulativeLengths;
    }

    public static Vector3 EvaluatePositionAtDistance(
        IReadOnlyList<Vector3> samples,
        IReadOnlyList<float> cumulativeLengths,
        float distance,
        float loopLength)
    {
        if (samples == null || cumulativeLengths == null || samples.Count == 0 || cumulativeLengths.Count != samples.Count)
        {
            return Vector3.zero;
        }

        if (samples.Count == 1)
        {
            return samples[0];
        }

        var wrappedDistance = WrapDistance(distance, loopLength);
        for (var i = 1; i < cumulativeLengths.Count; i++)
        {
            if (wrappedDistance > cumulativeLengths[i])
            {
                continue;
            }

            var segmentStartDistance = cumulativeLengths[i - 1];
            var segmentLength = Mathf.Max(0.001f, cumulativeLengths[i] - segmentStartDistance);
            var t = Mathf.Clamp01((wrappedDistance - segmentStartDistance) / segmentLength);
            return Vector3.Lerp(samples[i - 1], samples[i], t);
        }

        return samples[samples.Count - 1];
    }

    public static Vector3 EvaluateForwardAtDistance(
        IReadOnlyList<Vector3> samples,
        IReadOnlyList<float> cumulativeLengths,
        float distance,
        float loopLength)
    {
        if (samples == null || samples.Count < 2)
        {
            return Vector3.forward;
        }

        var current = EvaluatePositionAtDistance(samples, cumulativeLengths, distance, loopLength);
        var lookAhead = EvaluatePositionAtDistance(samples, cumulativeLengths, distance + 0.55f, loopLength);
        var direction = lookAhead - current;
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f)
        {
            return Vector3.forward;
        }

        return direction.normalized;
    }

    public static Mesh BuildRoadMesh(IReadOnlyList<Vector3> centerLine, float roadWidth)
    {
        var loopPoints = NormalizeLoopPoints(centerLine);
        if (loopPoints.Count < 3)
        {
            return null;
        }

        var cumulativeLengths = BuildClosedCumulativeLengths(loopPoints);
        var totalLength = Mathf.Max(0.001f, cumulativeLengths[cumulativeLengths.Length - 1]);
        var halfWidth = Mathf.Max(0.12f, roadWidth * 0.5f);
        var pairCount = loopPoints.Count + 1;
        var vertices = new Vector3[pairCount * 2];
        var normals = new Vector3[pairCount * 2];
        var uvs = new Vector2[pairCount * 2];
        var tangents = new Vector4[pairCount * 2];
        var triangles = new int[loopPoints.Count * 12];
        var previousLateral = Vector3.right;

        for (var i = 0; i < pairCount; i++)
        {
            var pointIndex = i % loopPoints.Count;
            var center = loopPoints[pointIndex];
            var previous = loopPoints[(pointIndex - 1 + loopPoints.Count) % loopPoints.Count];
            var next = loopPoints[(pointIndex + 1) % loopPoints.Count];

            var incoming = Flatten(current: center - previous, fallback: previousLateral);
            var outgoing = Flatten(current: next - center, fallback: incoming);
            var incomingNormal = Vector3.Cross(Vector3.up, incoming).normalized;
            var outgoingNormal = Vector3.Cross(Vector3.up, outgoing).normalized;
            var lateral = incomingNormal + outgoingNormal;

            if (lateral.sqrMagnitude <= 0.0001f)
            {
                lateral = outgoingNormal;
            }

            lateral.Normalize();
            var scaleDenominator = Mathf.Abs(Vector3.Dot(lateral, outgoingNormal));
            var miterScale = scaleDenominator > 0.4f ? 1f / scaleDenominator : 1f / 0.4f;
            miterScale = Mathf.Min(miterScale, 1.45f);
            lateral *= miterScale;

            if (Vector3.Dot(previousLateral, lateral) < 0f)
            {
                lateral = -lateral;
            }

            previousLateral = lateral.normalized;
            var elevatedCenter = center + Vector3.up * 0.025f;
            var baseIndex = i * 2;
            vertices[baseIndex] = elevatedCenter - lateral * halfWidth;
            vertices[baseIndex + 1] = elevatedCenter + lateral * halfWidth;
            normals[baseIndex] = Vector3.up;
            normals[baseIndex + 1] = Vector3.up;

            var lengthRatio = cumulativeLengths[i] / totalLength;
            uvs[baseIndex] = new Vector2(lengthRatio, 0f);
            uvs[baseIndex + 1] = new Vector2(lengthRatio, 1f);

            var tangent = outgoing.sqrMagnitude > 0.0001f ? outgoing : Vector3.forward;
            tangents[baseIndex] = new Vector4(tangent.x, tangent.y, tangent.z, 1f);
            tangents[baseIndex + 1] = tangents[baseIndex];
        }

        var firstTriangleNormal = Vector3.Cross(vertices[2] - vertices[0], vertices[1] - vertices[0]);
        var flipWinding = Vector3.Dot(firstTriangleNormal, Vector3.up) < 0f;

        var triangleIndex = 0;
        for (var i = 0; i < loopPoints.Count; i++)
        {
            var currentBase = i * 2;
            var nextBase = (i + 1) * 2;

            var frontA0 = currentBase;
            var frontA1 = nextBase;
            var frontA2 = currentBase + 1;
            var frontB0 = currentBase + 1;
            var frontB1 = nextBase;
            var frontB2 = nextBase + 1;

            if (flipWinding)
            {
                frontA1 = currentBase + 1;
                frontA2 = nextBase;
                frontB1 = nextBase + 1;
                frontB2 = nextBase;
            }

            triangles[triangleIndex++] = frontA0;
            triangles[triangleIndex++] = frontA1;
            triangles[triangleIndex++] = frontA2;

            triangles[triangleIndex++] = frontB0;
            triangles[triangleIndex++] = frontB1;
            triangles[triangleIndex++] = frontB2;

            triangles[triangleIndex++] = frontA2;
            triangles[triangleIndex++] = frontA1;
            triangles[triangleIndex++] = frontA0;

            triangles[triangleIndex++] = frontB2;
            triangles[triangleIndex++] = frontB1;
            triangles[triangleIndex++] = frontB0;
        }

        var mesh = new Mesh
        {
            name = "BusAwayRoadMesh"
        };

        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.tangents = tangents;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    public static Mesh BuildOpenRoadMesh(IReadOnlyList<Vector3> centerLine, float roadWidth)
    {
        var pathPoints = NormalizeOpenPoints(centerLine);
        if (pathPoints.Count < 2)
        {
            return null;
        }

        var cumulativeLengths = BuildCumulativeLengths(pathPoints);
        var totalLength = Mathf.Max(0.001f, cumulativeLengths[cumulativeLengths.Length - 1]);
        var halfWidth = Mathf.Max(0.12f, roadWidth * 0.5f);
        var vertices = new Vector3[pathPoints.Count * 2];
        var normals = new Vector3[pathPoints.Count * 2];
        var uvs = new Vector2[pathPoints.Count * 2];
        var tangents = new Vector4[pathPoints.Count * 2];
        var triangles = new int[(pathPoints.Count - 1) * 12];
        var previousLateral = Vector3.right;

        for (var i = 0; i < pathPoints.Count; i++)
        {
            var center = pathPoints[i];
            var previous = pathPoints[Mathf.Max(0, i - 1)];
            var next = pathPoints[Mathf.Min(pathPoints.Count - 1, i + 1)];

            var incoming = Flatten(current: center - previous, fallback: previousLateral);
            var outgoing = Flatten(current: next - center, fallback: incoming);
            var incomingNormal = Vector3.Cross(Vector3.up, incoming).normalized;
            var outgoingNormal = Vector3.Cross(Vector3.up, outgoing).normalized;
            var lateral = incomingNormal + outgoingNormal;

            if (lateral.sqrMagnitude <= 0.0001f)
            {
                lateral = outgoingNormal;
            }

            lateral.Normalize();
            if (Vector3.Dot(previousLateral, lateral) < 0f)
            {
                lateral = -lateral;
            }

            previousLateral = lateral.normalized;
            var elevatedCenter = center + Vector3.up * 0.024f;
            var baseIndex = i * 2;
            vertices[baseIndex] = elevatedCenter - lateral * halfWidth;
            vertices[baseIndex + 1] = elevatedCenter + lateral * halfWidth;
            normals[baseIndex] = Vector3.up;
            normals[baseIndex + 1] = Vector3.up;

            var lengthRatio = cumulativeLengths[i] / totalLength;
            uvs[baseIndex] = new Vector2(lengthRatio, 0f);
            uvs[baseIndex + 1] = new Vector2(lengthRatio, 1f);

            var tangent = outgoing.sqrMagnitude > 0.0001f ? outgoing : Vector3.forward;
            tangents[baseIndex] = new Vector4(tangent.x, tangent.y, tangent.z, 1f);
            tangents[baseIndex + 1] = tangents[baseIndex];
        }

        var triangleIndex = 0;
        for (var i = 0; i < pathPoints.Count - 1; i++)
        {
            var currentBase = i * 2;
            var nextBase = (i + 1) * 2;

            triangles[triangleIndex++] = currentBase;
            triangles[triangleIndex++] = nextBase;
            triangles[triangleIndex++] = currentBase + 1;

            triangles[triangleIndex++] = currentBase + 1;
            triangles[triangleIndex++] = nextBase;
            triangles[triangleIndex++] = nextBase + 1;

            triangles[triangleIndex++] = currentBase + 1;
            triangles[triangleIndex++] = nextBase;
            triangles[triangleIndex++] = currentBase;

            triangles[triangleIndex++] = nextBase + 1;
            triangles[triangleIndex++] = nextBase;
            triangles[triangleIndex++] = currentBase + 1;
        }

        var mesh = new Mesh
        {
            name = "BusAwayConnectorMesh"
        };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.tangents = tangents;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    public static float CalculateLength(IReadOnlyList<Vector3> points)
    {
        if (points == null || points.Count < 2)
        {
            return 0f;
        }

        var distance = 0f;
        for (var i = 1; i < points.Count; i++)
        {
            distance += Vector3.Distance(points[i - 1], points[i]);
        }

        return distance;
    }

    public static List<Vector3> BuildExplicitClosedLoop(IReadOnlyList<Vector3> points)
    {
        var normalized = NormalizeLoopPoints(points);
        if (normalized.Count > 1)
        {
            normalized.Add(normalized[0]);
        }

        return normalized;
    }

    public static Vector3[] SampleClosedLoopCatmullRom(IReadOnlyList<Vector3> waypoints, int subdivisionsPerSegment = 12)
    {
        var normalizedPoints = NormalizeLoopPoints(waypoints);
        if (normalizedPoints.Count == 0)
        {
            return new Vector3[0];
        }

        if (normalizedPoints.Count == 1)
        {
            return new[] { normalizedPoints[0] };
        }

        return SampleClosedSpline(normalizedPoints, subdivisionsPerSegment);
    }

    public static Vector3[] SampleCatmullRom(IReadOnlyList<Vector3> waypoints, int subdivisionsPerSegment = 12)
    {
        if (waypoints == null || waypoints.Count < 2)
        {
            return new Vector3[0];
        }

        var normalizedPoints = NormalizeLoopPoints(waypoints);
        if (normalizedPoints.Count < 2)
        {
            return normalizedPoints.ToArray();
        }

        var isClosedLoop = IsClosedLoop(waypoints);
        return isClosedLoop
            ? SampleClosedSpline(normalizedPoints, subdivisionsPerSegment)
            : SampleOpenSpline(normalizedPoints, subdivisionsPerSegment);
    }

    private static Vector3[] SampleOpenSpline(IReadOnlyList<Vector3> points, int subdivisionsPerSegment)
    {
        var samples = new List<Vector3>(points.Count * Mathf.Max(3, subdivisionsPerSegment));
        for (var i = 0; i < points.Count - 1; i++)
        {
            var p0 = points[Mathf.Max(i - 1, 0)];
            var p1 = points[i];
            var p2 = points[i + 1];
            var p3 = points[Mathf.Min(i + 2, points.Count - 1)];

            for (var step = 0; step < subdivisionsPerSegment; step++)
            {
                var t = step / (float)subdivisionsPerSegment;
                samples.Add(EvaluateCentripetalCatmullRom(p0, p1, p2, p3, t));
            }
        }

        samples.Add(points[points.Count - 1]);
        return samples.ToArray();
    }

    private static Vector3[] SampleClosedSpline(IReadOnlyList<Vector3> loopPoints, int subdivisionsPerSegment)
    {
        var samples = new List<Vector3>(loopPoints.Count * Mathf.Max(3, subdivisionsPerSegment) + 1);
        for (var i = 0; i < loopPoints.Count; i++)
        {
            var p0 = loopPoints[(i - 1 + loopPoints.Count) % loopPoints.Count];
            var p1 = loopPoints[i];
            var p2 = loopPoints[(i + 1) % loopPoints.Count];
            var p3 = loopPoints[(i + 2) % loopPoints.Count];

            for (var step = 0; step < subdivisionsPerSegment; step++)
            {
                var t = step / (float)subdivisionsPerSegment;
                samples.Add(EvaluateCentripetalCatmullRom(p0, p1, p2, p3, t));
            }
        }

        samples.Add(loopPoints[0]);
        return samples.ToArray();
    }

    private static Vector3 EvaluateCentripetalCatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        var t0 = 0f;
        var t1 = GetKnotInterval(t0, p0, p1);
        var t2 = GetKnotInterval(t1, p1, p2);
        var t3 = GetKnotInterval(t2, p2, p3);

        var curveTime = Mathf.Lerp(t1, t2, t);
        var a1 = SafeLerp(p0, p1, t0, t1, curveTime);
        var a2 = SafeLerp(p1, p2, t1, t2, curveTime);
        var a3 = SafeLerp(p2, p3, t2, t3, curveTime);
        var b1 = SafeLerp(a1, a2, t0, t2, curveTime);
        var b2 = SafeLerp(a2, a3, t1, t3, curveTime);
        return SafeLerp(b1, b2, t1, t2, curveTime);
    }

    private static float GetKnotInterval(float previousTime, Vector3 pointA, Vector3 pointB)
    {
        var distance = Vector3.Distance(pointA, pointB);
        return previousTime + Mathf.Pow(Mathf.Max(distance, 0.0001f), CatmullAlpha);
    }

    private static Vector3 SafeLerp(Vector3 a, Vector3 b, float t0, float t1, float t)
    {
        if (Mathf.Abs(t1 - t0) <= 0.0001f)
        {
            return b;
        }

        return ((t1 - t) / (t1 - t0)) * a + ((t - t0) / (t1 - t0)) * b;
    }

    private static List<Vector3> NormalizeLoopPoints(IReadOnlyList<Vector3> points)
    {
        var normalized = new List<Vector3>();
        if (points == null)
        {
            return normalized;
        }

        for (var i = 0; i < points.Count; i++)
        {
            if (normalized.Count == 0 || Vector3.Distance(normalized[normalized.Count - 1], points[i]) > MinimumLoopPointSpacing)
            {
                normalized.Add(points[i]);
            }
        }

        if (normalized.Count > 1 && (normalized[0] - normalized[normalized.Count - 1]).sqrMagnitude <= ClosingMergeDistance * ClosingMergeDistance)
        {
            normalized.RemoveAt(normalized.Count - 1);
        }

        return normalized;
    }

    private static List<Vector3> NormalizeOpenPoints(IReadOnlyList<Vector3> points)
    {
        var normalized = new List<Vector3>();
        if (points == null)
        {
            return normalized;
        }

        for (var i = 0; i < points.Count; i++)
        {
            if (normalized.Count == 0 || Vector3.Distance(normalized[normalized.Count - 1], points[i]) > MinimumLoopPointSpacing)
            {
                normalized.Add(points[i]);
            }
        }

        return normalized;
    }

    private static bool IsClosedLoop(IReadOnlyList<Vector3> points)
    {
        return points != null &&
               points.Count > 2 &&
               (points[0] - points[points.Count - 1]).sqrMagnitude <= ClosingMergeDistance * ClosingMergeDistance;
    }

    private static float[] BuildClosedCumulativeLengths(IReadOnlyList<Vector3> loopPoints)
    {
        var cumulativeLengths = new float[loopPoints.Count + 1];
        for (var i = 1; i <= loopPoints.Count; i++)
        {
            var previous = loopPoints[i - 1];
            var next = loopPoints[i % loopPoints.Count];
            cumulativeLengths[i] = cumulativeLengths[i - 1] + Vector3.Distance(previous, next);
        }

        return cumulativeLengths;
    }

    private static Vector3 Flatten(Vector3 current, Vector3 fallback)
    {
        current.y = 0f;
        if (current.sqrMagnitude <= 0.0001f)
        {
            current = fallback;
            current.y = 0f;
            if (current.sqrMagnitude <= 0.0001f)
            {
                current = Vector3.forward;
            }
        }

        return current.normalized;
    }
}
}