// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;

using Infinity.Runtime.Resources;
using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>
/// Applies an upward force and drag to bodies inside a rectangle, for water, lava, mud or low-gravity zones.
/// The force is strongest at <see cref="SurfaceY"/> and fades toward the bottom of the zone.
/// </summary>
[AddComponentMenu("2D/Physics/Buoyancy Effector 2D")]
[ComponentIcon("\uf043")]
public sealed class BuoyancyEffector2D : Component
{
    public Float2 Size = new(4f, 3f);
    public Float2 Offset;

    /// <summary>World Y of the surface. Bodies above it are not affected.</summary>
    public float SurfaceY;

    public float BuoyancyForce = 24f;
    public bool UseFalloff = true;
    public bool ApplyDrag = true;
    [Range(0f, 4f)] public float Drag = 0.8f;
    public bool AffectStaticBodies;

    public Float2 Center => new(Transform.Position.X + Offset.X, Transform.Position.Y + Offset.Y);
    public Float2 BoundsMin => Center - new Float2(MathF.Abs(Size.X) * 0.5f, MathF.Abs(Size.Y) * 0.5f);
    public Float2 BoundsMax => Center + new Float2(MathF.Abs(Size.X) * 0.5f, MathF.Abs(Size.Y) * 0.5f);

    public override void FixedUpdate()
    {
        SceneInstance? scene = GameObject.Scene;
        if (scene.IsNotValid()) return;

        Float2 min = BoundsMin, max = BoundsMax;
        foreach (Rigidbody2D body in scene!.GetAll<Rigidbody2D>())
        {
            if (body.IsNotValid()) continue;
            if (!AffectStaticBodies && (body.IsStatic || body.BodyType == Rigidbody2DBodyType.Static)) continue;

            Float2 position = body.Position;
            if (position.X < min.X || position.X > max.X || position.Y < min.Y || position.Y > max.Y) continue;
            if (position.Y > SurfaceY) continue;

            float depth = Math.Clamp((SurfaceY - position.Y) / MathF.Max(0.01f, SurfaceY - min.Y), 0f, 1f);
            float strength = UseFalloff ? BuoyancyForce * (1f - depth * 0.85f) : BuoyancyForce;
            body.AddForce(new Float2(0f, strength));
            if (ApplyDrag)
                body.LinearVelocity *= MathF.Max(0f, 1f - Drag * Time.FixedDeltaTime);
        }
    }
}
