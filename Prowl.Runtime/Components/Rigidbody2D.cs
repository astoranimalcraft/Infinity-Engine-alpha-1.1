// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;
using System.Collections.Generic;

using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>How a <see cref="Rigidbody2D"/> participates in the simulation.</summary>
public enum Rigidbody2DBodyType
{
    Dynamic,
    Kinematic,
    Static
}

/// <summary>One solid contact reported to a <see cref="Rigidbody2D"/>.</summary>
public readonly struct Collision2D
{
    public readonly Collider2D Collider;
    public readonly Collider2D OtherCollider;
    public readonly Float2 Normal;
    public readonly Float2 Point;
    public readonly float Separation;

    public Collision2D(Collider2D collider, Collider2D otherCollider, Float2 normal, Float2 point, float separation)
    {
        Collider = collider;
        OtherCollider = otherCollider;
        Normal = normal;
        Point = point;
        Separation = separation;
    }

    public GameObject GameObject => OtherCollider.GameObject;
    public Rigidbody2D? Rigidbody => OtherCollider.AttachedRigidbody;
}

/// <summary>
/// Moves a GameObject in the XY plane with velocity, gravity, angular motion and AABB collision
/// response. The contact query API remains available for games that need custom resolution.
/// </summary>
[AddComponentMenu("2D/Physics/Rigidbody 2D")]
[ComponentIcon("")]
public sealed class Rigidbody2D : Component
{
    public Float2 LinearVelocity;
    public float GravityScale = 1f;
    public bool UseGravity = true;
    public bool Simulate = true;
    public Rigidbody2DBodyType BodyType = Rigidbody2DBodyType.Dynamic;

    /// <summary>Multiplier applied by <see cref="AddForce"/> and <see cref="AddExplosionForce"/>.</summary>
    public float Mass = 1f;

    /// <summary>Drag per second, 0 keeps the current velocity.</summary>
    public float LinearDamping;

    /// <summary>Angular speed in degrees per second around Z.</summary>
    public float AngularVelocity;

    /// <summary>Drag per second applied to <see cref="AngularVelocity"/>.</summary>
    public float AngularDamping;

    public bool FreezeX;
    public bool FreezeY;
    public bool FreezeRotation;

    /// <summary>Velocity kept after a solid contact, from 0 (stop) to 1 (perfect bounce).</summary>
    [Range(0f, 1f)] public float Bounciness;

    /// <summary>Reserved for gameplay friction models; collision response uses <see cref="Bounciness"/>.</summary>
    [Range(0f, 1f)] public float Friction = 0.4f;

    /// <summary>True after the last step touched a surface below the body.</summary>
    public bool IsGrounded { get; private set; }

    /// <summary>Normal of the last floor contact, pointing away from the floor.</summary>
    public Float2 GroundNormal { get; private set; } = Float2.UnitY;

    public bool IsKinematic => BodyType == Rigidbody2DBodyType.Kinematic;
    public bool IsStatic => BodyType == Rigidbody2DBodyType.Static;
    public Float2 Velocity { get => LinearVelocity; set => LinearVelocity = value; }
    public Float2 Position => new(Transform.Position.X, Transform.Position.Y);
    public float Rotation => Transform.LocalEulerAngles.Z;

    public event Action<Collision2D>? CollisionEnter;
    public event Action<Collision2D>? CollisionStay;
    public event Action<Collision2D>? CollisionExit;
    public event Action<Collider2D>? TriggerEnter;
    public event Action<Collider2D>? TriggerStay;
    public event Action<Collider2D>? TriggerExit;

    private readonly HashSet<Collider2D> _solidContacts = [];
    private readonly HashSet<Collider2D> _triggerContacts = [];

    /// <summary>The colliders on this GameObject that take part in the 2D step.</summary>
    public Collider2D[] Colliders => [.. GetComponents<Collider2D>()];

    public void AddForce(Float2 force)
        => LinearVelocity += force / MathF.Max(0.0001f, Mass) * Time.DeltaTime;

    public void AddImpulse(Float2 impulse)
        => LinearVelocity += impulse / MathF.Max(0.0001f, Mass);

    /// <summary>Applies a force at a world point, producing torque around Z.</summary>
    public void AddForceAtPosition(Float2 force, Float2 position)
    {
        AddForce(force);
        AddTorque(Float2.Cross(position - Position, force));
    }

    /// <summary>Applies a rotational force in degrees per second squared.</summary>
    public void AddTorque(float torque)
        => AngularVelocity += torque / MathF.Max(0.0001f, Mass) * Time.DeltaTime;

    public void AddAngularImpulse(float impulse)
        => AngularVelocity += impulse / MathF.Max(0.0001f, Mass);

    /// <summary>Moves by <paramref name="delta"/> immediately, without touching the velocity.</summary>
    public void Move(Float2 delta)
    {
        Float3 p = Transform.Position;
        Transform.Position = new Float3(p.X + delta.X, p.Y + delta.Y, p.Z);
    }

    /// <summary>Teleports the body in the XY plane, preserving Z.</summary>
    public void MovePosition(Float2 position)
        => Transform.Position = new Float3(position.X, position.Y, Transform.Position.Z);

    /// <summary>Sets the Z rotation in degrees.</summary>
    public void MoveRotation(float degrees)
        => Transform.LocalEulerAngles = new Float3(Transform.LocalEulerAngles.X, Transform.LocalEulerAngles.Y, degrees);

    public void SetVelocity(Float2 velocity) => LinearVelocity = velocity;
    public void Stop() { LinearVelocity = Float2.Zero; AngularVelocity = 0f; }

    /// <summary>Pushes this body away from <paramref name="center"/> with a falloff over <paramref name="radius"/>.</summary>
    public void AddExplosionForce(float strength, Float2 center, float radius)
    {
        Float2 position = Position;
        Float2 offset = position - center;
        float distance = Float2.Length(offset);
        if (distance >= radius || distance < 1e-4f) return;
        AddImpulse(Float2.Normalize(offset) * (strength * (1f - distance / radius)));
    }

    public override void OnDisable()
    {
        _solidContacts.Clear();
        _triggerContacts.Clear();
        IsGrounded = false;
    }

    public override void FixedUpdate()
    {
        if (!Simulate || BodyType == Rigidbody2DBodyType.Static) return;

        Float2 velocity = LinearVelocity;
        if (BodyType == Rigidbody2DBodyType.Dynamic)
        {
            if (UseGravity)
                velocity += Physics2D.Gravity * (GravityScale * Time.FixedDeltaTime);

            if (LinearDamping > 0f)
                velocity *= MathF.Max(0f, 1f - LinearDamping * Time.FixedDeltaTime);
        }

        if (FreezeX) velocity.X = 0f;
        if (FreezeY) velocity.Y = 0f;

        Float2 delta = velocity * Time.FixedDeltaTime;
        if (BodyType == Rigidbody2DBodyType.Dynamic)
        {
            Physics2DMoveResult move = Physics2D.MoveBody(Transform, Colliders, delta, GameObject.Scene);
            if (move.Hit)
            {
                if (MathF.Abs(move.Normal.X) > 0.5f)
                    velocity.X = -velocity.X * Bounciness;
                if (MathF.Abs(move.Normal.Y) > 0.5f)
                {
                    velocity.Y = -velocity.Y * Bounciness;
                    if (MathF.Abs(velocity.Y) < 0.05f) velocity.Y = 0f;
                }
            }
            IsGrounded = move.Grounded;
            if (move.Grounded) GroundNormal = move.Normal;
        }
        else
        {
            Move(delta);
            IsGrounded = false;
        }

        LinearVelocity = velocity;

        if (!FreezeRotation && MathF.Abs(AngularVelocity) > 1e-5f)
        {
            if (AngularDamping > 0f)
                AngularVelocity *= MathF.Max(0f, 1f - AngularDamping * Time.FixedDeltaTime);
            MoveRotation(Rotation + AngularVelocity * Time.FixedDeltaTime);
        }

        UpdateContacts();
    }

    private void UpdateContacts()
    {
        Contact2D[] contacts = Physics2D.GetContacts(Colliders, GameObject.Scene, includeTriggers: true);
        var solids = new HashSet<Collider2D>();
        var triggers = new HashSet<Collider2D>();

        foreach (Contact2D contact in contacts)
        {
            Collider2D other = contact.Other;
            if (contact.IsTrigger)
            {
                triggers.Add(other);
                if (_triggerContacts.Add(other))
                    TriggerEnter?.Invoke(other);
                else
                    TriggerStay?.Invoke(other);
            }
            else
            {
                solids.Add(other);
                var collision = new Collision2D(contact.Collider, other, contact.Normal, contact.Point, contact.Separation);
                if (_solidContacts.Add(other))
                    CollisionEnter?.Invoke(collision);
                else
                    CollisionStay?.Invoke(collision);
            }
        }

        foreach (Collider2D other in _solidContacts)
            if (!solids.Contains(other)) CollisionExit?.Invoke(new Collision2D(other, other, Float2.Zero, Position, 0f));

        foreach (Collider2D other in _triggerContacts)
            if (!triggers.Contains(other)) TriggerExit?.Invoke(other);

        _solidContacts.Clear();
        foreach (Collider2D other in solids) _solidContacts.Add(other);
        _triggerContacts.Clear();
        foreach (Collider2D other in triggers) _triggerContacts.Add(other);
    }
}
