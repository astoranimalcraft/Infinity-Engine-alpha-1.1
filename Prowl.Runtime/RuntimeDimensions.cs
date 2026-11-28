// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;

using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>Small, allocation-free helpers shared by 2D gameplay, sprites and editor tools.</summary>
public static class Runtime2D
{
    /// <summary>A unit vector at <paramref name="degrees"/> (0 points right, 90 points up).</summary>
    public static Float2 FromAngle(float degrees, float length = 1f)
    {
        float radians = degrees * MathF.PI / 180f;
        return new Float2(MathF.Cos(radians) * length, MathF.Sin(radians) * length);
    }

    /// <summary>Angle of a direction in degrees, measured from +X.</summary>
    public static float ToAngle(Float2 direction) => MathF.Atan2(direction.Y, direction.X) * 180f / MathF.PI;

    public static Float2 Rotate(Float2 value, float degrees)
    {
        float radians = degrees * MathF.PI / 180f;
        float cos = MathF.Cos(radians), sin = MathF.Sin(radians);
        return new Float2(value.X * cos - value.Y * sin, value.X * sin + value.Y * cos);
    }

    public static Float2 MoveTowards(Float2 current, Float2 target, float maxDistance)
    {
        Float2 delta = target - current;
        float distance = Float2.Length(delta);
        if (distance <= maxDistance || distance < 1e-8f) return target;
        return current + delta / distance * maxDistance;
    }

    public static Float2 ClampMagnitude(Float2 value, float maxLength)
    {
        float squared = Float2.LengthSquared(value);
        if (squared <= maxLength * maxLength || squared < 1e-12f) return value;
        return Float2.Normalize(value) * maxLength;
    }

    public static Float2 Lerp(Float2 from, Float2 to, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return from + (to - from) * t;
    }

    public static Float2 SmoothDamp(Float2 current, Float2 target, ref Float2 velocity,
        float smoothTime, float maxSpeed, float deltaTime)
        => Maths.SmoothDamp(current, target, ref velocity, smoothTime, maxSpeed, deltaTime);

    public static float PixelsToUnits(float pixels, float pixelsPerUnit = 0f)
        => pixels / MathF.Max(1f, pixelsPerUnit > 0f ? pixelsPerUnit : Physics2D.PixelsPerUnit);

    public static float UnitsToPixels(float units, float pixelsPerUnit = 0f)
        => units * MathF.Max(1f, pixelsPerUnit > 0f ? pixelsPerUnit : Physics2D.PixelsPerUnit);

    public static Float2 SnapToPixel(Float2 value, float pixelsPerUnit = 0f)
    {
        float ppu = MathF.Max(1f, pixelsPerUnit > 0f ? pixelsPerUnit : Physics2D.PixelsPerUnit);
        return new Float2(MathF.Round(value.X * ppu) / ppu, MathF.Round(value.Y * ppu) / ppu);
    }

    /// <summary>The sorting order that makes lower objects draw in front, for top-down 2D games.</summary>
    public static int SortingOrderFromY(float worldY, float pixelsPerUnit = 0f)
        => (int)MathF.Round(-worldY * MathF.Max(1f, pixelsPerUnit > 0f ? pixelsPerUnit : Physics2D.PixelsPerUnit));

    public static Float2 MouseWorldPosition()
    {
        Camera? camera = Camera.Main;
        if (camera.IsNotValid()) return Float2.Zero;
        Float3 world = camera!.ScreenToWorldPoint(new Float3(Input.MousePosition.X, Input.MousePosition.Y, -camera.Transform.Position.Z));
        return new Float2(world.X, world.Y);
    }
}

/// <summary>Helpers for 3D gameplay and tools.</summary>
public static class Runtime3D
{
    public static Float3 MoveTowards(Float3 current, Float3 target, float maxDistance)
    {
        Float3 delta = target - current;
        float distance = Float3.Length(delta);
        if (distance <= maxDistance || distance < 1e-8f) return target;
        return current + delta / distance * maxDistance;
    }

    public static Float3 ClampMagnitude(Float3 value, float maxLength)
    {
        float squared = Float3.LengthSquared(value);
        if (squared <= maxLength * maxLength || squared < 1e-12f) return value;
        return Float3.Normalize(value) * maxLength;
    }

    public static Float3 Lerp(Float3 from, Float3 to, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return from + (to - from) * t;
    }

    public static Float3 SmoothDamp(Float3 current, Float3 target, ref Float3 velocity,
        float smoothTime, float maxSpeed, float deltaTime)
        => Maths.SmoothDamp(current, target, ref velocity, smoothTime, maxSpeed, deltaTime);

    public static Float2 WorldToScreen(Float3 world)
    {
        Camera? camera = Camera.Main;
        if (camera.IsNotValid()) return Float2.Zero;
        Float3 screen = camera!.WorldToScreenPoint(world);
        return new Float2(screen.X, screen.Y);
    }

    public static Float3 ScreenToWorld(Float2 screen, float depth = 10f)
    {
        Camera? camera = Camera.Main;
        if (camera.IsNotValid()) return Float3.Zero;
        return camera!.ScreenToWorldPoint(new Float3(screen.X, screen.Y, depth));
    }

    public static Ray MouseRay()
    {
        Camera? camera = Camera.Main;
        if (camera.IsNotValid()) return default;
        return camera!.ScreenPointToRay(new Float2(Input.MousePosition.X, Input.MousePosition.Y));
    }

    /// <summary>Where the mouse ray crosses a horizontal plane at <paramref name="worldY"/>.</summary>
    public static Float3 MouseOnPlane(float worldY = 0f)
    {
        Ray ray = MouseRay();
        if (MathF.Abs(ray.Direction.Y) < 1e-6f) return ray.Origin;
        float t = (worldY - ray.Origin.Y) / ray.Direction.Y;
        return ray.Origin + ray.Direction * t;
    }

    public static Float3 FlatDirection(Float3 from, Float3 to)
    {
        Float3 delta = to - from;
        delta.Y = 0f;
        return Float3.LengthSquared(delta) > 1e-8f ? Float3.Normalize(delta) : Float3.UnitZ;
    }
}

/// <summary>Extension methods that keep 2D code readable without reaching into Float3 every line.</summary>
public static class Transform2DExtensions
{
    public static Float2 GetPosition2D(this Transform transform)
        => new(transform.Position.X, transform.Position.Y);

    public static void SetPosition2D(this Transform transform, Float2 position)
        => transform.Position = new Float3(position.X, position.Y, transform.Position.Z);

    public static void Translate2D(this Transform transform, Float2 delta)
        => transform.Position = new Float3(transform.Position.X + delta.X, transform.Position.Y + delta.Y, transform.Position.Z);

    public static float GetRotation2D(this Transform transform) => transform.LocalEulerAngles.Z;

    public static void SetRotation2D(this Transform transform, float degrees)
        => transform.LocalEulerAngles = new Float3(transform.LocalEulerAngles.X, transform.LocalEulerAngles.Y, degrees);

    public static void Rotate2D(this Transform transform, float degrees)
        => transform.SetRotation2D(transform.GetRotation2D() + degrees);

    public static Float2 Right2D(this Transform transform)
    {
        float radians = transform.GetRotation2D() * MathF.PI / 180f;
        return new Float2(MathF.Cos(radians), MathF.Sin(radians));
    }

    public static Float2 Up2D(this Transform transform)
    {
        Float2 right = transform.Right2D();
        return new Float2(-right.Y, right.X);
    }
}
