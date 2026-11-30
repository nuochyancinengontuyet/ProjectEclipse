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
}
