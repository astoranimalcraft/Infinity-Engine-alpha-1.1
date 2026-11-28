// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;

using Infinity.Runtime.Resources;
using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>
/// Pulls every <see cref="Rigidbody2D"/> toward a point, or pushes it away with a negative force.
/// The force fades out toward the radius, which makes it useful for magnets, black holes and blast zones.
/// </summary>
[AddComponentMenu("2D/Physics/Point Effector 2D")]
[ComponentIcon("\uf192")]
public sealed class PointEffector2D : Component
{
    public float Radius = 4f;
    public Float2 Offset;

    /// <summary>Positive pulls bodies in, negative pushes them out.</summary>
    public float Force = 8f;

    public bool UseFalloff = true;
    public bool AffectStaticBodies;

    public Float2 Center => new(Transform.Position.X + Offset.X, Transform.Position.Y + Offset.Y);

    public override void FixedUpdate()
    {
        SceneInstance? scene = GameObject.Scene;
        if (scene.IsNotValid()) return;

        float radius = MathF.Max(0.0001f, Radius);
        foreach (Rigidbody2D body in scene!.GetAll<Rigidbody2D>())
        {
            if (body.IsNotValid()) continue;
            if (!AffectStaticBodies && (body.IsStatic || body.BodyType == Rigidbody2DBodyType.Static)) continue;

            Float2 offset = Center - body.Position;
            float distance = Float2.Length(offset);
            if (distance <= 1e-4f || distance > radius) continue;

            float falloff = UseFalloff ? 1f - distance / radius : 1f;
            body.AddForce(Float2.Normalize(offset) * (Force * falloff));
        }
    }
}
