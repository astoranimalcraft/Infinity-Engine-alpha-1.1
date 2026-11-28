// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;

using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>
/// Follows a target transform with smoothing, an optional world offset and an optional dead zone.
/// Sprite cameras, sidekicks, floating labels and orbiting pickups can use it without writing a script.
/// </summary>
[AddComponentMenu("2D/Gameplay/Follow Target 2D")]
[ComponentIcon("\uf0c1")]
public sealed class FollowTarget2D : Component
{
    public Transform? Target;
    public Float2 Offset;
    public float SmoothTime = 0.15f;
    public bool FollowX = true;
    public bool FollowY = true;
    public bool FollowZ;

    /// <summary>Radius around the target in which the follower does not move, in world units.</summary>
    public float DeadZone;

    /// <summary>Keeps the local Z when on, so a 2D follower stays on the sprite plane.</summary>
    public bool KeepLocalZ = true;

    private Float2 _velocity;
    private Float3 _start;

    public override void Start() => _start = Transform.Position;

    public override void LateUpdate()
    {
        if (Target is null) return;

        Float3 target = Target!.Position;
        Float2 current = new(Transform.Position.X, Transform.Position.Y);
        Float2 desired = new(
            (FollowX ? target.X : current.X) + Offset.X,
            (FollowY ? target.Y : current.Y) + Offset.Y);

        if (DeadZone > 0f && Float2.Distance(current, desired) < DeadZone)
            desired = current;

        Float2 smoothed = Maths.SmoothDamp(current, desired, ref _velocity,
            MathF.Max(0f, SmoothTime), float.PositiveInfinity, Time.DeltaTime);

        float z = KeepLocalZ ? _start.Z : FollowZ ? target.Z + _start.Z : Transform.Position.Z;
        Transform.Position = new Float3(smoothed.X, smoothed.Y, z);
    }

    /// <summary>Jumps straight to the target, clearing the smoothing velocity.</summary>
    public void Snap()
    {
        if (Target is null) return;
        _velocity = Float2.Zero;
        Transform.Position = new Float3(
            FollowX ? Target!.Position.X + Offset.X : Transform.Position.X,
            FollowY ? Target.Position.Y + Offset.Y : Transform.Position.Y,
            Transform.Position.Z);
    }
}
