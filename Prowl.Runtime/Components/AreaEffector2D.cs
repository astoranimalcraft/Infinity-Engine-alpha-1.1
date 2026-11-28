// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;
using System.Collections.Generic;

using Infinity.Runtime.Resources;
using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>
/// Applies a constant force, gravity and drag to every <see cref="Rigidbody2D"/> inside a rectangle.
/// Useful for wind zones, water, conveyors and low-gravity rooms.
/// </summary>
[AddComponentMenu("2D/Physics/Area Effector 2D")]
[ComponentIcon("\uf0c8")]
public sealed class AreaEffector2D : Component
{
    public Float2 Size = new(4f, 3f);
    public Float2 Offset;
    public Float2 Force = new(0f, 0f);
    public bool UseGravity = true;
    public float GravityScale = 1f;
    public bool ApplyDrag;
    [Range(0f, 1f)] public float Drag = 0.1f;

    public event Action<Rigidbody2D>? BodyEntered;
    public event Action<Rigidbody2D>? BodyExited;

    private readonly HashSet<Rigidbody2D> _inside = [];

    public Float2 Center => new Float2(Transform.Position.X, Transform.Position.Y) + Offset;
    public Float2 BoundsMin => Center - new Float2(MathF.Abs(Size.X) * 0.5f, MathF.Abs(Size.Y) * 0.5f);
    public Float2 BoundsMax => Center + new Float2(MathF.Abs(Size.X) * 0.5f, MathF.Abs(Size.Y) * 0.5f);

    public bool Contains(Float2 point)
    {
        Float2 min = BoundsMin, max = BoundsMax;
        return point.X >= min.X && point.X <= max.X && point.Y >= min.Y && point.Y <= max.Y;
    }

    public override void FixedUpdate()
    {
        SceneInstance? scene = GameObject.Scene;
        if (scene.IsNotValid()) return;

        var inside = new HashSet<Rigidbody2D>();
        foreach (Rigidbody2D body in scene!.GetAll<Rigidbody2D>())
        {
            if (body.IsNotValid() || body.IsStatic || !Contains(body.Position)) continue;
            inside.Add(body);
            if (_inside.Add(body)) BodyEntered?.Invoke(body);

            body.AddForce(Force);
            if (UseGravity)
                body.AddForce(Physics2D.Gravity * (GravityScale * body.Mass));
            if (ApplyDrag)
                body.LinearVelocity *= MathF.Max(0f, 1f - Drag * Time.FixedDeltaTime);
        }

        foreach (Rigidbody2D body in _inside)
            if (!inside.Contains(body)) BodyExited?.Invoke(body);
        _inside.Clear();
        foreach (Rigidbody2D body in inside) _inside.Add(body);
    }

    public override void OnDisable()
    {
        foreach (Rigidbody2D body in _inside) BodyExited?.Invoke(body);
        _inside.Clear();
    }
}
