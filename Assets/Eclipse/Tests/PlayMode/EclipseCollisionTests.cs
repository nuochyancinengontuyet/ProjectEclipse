using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class EclipseCollisionTests
{
    [TestCase(-1, 13.1f, 0.45f)]
    [TestCase(1, 13.1f, 0.45f)]
    [TestCase(-1, 18f, 0.45f)]
    [TestCase(1, 18f, 0.45f)]
    [TestCase(-1, 13.1f, 1.2f)]
    [TestCase(1, 13.1f, 1.2f)]
    public void DiagonalJumpCannotPassThroughSolidBlock(int side, float speed, float height)
    {
        var oldMode = Physics2D.simulationMode;
        GameObject actor = null;
        GameObject block = null;
        try
        {
            Physics2D.simulationMode = SimulationMode2D.Script;
            Vector2 origin = new Vector2(5000f, 5000f);
            block = new GameObject("Test masonry");
            block.transform.position = origin;
            var terrain = block.AddComponent<BoxCollider2D>();
            terrain.size = new Vector2(3f, height);
            actor = new GameObject("Test player");
            actor.layer = 2;
            actor.transform.position = origin + new Vector2(side * 1.1f, -(height / 2f + .7f + .35f));
            var body = actor.AddComponent<Rigidbody2D>();
            body.gravityScale = 3;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var capsule = actor.AddComponent<CapsuleCollider2D>();
            capsule.size = new Vector2(.48f, 1.40f);
            capsule.direction = CapsuleDirection2D.Vertical;
            Type playerType = Type.GetType("Eclipse.EclipsePlayer, Assembly-CSharp", true);
            var player = (MonoBehaviour)actor.AddComponent(playerType);
            player.enabled = false;
            var setVelocity = playerType.GetMethod("SetSafeVelocity", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(setVelocity, Is.Not.Null);
            Physics2D.SyncTransforms();
            float startY = body.position.y;
            for (int i = 0; i < 20; i++)
            {
                setVelocity.Invoke(player, new object[] { new Vector2(-side * 5f, speed) });
                Physics2D.Simulate(Time.fixedDeltaTime);
                var distance = terrain.Distance(capsule);
                Assert.That(distance.distance, Is.GreaterThan(-.035f), "Penetration at step " + i);
                Assert.That(body.position.y, Is.LessThan(origin.y), "Player crossed the solid block");
            }
            Assert.That(body.position.y, Is.GreaterThan(startY + .05f), "Player never moved toward the block");
        }
        finally
        {
            if (actor) UnityEngine.Object.DestroyImmediate(actor);
            if (block) UnityEngine.Object.DestroyImmediate(block);
            Physics2D.simulationMode = oldMode;
        }
    }

    [TestCase(-1)]
    [TestCase(1)]
    public void DashStopsAtSolidWall(int side)
    {
        WithPlayer((player, body, capsule, origin) =>
        {
            var wall = new GameObject("Dash wall");
            try
            {
                wall.transform.position = origin + new Vector2(side * 1.2f, 0);
                var solid = wall.AddComponent<BoxCollider2D>();
                solid.size = new Vector2(.2f, 6f);
                Physics2D.SyncTransforms();
                Set(player, "facing", (float)side);
                Set(player, "dashQueued", true);
                Set(player, "dashBuffer", .12f);
                for (int i = 0; i < 8; i++)
                {
                    Invoke(player, "FixedUpdate");
                    Physics2D.Simulate(Time.fixedDeltaTime);
                    Assert.That(solid.Distance(capsule).distance, Is.GreaterThan(-.035f));
                    Assert.That((body.position.x - origin.x) * side, Is.LessThan(1.1f));
                }
                Assert.That((body.position.x - origin.x) * side, Is.GreaterThan(.25f));
            }
            finally { UnityEngine.Object.DestroyImmediate(wall); }
        });
    }

    [Test]
    public void FallingPlayerLandsWithoutCrossingFloor()
    {
        WithPlayer((player, body, capsule, origin) =>
        {
            var floor = new GameObject("Landing floor");
            try
            {
                floor.transform.position = origin + Vector2.down * 2f;
                var solid = floor.AddComponent<BoxCollider2D>();
                solid.size = new Vector2(8f, .25f);
                Physics2D.SyncTransforms();
                body.linearVelocity = Vector2.down * 21f;
                bool landed = false;
                for (int i = 0; i < 35; i++)
                {
                    Invoke(player, "FixedUpdate");
                    Physics2D.Simulate(Time.fixedDeltaTime);
                    Assert.That(solid.Distance(capsule).distance, Is.GreaterThan(-.035f));
                    Assert.That(body.position.y, Is.GreaterThan(origin.y - 2f));
                    landed |= (bool)player.GetType().GetProperty("Grounded").GetValue(player);
                }
                Assert.That(landed, Is.True, "Floor should register as grounded");
            }
            finally { UnityEngine.Object.DestroyImmediate(floor); }
        });
    }

    [Test]
    public void AirJumpCanOnlyBeUsedOnceBeforeReset()
    {
        WithPlayer((player, body, capsule, origin) =>
        {
            Set(player, "jumpBuffer", .13f);
            Set(player, "jumpHeld", true);
            Invoke(player, "FixedUpdate");
            Assert.That(body.linearVelocity.y, Is.GreaterThan(10f));
            Assert.That(player.GetType().GetProperty("AirJumpReady").GetValue(player), Is.False);
            int sequence = (int)player.GetType().GetProperty("AirJumpSequence").GetValue(player);
            body.linearVelocity = Vector2.zero;
            Set(player, "jumpBuffer", .13f);
            Invoke(player, "FixedUpdate");
            Assert.That(player.GetType().GetProperty("AirJumpSequence").GetValue(player), Is.EqualTo(sequence));
            Assert.That(body.linearVelocity.y, Is.LessThan(1f));
            Invoke(player, "SetCheckpoint", origin);
            Assert.That(player.GetType().GetProperty("AirJumpReady").GetValue(player), Is.True);
        });
    }

    [Test]
    public void DeathReturnsToRememberedCheckpointAndClearsMovement()
    {
        WithPlayer((player, body, capsule, origin) =>
        {
            Vector2 checkpoint = origin + new Vector2(3f, 2f);
            Invoke(player, "RememberCheckpoint", checkpoint);
            Assert.That(Vector2.Distance(body.position, origin), Is.LessThan(.01f));
            body.linearVelocity = new Vector2(8f, -10f);
            Set(player, "dashTime", .1f);
            Set(player, "airJumpUsed", true);
            Invoke(player, "RespawnAfterDeath");
            Assert.That(Vector2.Distance(body.position, checkpoint), Is.LessThan(.01f));
            Assert.That(body.linearVelocity.sqrMagnitude, Is.LessThan(.001f));
            Assert.That(player.GetType().GetProperty("Dashing").GetValue(player), Is.False);
            Assert.That(player.GetType().GetProperty("AirJumpReady").GetValue(player), Is.True);
        });
    }

    private static void WithPlayer(Action<MonoBehaviour, Rigidbody2D, CapsuleCollider2D, Vector2> test)
    {
        var oldMode = Physics2D.simulationMode;
        GameObject actor = null;
        try
        {
            Physics2D.simulationMode = SimulationMode2D.Script;
            Vector2 origin = new Vector2(5000f, 5000f);
            actor = new GameObject("Test player");
            actor.layer = 2;
            actor.transform.position = origin;
            var body = actor.AddComponent<Rigidbody2D>();
            body.gravityScale = 3;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var capsule = actor.AddComponent<CapsuleCollider2D>();
            capsule.size = new Vector2(.48f, 1.40f);
            capsule.direction = CapsuleDirection2D.Vertical;
            var player = (MonoBehaviour)actor.AddComponent(Type.GetType("Eclipse.EclipsePlayer, Assembly-CSharp", true));
            player.enabled = false;
            Physics2D.SyncTransforms();
            test(player, body, capsule, origin);
        }
        finally
        {
            if (actor) UnityEngine.Object.DestroyImmediate(actor);
            Physics2D.simulationMode = oldMode;
        }
    }

    private static void Set(MonoBehaviour player, string field, object value)
    {
        player.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, value);
    }

    private static void Invoke(MonoBehaviour player, string name, params object[] args)
    {
        player.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(player, args);
    }
}
