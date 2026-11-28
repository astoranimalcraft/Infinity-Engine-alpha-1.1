// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;

using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>
/// A small platformer controller with acceleration, gravity, jumping and collision response.
/// It uses the colliders on this GameObject and leaves animations and input remapping to gameplay.
/// </summary>
[AddComponentMenu("2D/Physics/Character Controller 2D")]
[ComponentIcon("")]
public sealed class CharacterController2D : Component
{
    public float MoveSpeed = 6f;
    public float Acceleration = 45f;
    public float JumpHeight = 2.2f;
    public float Gravity = -26f;
    public float GroundCheckDistance = 0.08f;
    public bool ReadKeyboard = true;
    public bool ControlEnabled = true;
    public Float2 Velocity;
    public bool IsGrounded { get; private set; }

    /// <summary>Set by gameplay when <see cref="ReadKeyboard"/> is false.</summary>
    public float InputX;
    public bool JumpRequested;

    public Collider2D[] Colliders => [.. GetComponents<Collider2D>()];

    public override void Start() => IsGrounded = CheckGrounded();

    public override void Update()
    {
        if (!ControlEnabled) return;

        float dt = Time.DeltaTime;
        if (ReadKeyboard)
        {
            InputX = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.Left)) InputX -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.Right)) InputX += 1f;
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.Up))
                JumpRequested = true;
        }

        float targetX = Math.Clamp(InputX, -1f, 1f) * MoveSpeed;
        Velocity.X += Math.Clamp(targetX - Velocity.X, -Acceleration * dt, Acceleration * dt);
        Velocity.Y += Gravity * dt;

        if (JumpRequested)
        {
            JumpRequested = false;
            TryJump();
        }

        Move(Velocity * dt);
    }

    /// <summary>Moves by a world-space delta and resolves solid 2D colliders.</summary>
    public void Move(Float2 delta)
    {
        Physics2DMoveResult result = Physics2D.MoveBody(Transform, Colliders, delta, GameObject.Scene);
        IsGrounded = result.Grounded || CheckGrounded();
        if (result.Grounded && Velocity.Y < 0f) Velocity.Y = 0f;
        if (MathF.Abs(result.Normal.X) > 0.5f) Velocity.X = 0f;
    }

    /// <summary>Queues a jump for the next update.</summary>
    public void Jump() => JumpRequested = true;

    /// <summary>Jumps immediately when grounded.</summary>
    public bool TryJump()
    {
        if (!IsGrounded) return false;
        Velocity.Y = MathF.Sqrt(MathF.Max(0f, -2f * Gravity * MathF.Max(0.01f, JumpHeight)));
        IsGrounded = false;
        return true;
    }

    /// <summary>True when a solid surface is within <see cref="GroundCheckDistance"/> below the collider.</summary>
    public bool CheckGrounded()
    {
        Collider2D[] colliders = Colliders;
        if (colliders.Length == 0) return false;

        foreach (Collider2D collider in colliders)
        {
            if (!collider.IsValid() || collider.IsTrigger) continue;
            Float2 size = collider.Size;
            Float2 center = new(collider.Center.X, collider.BoundsMin.Y - GroundCheckDistance * 0.5f);
            if (Physics2D.OverlapBox(center, new Float2(MathF.Max(0.02f, size.X * 0.9f), GroundCheckDistance),
                    GameObject.Scene).Length > 0)
                return true;
        }
        return false;
    }

    public void SetVelocity(Float2 velocity) => Velocity = velocity;
    public void Stop() { Velocity = Float2.Zero; }
}
