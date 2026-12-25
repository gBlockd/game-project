using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static Faith.Tests.GameApi;
using Object = UnityEngine.Object;

namespace Faith.Tests
{
    public class PhysicsTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();
        private Scene localScene;
        private GameObject Make(string name, Vector2 position)
        {
            var go = new GameObject("Regression: " + name);
            objects.Add(go);
            go.transform.position = position;
            return go;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var go in objects) if (go != null) Object.Destroy(go);
            objects.Clear();
            if (localScene.IsValid() && localScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(localScene);
            localScene = default;
            yield return null;
        }

        [Test]
        public void CancelledDashRetainsCooldownDuringKnockbackAndFurtherCancellation()
        {
            var go = Make("Motion", new Vector2(5000, 5000));
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3;
            var host = (MonoBehaviour)Add(go, "PlayerEnergy");
            var motion = New("PlayerMotionOverride", host, rb);
            Call(motion, "BeginDash", Vector2.right, 34f, 0.25f, 16f, 0.5f, (Action<float>)null);
            Assert.That(Get<bool>(motion, "IsDashing"), Is.True);
            Assert.That(rb.linearVelocity.x, Is.EqualTo(34f));
            Call(motion, "BeginKnockback", Vector2.left * 10f, 0.25f, 4f, (Action)null);
            Assert.That(Get<bool>(motion, "IsKnockback"), Is.True);
            Assert.That(Get<bool>(motion, "IsDashOnCooldown"), Is.True);
            float remaining = Get<float>(motion, "RemainingDashCooldown");
            Call(motion, "Cancel");
            Assert.That(Get<bool>(motion, "IsKnockback"), Is.False);
            Assert.That(Get<bool>(motion, "CanDash"), Is.False);
            Assert.That(Get<float>(motion, "RemainingDashCooldown"), Is.EqualTo(remaining));
            Assert.That(rb.gravityScale, Is.EqualTo(3f));
            Assert.That(rb.linearVelocity, Is.EqualTo(Vector2.zero));
            Assert.That(Get<bool>(New("PlayerMotionOverride", host, rb), "CanDash"), Is.True);
        }

        [Test]
        public void FlightRefillsOnlyOnNewGroundContact()
        {
            var rb = Make("Locomotion", new Vector2(5000, 5000)).AddComponent<Rigidbody2D>();
            var locomotion = New("PlayerLocomotion", rb, 5f);
            Call(locomotion, "RestoreFlightTime", 1.5f, 5f);
            Assert.That(Call<bool>(locomotion, "ObserveGround", false, 0.1f, 0.02f, 5f), Is.False);
            Assert.That(Get<float>(locomotion, "CurrentFlightTime"), Is.EqualTo(1.5f));
            Assert.That(Call<bool>(locomotion, "ObserveGround", true, 0.1f, 0.02f, 5f), Is.True);
            Assert.That(Get<float>(locomotion, "CurrentFlightTime"), Is.EqualTo(5f));
            Call(locomotion, "RestoreFlightTime", 2f, 5f);
            Assert.That(Call<bool>(locomotion, "ObserveGround", true, 0.1f, 0.02f, 5f), Is.False);
            Assert.That(Get<float>(locomotion, "CurrentFlightTime"), Is.EqualTo(2f));
        }

        [TestCase("Floor", true)]
        [TestCase("Wall", false)]
        [TestCase("Ceiling", false)]
        [TestCase("Trigger", false)]
        [TestCase("Gap", false)]
        public void GroundProbeRequiresSupportingSolidContact(string surface, bool expected)
        {
            int groundLayer = LayerMask.NameToLayer("Ground");
            Assert.That(groundLayer, Is.GreaterThanOrEqualTo(0));
            localScene = SceneManager.CreateScene("RegressionGround_" + Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.Physics2D));
            var body = Make("Body", Vector2.zero);
            int playerLayer = LayerMask.NameToLayer("Player");
            Assert.That(playerLayer, Is.GreaterThanOrEqualTo(0));
            body.layer = playerLayer;
            SceneManager.MoveGameObjectToScene(body, localScene);
            var rb = body.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            var collider = body.AddComponent<BoxCollider2D>();
            collider.size = Vector2.one;
            var surfaceObject = Make(surface, surface == "Wall" ? new Vector2(0.99f, 0) :
                surface == "Ceiling" ? new Vector2(0, 0.99f) :
                new Vector2(0, surface == "Gap" ? -1.08f : -0.99f));
            SceneManager.MoveGameObjectToScene(surfaceObject, localScene);
            surfaceObject.layer = groundLayer;
            var obstacle = surfaceObject.AddComponent<BoxCollider2D>();
            obstacle.isTrigger = surface == "Trigger";
            obstacle.size = surface == "Wall" ? new Vector2(1, 5) : new Vector2(5, 1);
            Physics2D.SyncTransforms();
            // Local physics scene avoids advancing the game's physics simulation.
            localScene.GetPhysicsScene2D().Simulate(0.02f);
            // A depenetration velocity is not a player takeoff. Test that separately.
            rb.linearVelocity = Vector2.zero;
            LayerMask mask = (LayerMask)(1 << groundLayer);
            var probe = TypeOf("PlayerGroundProbe");
            Assert.That(Call<bool>(probe, "IsGrounded", collider, mask), Is.EqualTo(expected), surface);
            if (expected)
            {
                rb.linearVelocity = Vector2.up * 5f;
                Assert.That(Call<bool>(probe, "IsGrounded", collider, mask), Is.False, "Departing floor");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SweepFindsThinWallBeforeTarget(bool piercing)
        {
            // ProjectileSweep uses global Physics2D queries; place objects far from game geometry.
            var start = new Vector2(5000, 5000);
            var projectile = Make("Projectile", start);
            var circle = projectile.AddComponent<CircleCollider2D>();
            circle.radius = 0.2f;
            circle.isTrigger = true;
            var wall = Make("Wall", start + Vector2.right * 2).AddComponent<BoxCollider2D>();
            wall.size = new Vector2(0.05f, 2);
            var target = Make("Target", start + Vector2.right * 4).AddComponent<BoxCollider2D>();
            target.size = new Vector2(0.25f, 1);
            Physics2D.SyncTransforms();
            var sweep = New("ProjectileSweep", circle);
            var contacts = new List<Collider2D>();
            Func<Collider2D, bool> contact = c =>
            {
                if (c != wall && c != target) return false;
                contacts.Add(c);
                return !piercing;
            };
            Call(sweep, "Move", Vector2.right * 6, contact);
            if (piercing)
            {
                Assert.That(contacts, Is.EqualTo(new Collider2D[] { wall, target }));
                Assert.That(projectile.transform.position.x, Is.EqualTo(start.x + 6).Within(0.01f));
            }
            else
            {
                Assert.That(contacts, Is.EqualTo(new Collider2D[] { wall }));
                Assert.That(projectile.transform.position.x, Is.LessThan(start.x + 2));
            }
        }

        [Test]
        public void EnemyDamageTintOverridesMarkUntilDamageIsCleared()
        {
            var go = Make("Tint", new Vector2(5000, 5000));
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.color = Color.blue;
            var tint = Add(go, "EnemySpriteTint");
            Call(tint, "SetMark", Color.green);
            Assert.That(renderer.color, Is.EqualTo(Color.green));
            Call(tint, "SetDamage", Color.red);
            Assert.That(renderer.color, Is.EqualTo(Color.red));
            Call(tint, "SetMark", (object)null);
            Assert.That(renderer.color, Is.EqualTo(Color.red));
            Call(tint, "SetMark", Color.green);
            Call(tint, "SetDamage", (object)null);
            Assert.That(renderer.color, Is.EqualTo(Color.green));
            Call(tint, "SetMark", (object)null);
            Assert.That(renderer.color, Is.EqualTo(Color.blue));
        }

        [TestCase(15)]
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        [TestCase(144)]
        public void RangedMeleeDistanceIsFrameRateIndependent(
            int frameRate)
        {
            Vector2 start = Vector2.zero;

            var projectile = Make(
                "Ranged Melee Projectile",
                start
            );

            var collider =
                projectile.AddComponent<CircleCollider2D>();

            collider.isTrigger = true;
            collider.radius = 0.1f;

            var movement = Add(
                projectile,
                "RangedMeleeProjectile"
            );

            Call(
                movement,
                "Initialize",
                Vector2.right,
                22f,
                80f,
                0.5f
            );

            float deltaTime = 1f / frameRate;

            int steps = Mathf.CeilToInt(
                0.4f * frameRate
            );

            for (int i = 0; i < steps; i++)
            {
                Call(movement, "Advance", deltaTime);
            }

            Assert.That(
                projectile.transform.position.x,
                Is.EqualTo(3.025f).Within(0.001f)
            );
        }

        [Test]
        public void RangedMeleeCannotTravelBeyondLifetime()
        {
            var projectile = Make(
                "Short Lived Projectile",
                Vector2.zero
            );

            var collider =
                projectile.AddComponent<CircleCollider2D>();

            collider.isTrigger = true;

            var movement = Add(
                projectile,
                "RangedMeleeProjectile"
            );

            Call(
                movement,
                "Initialize",
                Vector2.right,
                10f,
                0f,
                0.1f
            );

            Call(movement, "Advance", 0.25f);

            Assert.That(
                projectile.transform.position.x,
                Is.EqualTo(1f).Within(0.001f)
            );
        }

        [TestCase(16f, 16f)]
        [TestCase(0f, 0f)]
        [TestCase(-4f, -12f)]
        public void LeavingGlidePreservesNonFallingMomentum(
            float exitVelocity,
            float expectedVelocity)
        {
            var go = Make(
                "Glide Exit",
                new Vector2(5000, 5000)
            );

            var rb = go.AddComponent<Rigidbody2D>();

            var locomotion = New(
                "PlayerLocomotion",
                rb,
                0f
            );

            var settings = New(
                "PlayerLocomotion+Settings"
            );

            Set(settings, "MaxFallSpeed", -12f);
            Set(settings, "GlideFallSpeedMultiplier", 0.5f);
            Set(settings, "GlideGravityMultiplier", 0.5f);

            rb.linearVelocity = new Vector2(0f, -6f);

            // Establish an active glide.
            Call(
                locomotion,
                "Step",
                settings,
                0f,
                false,
                true,
                false,
                true,
                true,
                0.02f
            );

            Assert.That(
                Get<bool>(locomotion, "wasGliding"),
                Is.True
            );

            // Simulate velocity supplied by a completed dash.
            rb.linearVelocity = new Vector2(
                0f,
                exitVelocity
            );

            Call(
                locomotion,
                "Step",
                settings,
                0f,
                false,
                false,
                false,
                true,
                true,
                0.02f
            );

            Assert.That(
                rb.linearVelocity.y,
                Is.EqualTo(expectedVelocity)
                    .Within(0.001f)
            );
        }

        [Test]
        public void JumpCanOnlyBeCutOnce()
        {
            var go = Make(
                "Jump Cut",
                new Vector2(5000, 5000)
            );

            var rb = go.AddComponent<Rigidbody2D>();

            var locomotion = New(
                "PlayerLocomotion",
                rb,
                5f
            );

            var settings = New(
                "PlayerLocomotion+Settings"
            );

            Set(settings, "JumpSpeed", 17f);
            Set(settings, "MaxFallSpeed", -12f);

            Call(
                locomotion,
                "ObserveGround",
                true,
                0.1f,
                0.02f,
                5f
            );

            Call(
                locomotion,
                "Step",
                settings,
                0f,
                true,
                false,
                false,
                false,
                false,
                0.02f
            );

            Assert.That(
                rb.linearVelocity.y,
                Is.EqualTo(17f)
            );

            Call(locomotion, "CutJump", 0.5f);

            Assert.That(
                rb.linearVelocity.y,
                Is.EqualTo(8.5f)
            );

            Call(locomotion, "CutJump", 0.5f);

            Assert.That(
                rb.linearVelocity.y,
                Is.EqualTo(8.5f)
            );
        }

        [Test]
        public void ProjectileSweepIgnoresExcludedLayers()
        {
            int playerLayer =
                LayerMask.NameToLayer("Player");

            Assert.That(playerLayer, Is.GreaterThanOrEqualTo(0));

            Vector2 start = new Vector2(5000, 5000);

            var projectile = Make("Projectile", start);

            var circle =
                projectile.AddComponent<CircleCollider2D>();

            circle.radius = 0.2f;
            circle.isTrigger = true;

            var ignored = Make(
                "Ignored",
                start + Vector2.right * 2f
            );

            var ignoredCollider =
                ignored.AddComponent<BoxCollider2D>();

            var target = Make(
                "Target",
                start + Vector2.right * 4f
            );

            target.layer = playerLayer;

            var targetCollider =
                target.AddComponent<BoxCollider2D>();

            Physics2D.SyncTransforms();

            var sweep = New(
                "ProjectileSweep",
                circle,
                1 << playerLayer
            );

            var contacts = new List<Collider2D>();

            Func<Collider2D, bool> contact = collider =>
            {
                contacts.Add(collider);
                return false;
            };

            Call(
                sweep,
                "Move",
                Vector2.right * 6f,
                contact
            );

            Assert.That(
                contacts.Contains(ignoredCollider),
                Is.False
            );

            Assert.That(
                contacts.Contains(targetCollider),
                Is.True
            );
        }
    }
}
