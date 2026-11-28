// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;
using System.Collections.Generic;

using Infinity.Runtime.Resources;
using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>A 2D shape used by <see cref="Physics2D"/> queries. The editor draws and moves these in the XY plane.</summary>
public abstract class Collider2D : Component
{
    public bool IsTrigger;
    public Float2 Offset;

    /// <summary>World-space minimum corner of the collider's bounding box.</summary>
    public abstract Float2 BoundsMin { get; }

    /// <summary>World-space maximum corner of the collider's bounding box.</summary>
    public abstract Float2 BoundsMax { get; }

    /// <summary>The rigidbody that owns this collider, if any.</summary>
    public Rigidbody2D? AttachedRigidbody => GetComponentInParent<Rigidbody2D>();

    public Float2 Center => new Float2(Transform.Position.X, Transform.Position.Y) + Offset;
    public Float2 Size => BoundsMax - BoundsMin;
    public Float2 Extents => (BoundsMax - BoundsMin) * 0.5f;

    public virtual bool Contains(Float2 point)
    {
        Float2 min = BoundsMin, max = BoundsMax;
        return point.X >= min.X && point.X <= max.X && point.Y >= min.Y && point.Y <= max.Y;
    }

    public virtual bool OverlapsCircle(Float2 center, float radius)
    {
        Float2 min = BoundsMin, max = BoundsMax;
        float x = Math.Clamp(center.X, min.X, max.X);
        float y = Math.Clamp(center.Y, min.Y, max.Y);
        return Float2.DistanceSquared(center, new Float2(x, y)) <= radius * radius;
    }

    public virtual bool OverlapsBox(Float2 min, Float2 max)
    {
        Float2 a = BoundsMin, b = BoundsMax;
        return a.X <= max.X && b.X >= min.X && a.Y <= max.Y && b.Y >= min.Y;
    }

    /// <summary>The closest point inside the shape to <paramref name="point"/>.</summary>
    public virtual Float2 ClosestPoint(Float2 point)
    {
        Float2 min = BoundsMin, max = BoundsMax;
        return new Float2(Math.Clamp(point.X, min.X, max.X), Math.Clamp(point.Y, min.Y, max.Y));
    }

    public virtual bool Raycast(Float2 origin, Float2 direction, float distance, out float hitDistance)
    {
        hitDistance = 0f;
        Float2 min = BoundsMin, max = BoundsMax;
        if (MathF.Abs(direction.X) < 1e-6f)
        {
            if (origin.X < min.X || origin.X > max.X) return false;
        }
        if (MathF.Abs(direction.Y) < 1e-6f)
        {
            if (origin.Y < min.Y || origin.Y > max.Y) return false;
        }

        float tmin = 0f, tmax = distance;
        for (int axis = 0; axis < 2; axis++)
        {
            float o = axis == 0 ? origin.X : origin.Y;
            float d = axis == 0 ? direction.X : direction.Y;
            float lo = axis == 0 ? min.X : min.Y;
            float hi = axis == 0 ? max.X : max.Y;
            if (MathF.Abs(d) < 1e-6f) continue;
            float t1 = (lo - o) / d, t2 = (hi - o) / d;
            if (t1 > t2) (t1, t2) = (t2, t1);
            tmin = MathF.Max(tmin, t1);
            tmax = MathF.Min(tmax, t2);
            if (tmin > tmax) return false;
        }

        hitDistance = tmin;
        return true;
    }
}

/// <summary>An axis-aligned box collider in the XY plane. Rotation is intentionally not applied to the bounds.</summary>
[AddComponentMenu("2D/Physics/Box Collider 2D")]
[ComponentIcon("")]
public sealed class BoxCollider2D : Collider2D
{
    public Float2 Size = new(1f, 1f);

    public override Float2 BoundsMin
    {
        get
        {
            Float3 scale = Transform.LossyScale;
            Float2 half = new(MathF.Abs(Size.X * scale.X) * 0.5f, MathF.Abs(Size.Y * scale.Y) * 0.5f);
            Float2 center = Center;
            return new Float2(center.X - half.X, center.Y - half.Y);
        }
    }

    public override Float2 BoundsMax
    {
        get
        {
            Float3 scale = Transform.LossyScale;
            Float2 half = new(MathF.Abs(Size.X * scale.X) * 0.5f, MathF.Abs(Size.Y * scale.Y) * 0.5f);
            Float2 center = Center;
            return new Float2(center.X + half.X, center.Y + half.Y);
        }
    }
}

/// <summary>A circle collider in the XY plane, scaled by the transform's largest X/Y scale.</summary>
[AddComponentMenu("2D/Physics/Circle Collider 2D")]
[ComponentIcon("")]
public sealed class CircleCollider2D : Collider2D
{
    public float Radius = 0.5f;

    public float WorldRadius
    {
        get
        {
            Float3 scale = Transform.LossyScale;
            return MathF.Abs(Radius) * MathF.Max(MathF.Abs(scale.X), MathF.Abs(scale.Y));
        }
    }

    public override Float2 BoundsMin => Center - new Float2(WorldRadius, WorldRadius);
    public override Float2 BoundsMax => Center + new Float2(WorldRadius, WorldRadius);

    public override bool Contains(Float2 point) => Float2.DistanceSquared(Center, point) <= WorldRadius * WorldRadius;

    public override bool OverlapsCircle(Float2 center, float radius)
    {
        float r = radius + WorldRadius;
        return Float2.DistanceSquared(center, Center) <= r * r;
    }

    public override bool OverlapsBox(Float2 min, Float2 max)
    {
        float x = Math.Clamp(Center.X, min.X, max.X);
        float y = Math.Clamp(Center.Y, min.Y, max.Y);
        return Float2.DistanceSquared(Center, new Float2(x, y)) <= WorldRadius * WorldRadius;
    }

    public override Float2 ClosestPoint(Float2 point)
    {
        Float2 offset = point - Center;
        float distance = Float2.Length(offset);
        if (distance <= WorldRadius || distance < 1e-6f) return point;
        return Center + offset / distance * WorldRadius;
    }

    public override bool Raycast(Float2 origin, Float2 direction, float distance, out float hitDistance)
    {
        hitDistance = 0f;
        Float2 toSphere = origin - Center;
        float a = Float2.Dot(direction, direction);
        float b = 2f * Float2.Dot(toSphere, direction);
        float c = Float2.Dot(toSphere, toSphere) - WorldRadius * WorldRadius;
        float disc = b * b - 4f * a * c;
        if (disc < 0f) return false;
        float root = MathF.Sqrt(disc);
        float t = (-b - root) / (2f * a);
        if (t < 0f) t = (-b + root) / (2f * a);
        if (t < 0f || t > distance) return false;
        hitDistance = t;
        return true;
    }
}

/// <summary>Orientation of a <see cref="CapsuleCollider2D"/>.</summary>
public enum CapsuleDirection2D
{
    Vertical,
    Horizontal
}

/// <summary>A capsule collider in the XY plane. Its bounds are axis-aligned, matching the other 2D colliders.</summary>
[AddComponentMenu("2D/Physics/Capsule Collider 2D")]
[ComponentIcon("")]
public sealed class CapsuleCollider2D : Collider2D
{
    public Float2 Size = new(1f, 2f);
    public CapsuleDirection2D Direction = CapsuleDirection2D.Vertical;
    [Range(0f, 0.5f)] public float RadiusScale = 0.5f;

    public float WorldRadius
    {
        get
        {
            Float3 scale = Transform.LossyScale;
            float minAxis = Direction == CapsuleDirection2D.Vertical
                ? MathF.Min(MathF.Abs(Size.X * scale.X), MathF.Abs(Size.Y * scale.Y))
                : MathF.Min(MathF.Abs(Size.Y * scale.Y), MathF.Abs(Size.X * scale.X));
            return MathF.Max(0f, minAxis * Math.Clamp(RadiusScale, 0f, 0.5f));
        }
    }

    private Float2 Half
    {
        get
        {
            Float3 scale = Transform.LossyScale;
            return new Float2(MathF.Abs(Size.X * scale.X) * 0.5f, MathF.Abs(Size.Y * scale.Y) * 0.5f);
        }
    }

    public override Float2 BoundsMin => Center - Half;
    public override Float2 BoundsMax => Center + Half;

    public override bool Contains(Float2 point)
    {
        Float2 local = point - Center;
        float radius = WorldRadius;
        Float2 half = Half;
        if (radius <= 0f) return MathF.Abs(local.X) <= half.X && MathF.Abs(local.Y) <= half.Y;

        if (Direction == CapsuleDirection2D.Vertical)
        {
            float straight = MathF.Max(0f, half.Y - radius);
            Float2 closest = new(Math.Clamp(local.X, -radius, radius), Math.Clamp(local.Y, -straight, straight));
            return Float2.DistanceSquared(local, closest) <= radius * radius;
        }
        else
        {
            float straight = MathF.Max(0f, half.X - radius);
            Float2 closest = new(Math.Clamp(local.X, -straight, straight), Math.Clamp(local.Y, -radius, radius));
            return Float2.DistanceSquared(local, closest) <= radius * radius;
        }
    }

    public override Float2 ClosestPoint(Float2 point) => Contains(point) ? point : base.ClosestPoint(point);
}

/// <summary>A convex or concave polygon in the XY plane. Rotation is intentionally not applied to the bounds.</summary>
[AddComponentMenu("2D/Physics/Polygon Collider 2D")]
[ComponentIcon("")]
public sealed class PolygonCollider2D : Collider2D
{
    public Float2[] Points = [new Float2(-0.5f, -0.5f), new Float2(0.5f, -0.5f), new Float2(0f, 0.5f)];

    public override Float2 BoundsMin
    {
        get
        {
            Float2 p = WorldPoint(0, 0);
            if (Points is not { Length: > 0 }) return p;
            Float2 min = WorldPoint(Points[0].X, Points[0].Y);
            for (int i = 1; i < Points.Length; i++)
            {
                Float2 w = WorldPoint(Points[i].X, Points[i].Y);
                min = new Float2(MathF.Min(min.X, w.X), MathF.Min(min.Y, w.Y));
            }
            return min;
        }
    }

    public override Float2 BoundsMax
    {
        get
        {
            Float2 p = WorldPoint(0, 0);
            if (Points is not { Length: > 0 }) return p;
            Float2 max = WorldPoint(Points[0].X, Points[0].Y);
            for (int i = 1; i < Points.Length; i++)
            {
                Float2 w = WorldPoint(Points[i].X, Points[i].Y);
                max = new Float2(MathF.Max(max.X, w.X), MathF.Max(max.Y, w.Y));
            }
            return max;
        }
    }

    private Float2 WorldPoint(float x, float y)
    {
        Float3 scale = Transform.LossyScale;
        Float3 p = Transform.Position;
        return new Float2(p.X + x * scale.X, p.Y + y * scale.Y) + Offset;
    }

    public override bool Contains(Float2 point)
    {
        if (Points is not { Length: >= 3 }) return false;
        bool inside = false;
        for (int i = 0, j = Points.Length - 1; i < Points.Length; j = i++)
        {
            Float2 a = WorldPoint(Points[i].X, Points[i].Y);
            Float2 b = WorldPoint(Points[j].X, Points[j].Y);
            bool crosses = (a.Y > point.Y) != (b.Y > point.Y)
                && point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X;
            if (crosses) inside = !inside;
        }
        return inside;
    }

    public override Float2 ClosestPoint(Float2 point)
    {
        if (Contains(point)) return point;
        if (Points is not { Length: > 0 }) return Center;
        Float2 best = WorldPoint(Points[0].X, Points[0].Y);
        float bestDistance = Float2.DistanceSquared(point, best);
        for (int i = 0; i < Points.Length; i++)
        {
            Float2 a = WorldPoint(Points[i].X, Points[i].Y);
            Float2 b = WorldPoint(Points[(i + 1) % Points.Length].X, Points[(i + 1) % Points.Length].Y);
            Float2 candidate = ClosestOnSegment(point, a, b);
            float distance = Float2.DistanceSquared(point, candidate);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }
        return best;
    }

    private static Float2 ClosestOnSegment(Float2 point, Float2 a, Float2 b)
    {
        Float2 ab = b - a;
        float length = Float2.Dot(ab, ab);
        if (length <= 1e-8f) return a;
        float t = Math.Clamp(Float2.Dot(point - a, ab) / length, 0f, 1f);
        return a + ab * t;
    }
}

/// <summary>The result of a <see cref="Physics2D"/> ray or shape query.</summary>
public readonly struct RaycastHit2D
{
    public readonly Collider2D Collider;
    public readonly Float2 Point;
    public readonly Float2 Normal;
    public readonly float Distance;

    public RaycastHit2D(Collider2D collider, Float2 point, Float2 normal, float distance)
    {
        Collider = collider;
        Point = point;
        Normal = normal;
        Distance = distance;
    }

    public GameObject GameObject => Collider.GameObject;
}

/// <summary>One overlapping pair reported by <see cref="Physics2D.GetContacts"/>.</summary>
public readonly struct Contact2D
{
    public readonly Collider2D Collider;
    public readonly Collider2D Other;
    public readonly Float2 Normal;
    public readonly Float2 Point;
    public readonly float Separation;

    public Contact2D(Collider2D collider, Collider2D other, Float2 normal, Float2 point, float separation)
    {
        Collider = collider;
        Other = other;
        Normal = normal;
        Point = point;
        Separation = separation;
    }

    public GameObject GameObject => Other.GameObject;
    public bool IsTrigger => Collider.IsTrigger || Other.IsTrigger;
}

/// <summary>The translation and leading contact produced by <see cref="Physics2D.MoveBody"/>.</summary>
public readonly struct Physics2DMoveResult
{
    public readonly Float2 Translation;
    public readonly Float2 Normal;
    public readonly bool Hit;
    public readonly bool Grounded;

    public Physics2DMoveResult(Float2 translation, Float2 normal, bool hit, bool grounded)
    {
        Translation = translation;
        Normal = normal;
        Hit = hit;
        Grounded = grounded;
    }
}

/// <summary>
/// Lightweight 2D queries over <see cref="Collider2D"/> components in a scene. There is no solver:
/// <see cref="Rigidbody2D"/> owns integration and the query API lets gameplay resolve its own contacts,
/// which keeps the 2D layer deterministic and usable from editor tools as well.
/// </summary>
public static class Physics2D
{
    public static Float2 Gravity = new(0f, -9.81f);

    /// <summary>Pixels per world unit used by pixel-perfect 2D helpers.</summary>
    public static float PixelsPerUnit = 100f;

    /// <summary>Whether sprite renderers created by 2D helpers should sort by Y automatically.</summary>
    public static bool AutoSortSprites = true;

    private static SceneInstance? SceneOrMain(SceneInstance? scene)
        => scene.IsValid() ? scene : (SceneInstance.HasMain ? SceneInstance.Main : null);

    private static bool Accept(Collider2D collider, bool includeTriggers)
        => collider.IsValid() && (includeTriggers || !collider.IsTrigger);

    public static Collider2D[] OverlapCircle(Float2 center, float radius, SceneInstance? scene = null, bool includeTriggers = false)
    {
        SceneInstance? world = SceneOrMain(scene);
        if (world.IsNotValid()) return [];
        var result = new List<Collider2D>();
        foreach (Collider2D collider in world!.GetAll<Collider2D>())
            if (Accept(collider, includeTriggers) && collider.OverlapsCircle(center, radius))
                result.Add(collider);
        return [.. result];
    }

    public static Collider2D[] OverlapBox(Float2 center, Float2 size, SceneInstance? scene = null, bool includeTriggers = false)
    {
        SceneInstance? world = SceneOrMain(scene);
        if (world.IsNotValid()) return [];
        Float2 half = new(MathF.Abs(size.X) * 0.5f, MathF.Abs(size.Y) * 0.5f);
        Float2 min = center - half, max = center + half;
        var result = new List<Collider2D>();
        foreach (Collider2D collider in world!.GetAll<Collider2D>())
            if (Accept(collider, includeTriggers) && collider.OverlapsBox(min, max))
                result.Add(collider);
        return [.. result];
    }

    public static Collider2D? OverlapPoint(Float2 point, SceneInstance? scene = null, bool includeTriggers = false)
    {
        SceneInstance? world = SceneOrMain(scene);
        if (world.IsNotValid()) return null;
        foreach (Collider2D collider in world!.GetAll<Collider2D>())
            if (Accept(collider, includeTriggers) && collider.Contains(point))
                return collider;
        return null;
    }

    public static bool Raycast(Float2 origin, Float2 direction, float distance, out RaycastHit2D hit, SceneInstance? scene = null)
        => Raycast(origin, direction, distance, out hit, scene, includeTriggers: false);

    public static bool Raycast(Float2 origin, Float2 direction, float distance, out RaycastHit2D hit,
        SceneInstance? scene, bool includeTriggers)
    {
        hit = default;
        SceneInstance? world = SceneOrMain(scene);
        if (world.IsNotValid()) return false;
        Float2 dir = Float2.Normalize(direction);
        float nearest = distance;
        Collider2D? best = null;
        foreach (Collider2D collider in world!.GetAll<Collider2D>())
        {
            if (!Accept(collider, includeTriggers)) continue;
            if (!collider.Raycast(origin, dir, distance, out float t) || t >= nearest) continue;
            nearest = t;
            best = collider;
        }
        if (best.IsNotValid()) return false;
        hit = new RaycastHit2D(best!, origin + dir * nearest, -dir, nearest);
        return true;
    }

    public static bool Raycast(Float2 origin, Float2 direction, float distance, SceneInstance? scene = null)
        => Raycast(origin, direction, distance, out _, scene);

    /// <summary>Every collider hit along the ray, nearest first.</summary>
    public static RaycastHit2D[] RaycastAll(Float2 origin, Float2 direction, float distance,
        SceneInstance? scene = null, bool includeTriggers = false)
    {
        SceneInstance? world = SceneOrMain(scene);
        if (world.IsNotValid()) return [];
        Float2 dir = Float2.Normalize(direction);
        var hits = new List<RaycastHit2D>();
        foreach (Collider2D collider in world!.GetAll<Collider2D>())
        {
            if (!Accept(collider, includeTriggers)) continue;
            if (collider.Raycast(origin, dir, distance, out float t))
                hits.Add(new RaycastHit2D(collider, origin + dir * t, -dir, t));
        }
        hits.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        return [.. hits];
    }

    /// <summary>A ray between two points, with no direction or distance to normalize first.</summary>
    public static bool Linecast(Float2 start, Float2 end, out RaycastHit2D hit,
        SceneInstance? scene = null, bool includeTriggers = false)
    {
        hit = default;
        Float2 delta = end - start;
        float distance = Float2.Length(delta);
        if (distance <= 1e-6f) return false;
        return Raycast(start, delta / distance, distance, out hit, scene, includeTriggers);
    }

    /// <summary>True when a collider lies between two points.</summary>
    public static bool Linecast(Float2 start, Float2 end, SceneInstance? scene = null, bool includeTriggers = false)
        => Linecast(start, end, out _, scene, includeTriggers);

    /// <summary>Sweeps a box from <paramref name="origin"/> along <paramref name="direction"/>.</summary>
    public static bool BoxCast(Float2 origin, Float2 size, Float2 direction, float distance,
        out RaycastHit2D hit, SceneInstance? scene = null, bool includeTriggers = false)
    {
        hit = default;
        Float2 dir = Float2.Normalize(direction);
        if (Float2.LengthSquared(dir) < 1e-8f) return false;

        Float2 center = origin + dir * (distance * 0.5f);
        Float2 sweep = new(MathF.Abs(dir.X) * distance, MathF.Abs(dir.Y) * distance);
        Collider2D[] candidates = OverlapBox(center, size + sweep, scene, includeTriggers);
        float nearest = distance;
        Collider2D? best = null;
        foreach (Collider2D collider in candidates)
        {
            Float2 closest = collider.ClosestPoint(origin);
            float along = Float2.Dot(closest - origin, dir);
            if (along < 0f || along >= nearest) continue;
            nearest = along;
            best = collider;
        }
        if (best.IsNotValid()) return false;
        hit = new RaycastHit2D(best!, origin + dir * nearest, -dir, nearest);
        return true;
    }

    /// <summary>Sweeps a circle from <paramref name="origin"/> along <paramref name="direction"/>.</summary>
    public static bool CircleCast(Float2 origin, float radius, Float2 direction, float distance,
        out RaycastHit2D hit, SceneInstance? scene = null, bool includeTriggers = false)
        => BoxCast(origin, new Float2(radius * 2f, radius * 2f), direction, distance, out hit, scene, includeTriggers);

    public static bool BoxCast(Float2 origin, Float2 size, Float2 direction, float distance,
        SceneInstance? scene = null, bool includeTriggers = false)
        => BoxCast(origin, size, direction, distance, out _, scene, includeTriggers);

    public static bool CircleCast(Float2 origin, float radius, Float2 direction, float distance,
        SceneInstance? scene = null, bool includeTriggers = false)
        => CircleCast(origin, radius, direction, distance, out _, scene, includeTriggers);

    /// <summary>All overlapping pairs for the supplied colliders, including triggers by default.</summary>
    public static Contact2D[] GetContacts(IReadOnlyList<Collider2D> colliders,
        SceneInstance? scene = null, bool includeTriggers = true)
    {
        SceneInstance? world = SceneOrMain(scene);
        if (world.IsNotValid() || colliders.Count == 0) return [];

        var contacts = new List<Contact2D>();
        foreach (Collider2D self in colliders)
        {
            if (self.IsNotValid()) continue;
            foreach (Collider2D other in world!.GetAll<Collider2D>())
            {
                if (other.IsNotValid() || ReferenceEquals(self, other) || ReferenceEquals(self.GameObject, other.GameObject))
                    continue;
                if (!includeTriggers && (self.IsTrigger || other.IsTrigger)) continue;
                if (!self.OverlapsBox(other.BoundsMin, other.BoundsMax)) continue;

                Float2 delta = self.Center - other.Center;
                Float2 normal = Float2.LengthSquared(delta) > 1e-8f ? Float2.Normalize(delta) : Float2.UnitY;
                Float2 min = new(MathF.Max(self.BoundsMin.X, other.BoundsMin.X), MathF.Max(self.BoundsMin.Y, other.BoundsMin.Y));
                Float2 max = new(MathF.Min(self.BoundsMax.X, other.BoundsMax.X), MathF.Min(self.BoundsMax.Y, other.BoundsMax.Y));
                float separation = MathF.Min(max.X - min.X, max.Y - min.Y);
                contacts.Add(new Contact2D(self, other, normal, (min + max) * 0.5f, separation));
            }
        }
        return [.. contacts];
    }

    /// <summary>
    /// Moves a transform by <paramref name="delta"/> and pushes it out of any solid 2D collider it
    /// entered. Returns the actual translation, the last push normal and whether a floor was touched.
    /// </summary>
    public static Physics2DMoveResult MoveBody(Transform transform, IReadOnlyList<Collider2D> colliders,
        Float2 delta, SceneInstance? scene = null, float skin = 0.0005f)
    {
        Float2 start = new(transform.Position.X, transform.Position.Y);
        if (Float2.LengthSquared(delta) > 1e-12f)
            transform.Position = new Float3(transform.Position.X + delta.X, transform.Position.Y + delta.Y, transform.Position.Z);

        SceneInstance? world = SceneOrMain(scene);
        bool hit = false;
        bool grounded = false;
        Float2 lastNormal = Float2.Zero;

        if (world.IsNotValid()) return new Physics2DMoveResult(delta, lastNormal, false, false);

        Collider2D[] others = [.. world!.GetAll<Collider2D>()];
        for (int pass = 0; pass < 4; pass++)
        {
            bool pushed = false;
            foreach (Collider2D self in colliders)
            {
                if (self.IsNotValid() || self.IsTrigger) continue;
                foreach (Collider2D other in others)
                {
                    if (other.IsNotValid() || other.IsTrigger || ReferenceEquals(other.GameObject, self.GameObject))
                        continue;
                    if (!self.OverlapsBox(other.BoundsMin, other.BoundsMax)) continue;

                    Float2 aMin = self.BoundsMin, aMax = self.BoundsMax;
                    Float2 bMin = other.BoundsMin, bMax = other.BoundsMax;
                    float overlapX = MathF.Min(aMax.X, bMax.X) - MathF.Max(aMin.X, bMin.X);
                    float overlapY = MathF.Min(aMax.Y, bMax.Y) - MathF.Max(aMin.Y, bMin.Y);
                    if (overlapX <= 0f || overlapY <= 0f) continue;

                    Float2 aCenter = (aMin + aMax) * 0.5f;
                    Float2 bCenter = (bMin + bMax) * 0.5f;
                    Float3 p = transform.Position;
                    if (overlapX < overlapY)
                    {
                        float sign = aCenter.X < bCenter.X ? -1f : 1f;
                        transform.Position = new Float3(p.X + sign * (overlapX + skin), p.Y, p.Z);
                        lastNormal = new Float2(sign, 0f);
                    }
                    else
                    {
                        float sign = aCenter.Y < bCenter.Y ? -1f : 1f;
                        transform.Position = new Float3(p.X, p.Y + sign * (overlapY + skin), p.Z);
                        lastNormal = new Float2(0f, sign);
                        if (sign > 0f) grounded = true;
                    }
                    hit = true;
                    pushed = true;
                }
            }
            if (!pushed) break;
        }

        Float3 end = transform.Position;
        return new Physics2DMoveResult(new Float2(end.X - start.X, end.Y - start.Y), lastNormal, hit, grounded);
    }

    /// <summary>The closest point on a collider to a world point.</summary>
    public static Float2 ClosestPoint(Float2 point, Collider2D collider)
        => collider.IsValid() ? collider.ClosestPoint(point) : point;

    /// <summary>Gravity a <see cref="Rigidbody2D"/> would receive at a point. Reserved for field effectors.</summary>
    public static Float2 GetGravity(Float2 point) => Gravity;
}
