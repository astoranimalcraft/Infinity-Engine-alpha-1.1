// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;

using Infinity.Vector;

namespace Infinity.Runtime;

/// <summary>
/// Eight-direction movement for a <see cref="Rigidbody2D"/>, with acceleration, sprint and a short dash.
/// Input can be read from the keyboard or supplied by gameplay through <see cref="InputDirection"/>.
/// </summary>
[AddComponentMenu("2D/Gameplay/Top Down Controller 2D")]
[ComponentIcon("\uf0b2")]
public sealed class TopDownController2D : Component
{
    public Rigidbody2D? Body;
    public bool AutoCreateBody = true;
    public bool ReadKeyboard = true;
    public bool ControlEnabled = true;

    public float MoveSpeed = 6f;
    public float Acceleration = 45f;
    public float SprintMultiplier = 1.6f;
    public float DashSpeed = 16f;
    public float DashDuration = 0.14f;
    public float DashCooldown = 0.6f;
    public bool DashWhileHoldingDirection = true;

    /// <summary>Set by gameplay when <see cref="ReadKeyboard"/> is false.</summary>
    public Float2 InputDirection;

    /// <summary>Set by gameplay when <see cref="ReadKeyboard"/> is false.</summary>
    public bool SprintRequested;

    /// <summary>Set by gameplay when <see cref="ReadKeyboard"/> is false.</summary>
    public bool DashRequested;

    public bool IsDashing => _dashTime > 0f;
    public float DashCooldownRemaining => _cooldown;

    private float _dashTime;
    private float _cooldown;
    private Float2 _dashDirection;

    public override void Start()
    {
        if (Body.IsNotValid() && AutoCreateBody)
            Body = GameObject.AddComponent<Rigidbody2D>();
        if (Body.IsValid())
            Body!.FreezeRotation = true;
    }

    public override void Update()
    {
        if (Body.IsNotValid())
        {
            if (!AutoCreateBody) return;
            Body = GameObject.AddComponent<Rigidbody2D>();
        }

        if (!ControlEnabled)
        {
            InputDirection = Float2.Zero;
            SprintRequested = false;
            DashRequested = false;
            return;
        }

        if (ReadKeyboard)
        {
            InputDirection = Float2.Zero;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.Left)) InputDirection.X -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.Right)) InputDirection.X += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.Down)) InputDirection.Y -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.Up)) InputDirection.Y += 1f;
            SprintRequested = Input.GetKey(KeyCode.ShiftLeft) || Input.GetKey(KeyCode.ShiftRight);
            if (Input.GetKeyDown(KeyCode.Space)) DashRequested = true;
        }

        float dt = Time.DeltaTime;
        _cooldown = MathF.Max(0f, _cooldown - dt);

        Float2 direction = Float2.Length(InputDirection) > 1e-4f ? Float2.Normalize(InputDirection) : Float2.Zero;
        if (DashRequested)
        {
            DashRequested = false;
            TryDash(direction);
        }
        else if (DashWhileHoldingDirection && direction != Float2.Zero && _cooldown <= 0f)
        {
            // The keyboard only raises DashRequested for one frame, so a held dash input keeps dashing
            // after its cooldown instead of needing a fresh press.
            if (ReadKeyboard && Input.GetKey(KeyCode.Space)) TryDash(direction);
        }

        if (_dashTime > 0f)
        {
            _dashTime -= dt;
            Body!.LinearVelocity = _dashDirection * DashSpeed;
            return;
        }

        float speed = MoveSpeed * (SprintRequested ? SprintMultiplier : 1f);
        Float2 target = direction * speed;
        Float2 velocity = Body!.LinearVelocity;
        float change = Acceleration * dt;
        Body.LinearVelocity = new Float2(
            MoveTowards(velocity.X, target.X, change),
            MoveTowards(velocity.Y, target.Y, change));
    }

    /// <summary>Starts a dash in <paramref name="direction"/>, or the current facing when null.</summary>
    public bool TryDash(Float2? direction = null)
    {
        if (_cooldown > 0f || Body.IsNotValid()) return false;
        Float2 dir = direction is { } value && Float2.Length(value) > 1e-4f ? Float2.Normalize(value) : Float2.UnitY;
        _dashDirection = dir;
        _dashTime = MathF.Max(0.01f, DashDuration);
        _cooldown = MathF.Max(DashDuration, DashCooldown);
        Body!.LinearVelocity = _dashDirection * DashSpeed;
        return true;
    }

    /// <summary>Feeds gameplay input directly, for controllers that do not read the keyboard.</summary>
    public void SetInput(Float2 direction, bool sprint = false) => (InputDirection, SprintRequested) = (direction, sprint);

    /// <summary>Stops horizontal and vertical movement without disabling the controller.</summary>
    public void Stop()
    {
        _dashTime = 0f;
        if (Body.IsValid()) Body!.LinearVelocity = Float2.Zero;
    }

    private static float MoveTowards(float current, float target, float maxDelta)
    {
        float delta = target - current;
        return MathF.Abs(delta) <= maxDelta ? target : current + MathF.Sign(delta) * maxDelta;
    }
}
