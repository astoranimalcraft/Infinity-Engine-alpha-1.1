// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;

using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>
/// Makes an orthographic camera follow a 2D target with smoothing, world bounds, zoom limits and shake.
/// Attach it to the same GameObject as the <see cref="Runtime.Camera"/>.
/// </summary>
[AddComponentMenu("2D/Camera/Camera 2D")]
[ComponentIcon("\uf030")]
public sealed class Camera2D : Component
{
    public Camera? TargetCamera;
    public Transform? Target;
    public Float2 Offset;
    public float SmoothTime = 0.12f;
    public bool FollowX = true;
    public bool FollowY = true;
    public bool UseBounds;
    public Float2 BoundsMin = new(-20f, -20f);
    public Float2 BoundsMax = new(20f, 20f);
    public float OrthographicSize = 5f;
    public float MinOrthographicSize = 0.5f;
    public float MaxOrthographicSize = 50f;
    public bool PixelSnap;

    private Camera? _camera;
    private Float2 _velocity;
    private float _shakeIntensity;
    private float _shakeTime;
    private float _shakeDuration;

    public Camera Camera
    {
        get
        {
            if (_camera.IsValid()) return _camera!;
            _camera = TargetCamera.IsValid() ? TargetCamera : GetComponent<Camera>();
            if (_camera.IsNotValid()) _camera = Infinity.Runtime.Camera.Main;
            return _camera!;
        }
    }

    public Float2 Position => new(Transform.Position.X, Transform.Position.Y);

    public override void Start()
    {
        Camera cam = Camera;
        if (cam.IsValid())
        {
            cam.ProjectionMode = Runtime.Camera.ProjectionType.Orthographic;
            cam.OrthographicSize = Math.Clamp(OrthographicSize, MinOrthographicSize, MaxOrthographicSize);
        }
        if (Target is not null) SnapToTarget();
    }

    public override void LateUpdate()
    {
        Camera cam = Camera;
        if (cam.IsNotValid()) return;

        Float2 desired = Position;
        if (Target is not null)
        {
            desired = new Float2(Target!.Position.X, Target.Position.Y) + Offset;
            if (!FollowX) desired.X = Position.X;
            if (!FollowY) desired.Y = Position.Y;

            desired = Maths.SmoothDamp(Position, desired, ref _velocity,
                MathF.Max(0f, SmoothTime), float.PositiveInfinity, Time.DeltaTime);
        }

        if (UseBounds)
        {
            float halfHeight = Math.Clamp(OrthographicSize, MinOrthographicSize, MaxOrthographicSize);
            float aspect = cam.ScreenSize.Y > 0f ? cam.ScreenSize.X / cam.ScreenSize.Y : 1f;
            float halfWidth = halfHeight * aspect;
            desired.X = BoundsMax.X - BoundsMin.X <= halfWidth * 2f
                ? (BoundsMin.X + BoundsMax.X) * 0.5f
                : Math.Clamp(desired.X, BoundsMin.X + halfWidth, BoundsMax.X - halfWidth);
            desired.Y = BoundsMax.Y - BoundsMin.Y <= halfHeight * 2f
                ? (BoundsMin.Y + BoundsMax.Y) * 0.5f
                : Math.Clamp(desired.Y, BoundsMin.Y + halfHeight, BoundsMax.Y - halfHeight);
        }

        if (PixelSnap)
        {
            float pixelsPerUnit = MathF.Max(1f, Physics2D.PixelsPerUnit);
            desired = new Float2(MathF.Round(desired.X * pixelsPerUnit) / pixelsPerUnit,
                MathF.Round(desired.Y * pixelsPerUnit) / pixelsPerUnit);
        }

        if (_shakeTime > 0f)
        {
            _shakeTime -= Time.DeltaTime;
            float falloff = _shakeDuration > 0f ? Math.Clamp(_shakeTime / _shakeDuration, 0f, 1f) : 0f;
            float amount = _shakeIntensity * falloff;
            float t = (float)Time.UnscaledTotalTime;
            desired += new Float2(MathF.Sin(t * 91f) * amount, MathF.Cos(t * 73f) * amount);
        }
        else if (UseBounds)
        {
            cam.OrthographicSize = Math.Clamp(OrthographicSize, MinOrthographicSize, MaxOrthographicSize);
        }

        Transform.Position = new Float3(desired.X, desired.Y, Transform.Position.Z);
    }

    /// <summary>Moves the camera to the target immediately, ignoring smoothing.</summary>
    public void SnapToTarget()
    {
        if (Target is null) return;
        _velocity = Float2.Zero;
        Transform.Position = new Float3(Target!.Position.X + Offset.X, Target.Position.Y + Offset.Y, Transform.Position.Z);
    }

    public void SetZoom(float size)
        => OrthographicSize = Math.Clamp(size, MinOrthographicSize, MaxOrthographicSize);

    /// <summary>Adds a decaying positional shake.</summary>
    public void Shake(float intensity, float duration)
    {
        _shakeIntensity = MathF.Max(_shakeIntensity, MathF.Max(0f, intensity));
        _shakeDuration = MathF.Max(0.01f, duration);
        _shakeTime = _shakeDuration;
    }

    public Float2 WorldToScreen(Float2 world)
    {
        Float3 screen = Camera.WorldToScreenPoint(new Float3(world.X, world.Y, 0f));
        return new Float2(screen.X, screen.Y);
    }

    public Float2 ScreenToWorld(Float2 screen)
    {
        Float3 world = Camera.ScreenToWorldPoint(new Float3(screen.X, screen.Y, -Camera.Transform.Position.Z));
        return new Float2(world.X, world.Y);
    }

    public Float2 MouseWorldPosition => ScreenToWorld(new Float2(Input.MousePosition.X, Input.MousePosition.Y));
}
