// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;

using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>
/// Keeps two 2D bodies at a target distance. It applies a spring force along the anchor line and
/// breaks when the force exceeds <see cref="BreakForce"/>.
/// </summary>
[AddComponentMenu("2D/Physics/Distance Joint 2D")]
[ComponentIcon("\uf0c1")]
public class DistanceJoint2D : Component
{
    public Rigidbody2D? ConnectedBody;
    public Float2 Anchor = new(0f, 0.5f);
    public Float2 ConnectedAnchor;
    public float Distance = 1f;
    public bool AutoConfigureDistance = true;
    public float Spring = 240f;
    public float Damper = 12f;
    public float BreakForce = float.PositiveInfinity;

    private bool _configured;

    protected Rigidbody2D? Body => GetComponentInParent<Rigidbody2D>();

    public override void Start()
    {
        if (AutoConfigureDistance) ConfigureDistance();
    }

    /// <summary>Sets <see cref="Distance"/> to the current distance between the two anchors.</summary>
    public void ConfigureDistance()
    {
        if (Body is not { } body) return;
        Distance = Float2.Distance(WorldAnchor(body, Anchor), WorldAnchor(ConnectedBody, ConnectedAnchor));
        _configured = true;
    }

    public override void FixedUpdate()
    {
        if (Body is not { } body) return;
        if (!_configured && AutoConfigureDistance) ConfigureDistance();
        if (Distance <= 0.0001f) return;

        Float2 a = WorldAnchor(body, Anchor);
        Float2 b = WorldAnchor(ConnectedBody, ConnectedAnchor);
        Float2 delta = b - a;
        float current = Float2.Length(delta);
        if (current < 0.0001f) return;

        Float2 direction = delta / current;
        float error = current - Distance;
        Float2 relative = (ConnectedBody.IsValid() ? ConnectedBody!.LinearVelocity : Float2.Zero) - body.LinearVelocity;
        float closing = Float2.Dot(relative, direction);
        float force = error * Spring + closing * Damper;

        if (MathF.Abs(force) > BreakForce)
        {
            Enabled = false;
            return;
        }

        body.AddImpulse(direction * force * Time.FixedDeltaTime);
        if (ConnectedBody.IsValid())
            ConnectedBody!.AddImpulse(-direction * force * Time.FixedDeltaTime);
    }

    private static Float2 WorldAnchor(Rigidbody2D? body, Float2 local)
        => body.IsValid() ? body!.Position + local : local;
}

/// <summary>A distance joint with spring-oriented defaults.</summary>
[AddComponentMenu("2D/Physics/Spring Joint 2D")]
[ComponentIcon("\uf0c1")]
public sealed class SpringJoint2D : DistanceJoint2D
{
    public SpringJoint2D()
    {
        Spring = 80f;
        Damper = 8f;
    }
}
