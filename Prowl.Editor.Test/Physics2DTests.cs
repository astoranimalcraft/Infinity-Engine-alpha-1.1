// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using Infinity.Runtime;
using Infinity.Runtime.Resources;
using Infinity.Vector;

using Xunit;

namespace Infinity.Editor.Test;

public class Physics2DTests
{
    private static (SceneInstance Scene, GameObject Body, BoxCollider2D BodyCollider) CreatePair()
    {
        var scene = new SceneInstance(SceneMode.Edit);
        var floor = new GameObject("Floor");
        floor.Transform.Position = new Float3(0f, -0.5f, 0f);
        floor.AddComponent<BoxCollider2D>().Size = new Float2(4f, 1f);
        scene.Add(floor);

        var body = new GameObject("Body");
        body.Transform.Position = new Float3(0f, 1.5f, 0f);
        var box = body.AddComponent<BoxCollider2D>();
        box.Size = new Float2(1f, 1f);
        scene.Add(body);
        scene.Activate();
        return (scene, body, box);
    }

    [Fact]
    public void MoveBodyStopsOnAFloorAndReportsGrounded()
    {
        (SceneInstance scene, GameObject body, BoxCollider2D box) = CreatePair();
        using (scene)
        {
            Physics2DMoveResult result = Physics2D.MoveBody(body.Transform, [box], new Float2(0f, -1.2f), scene);

            Assert.True(result.Hit);
            Assert.True(result.Grounded);
            Assert.Equal(0f, result.Translation.X, 3);
        }
    }

    [Fact]
    public void RigidbodyFallsAndRestsOnAStaticCollider()
    {
        (SceneInstance scene, GameObject body, _) = CreatePair();
        using (scene)
        {
            var rb = body.AddComponent<Rigidbody2D>();
            for (int i = 0; i < 60; i++) rb.FixedUpdate();

            Assert.True(rb.IsGrounded);
            Assert.InRange(body.Transform.Position.Y, 0.49f, 0.52f);
            Assert.True(rb.LinearVelocity.Y <= 0.05f);
        }
    }

    [Fact]
    public void PhysicsQueriesFindTheFloor()
    {
        (SceneInstance scene, _, _) = CreatePair();
        using (scene)
        {
            Assert.True(Physics2D.Raycast(new Float2(1.5f, 2f), new Float2(0f, -1f), 5f,
                out RaycastHit2D hit, scene));
            Assert.Equal("Floor", hit.GameObject.Name);
            Assert.NotEmpty(Physics2D.OverlapCircle(new Float2(0f, -0.5f), 0.25f, scene));
            Assert.True(Physics2D.Linecast(new Float2(1.5f, 2f), new Float2(1.5f, -1f), scene));
        }
    }

    [Fact]
    public void Runtime2DAnglesPixelsAndMovementAreStable()
    {
        Float2 up = Runtime2D.FromAngle(90f);
        Assert.Equal(0f, up.X, 3);
        Assert.Equal(1f, up.Y, 3);
        Assert.Equal(90f, Runtime2D.ToAngle(up), 3);
        Assert.Equal(new Float2(1f, 0f), Runtime2D.SnapToPixel(new Float2(1.004f, 0f), 100f));
        Float2 clamped = Runtime2D.ClampMagnitude(new Float2(10f, 0f), 2f);
        Assert.Equal(2f, clamped.X, 3);
        Assert.Equal(0f, clamped.Y, 3);
    }
}
