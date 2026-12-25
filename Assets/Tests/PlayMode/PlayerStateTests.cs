using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static Faith.Tests.GameApi;
using Object = UnityEngine.Object;

namespace Faith.Tests
{
    public class PlayerStateTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();
        private Component manager;
        private object caps, originalCaps, originalProgression;
        private int originalHealth, originalMax;
        private bool touched;

        private GameObject Make(string name)
        {
            var go = new GameObject("Regression: " + name);
            objects.Add(go);
            go.transform.position = new Vector3(5000, 5000, 0);
            return go;
        }

        [SetUp]
        public void SetUp()
        {
            touched = false;
            // The normal bootstrap supplies a manager even in the Test Runner's empty scene.
            // Never run a state-mutating test over a loaded gameplay scene or active save.
            Assert.That(Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include)
                .Any(c => c != null && c.GetType() == TypeOf("PlayerHealth")), Is.False,
                "Run PlayMode tests through Test Runner, not during a gameplay session.");
            manager = Get<Component>(TypeOf("GameStateManager"), "Instance");
            if (manager == null) manager = Add(Make("GameManager"), "GameStateManager");
            Assert.That(Get<bool>(manager, "HasActiveSaveSlot"), Is.False, "Refusing to modify an active save.");
            caps = Get<object>(manager, "Capabilities");
            originalCaps = Get<object>(caps, "Current");
            originalHealth = Get<int>(manager, "currentHealth");
            originalMax = Get<int>(manager, "maxHealth");
            originalProgression = Call(Get<object>(manager, "progression"), "CreateSaveData", -1);
            touched = true;
            Call(manager, "SetHealth", 60, 100);
            SetCapabilities("Flight, Glide, Dive, Dash, Energy, EnergyDash, Healing, Berserk, Projectile, ProjectileMark, MarkCombo, MarkCooldownRefresh, MarkEnergyBonus");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var go in objects) if (go != null) Object.Destroy(go);
            objects.Clear();
            yield return null;
            if (touched && manager != null)
            {
                Call(Get<object>(manager, "progression"), "Apply", originalProgression);
                Call(caps, "Replace", originalCaps);
                Call(manager, "SetHealth", originalHealth, originalMax);
            }
            touched = false;
        }

        private void SetCapabilities(string value) => Call(caps, "Replace", EnumValue("PlayerCapability", value));

        private GameObject Player()
        {
            var go = Make("Player");
            go.SetActive(false);
            go.AddComponent<Rigidbody2D>().gravityScale = 0;
            go.AddComponent<BoxCollider2D>();
            go.AddComponent<SpriteRenderer>();
            Add(go, "PlayerHealth");
            Add(go, "PlayerEnergy");
            Add(go, "PlayerControlLock");
            Add(go, "PlayerCombat");
            Add(go, "PlayerSpriteTint");
            Add(go, "PlayerMovement");
            Add(go, "PlayerHealingAbility");
            Add(go, "PlayerBerserkAbility");
            go.SetActive(true);
            return go;
        }

        private static Component Part(GameObject go, string name) => go.GetComponent(TypeOf(name));

        [Test]
        public void EnergyClampsAndRespectsIndependentBlockers()
        {
            var energy = Part(Player(), "PlayerEnergy");
            Assert.That(Get<int>(energy, "CurrentEnergy"), Is.Zero);
            Call(energy, "AddEnergy", int.MaxValue);
            Assert.That(Get<int>(energy, "CurrentEnergy"), Is.EqualTo(100));
            Assert.That(Call<bool>(energy, "TryConsumeEnergy", 101), Is.False);
            Assert.That(Call<bool>(energy, "TryConsumeEnergy", 60), Is.True);
            var a = new object(); var b = new object();
            Call(energy, "SetGainBlocked", a, true);
            Call(energy, "SetGainBlocked", b, true);
            Call(energy, "SetGainBlocked", a, false);
            Call(energy, "AddEnergy", 20);
            Assert.That(Get<int>(energy, "CurrentEnergy"), Is.EqualTo(40));
            Call(energy, "SetGainBlocked", b, false);
            Call(energy, "AddEnergy", 20);
            Assert.That(Get<int>(energy, "CurrentEnergy"), Is.EqualTo(60));
            SetCapabilities("None");
            SetCapabilities("Energy");
            Assert.That(Get<int>(energy, "CurrentEnergy"), Is.Zero);
        }

        [Test]
        public void RangedMeleeRequiresEnergyFundedBerserk()
        {
            var player = Player();
            var energy = Part(player, "PlayerEnergy");
            var berserk = Part(player, "PlayerBerserkAbility");
            var combat = Part(player, "PlayerCombat");

            Assert.That(
                Get<bool>(combat, "IsRangedMeleeForced"),
                Is.False
            );

            // Berserk cannot start without sufficient energy.
            Assert.That(
                Call<bool>(berserk, "TryStartBerserk"),
                Is.False
            );

            Assert.That(
                Get<bool>(combat, "IsRangedMeleeForced"),
                Is.False
            );

            // Supply exactly one charge.
            Call(energy, "AddEnergy",
                Get<int>(energy, "EnergyPerCharge"));

            Assert.That(
                Call<bool>(berserk, "TryStartBerserk"),
                Is.True
            );

            Assert.That(Get<int>(energy, "CurrentEnergy"), Is.Zero);
            Assert.That(Get<bool>(berserk, "IsActive"), Is.True);
            Assert.That(
                Get<bool>(combat, "IsRangedMeleeForced"),
                Is.True
            );

            Assert.That(Get<bool>(combat, "CanUseProjectile"), Is.False);
            Assert.That(Get<bool>(energy, "CanGainEnergy"), Is.False);

            // Ending berserk restores ordinary combat.
            Call(berserk, "CancelBerserk");

            Assert.That(Get<bool>(berserk, "IsActive"), Is.False);
            Assert.That(
                Get<bool>(combat, "IsRangedMeleeForced"),
                Is.False
            );

            Assert.That(Get<bool>(combat, "CanUseProjectile"), Is.True);
            Assert.That(Get<bool>(energy, "CanGainEnergy"), Is.True);
        }

        [Test]
        public void RejectedHitsDoNotRewardOrMarkAndComboConsumesMarkOnce()
        {
            var player = Player();
            var combat = Part(player, "PlayerCombat");
            var energy = Part(player, "PlayerEnergy");
            var enemy = Make("Enemy");
            enemy.SetActive(false);
            enemy.AddComponent<SpriteRenderer>();
            var hp = Add(enemy, "EnemyHealth");
            Add(enemy, "EnemySpriteTint");
            var mark = Add(enemy, "EnemyMark");
            enemy.SetActive(true);
            var projectile = EnumValue("PlayerHitKind", "Projectile");
            var melee = EnumValue("PlayerHitKind", "Melee");
            Call(hp, "SetInvulnerable", true);
            Assert.That(Call<bool>(combat, "TryResolveHit", hp, projectile, 5, 0, 2f), Is.False);
            Assert.That(Get<int>(energy, "CurrentEnergy"), Is.Zero);
            Assert.That(Get<bool>(mark, "IsMarked"), Is.False);
            Assert.That(Get<int>(hp, "CurrentHealth"), Is.EqualTo(50));
            Call(hp, "SetInvulnerable", false);
            Assert.That(Call<bool>(combat, "TryResolveHit", hp, projectile, 5, 0, 2f), Is.True);
            Assert.That(Get<bool>(mark, "IsMarked"), Is.True);
            Assert.That(Get<int>(energy, "CurrentEnergy"), Is.EqualTo(3));
            int comboCount = 0;
            Action onCombo = () => comboCount++;
            combat.GetType().GetEvent("MarkedComboResolved").AddEventHandler(combat, onCombo);
            Assert.That(Call<bool>(combat, "TryResolveHit", hp, melee, 10, 10, 0f), Is.True);
            Assert.That(Get<int>(hp, "CurrentHealth"), Is.EqualTo(25));
            Assert.That(Get<bool>(mark, "IsMarked"), Is.False);
            Assert.That(Get<int>(energy, "CurrentEnergy"), Is.EqualTo(11));
            Assert.That(Call<bool>(combat, "TryResolveHit", hp, melee, 10, 10, 0f), Is.True);
            Assert.That(Get<int>(hp, "CurrentHealth"), Is.EqualTo(15));
            Assert.That(Get<int>(energy, "CurrentEnergy"), Is.EqualTo(16));
            Assert.That(comboCount, Is.EqualTo(1));
        }

        [Test]
        public void OneHitboxCannotRewardTheSameEnemyTwiceButCanRetryRejectedHit()
        {
            var player = Player();
            var combat = Part(player, "PlayerCombat");
            var energy = Part(player, "PlayerEnergy");
            var enemy = Make("Hitbox Target");
            enemy.transform.position += Vector3.right * 10;
            var collider = enemy.AddComponent<BoxCollider2D>();
            var hp = Add(enemy, "EnemyHealth");
            var hitboxObject = Make("Hitbox");
            hitboxObject.transform.position += Vector3.right * 20;
            hitboxObject.AddComponent<BoxCollider2D>().isTrigger = true;
            var hitbox = Add(hitboxObject, "AttackHitbox");
            Call(hitbox, "ConfigureOwner", combat);
            Call(hp, "SetInvulnerable", true);
            Call(hitbox, "ReportSweptContact", collider);
            Assert.That(Get<int>(hp, "CurrentHealth"), Is.EqualTo(50));
            Assert.That(Get<int>(energy, "CurrentEnergy"), Is.Zero);
            Call(hp, "SetInvulnerable", false);
            Call(hitbox, "ReportSweptContact", collider);
            Call(hitbox, "ReportSweptContact", collider);
            Assert.That(Get<int>(hp, "CurrentHealth"), Is.EqualTo(40));
            Assert.That(Get<int>(energy, "CurrentEnergy"), Is.EqualTo(5));
            hitboxObject.SetActive(false);
            hitboxObject.SetActive(true);
            Call(hitbox, "ReportSweptContact", collider);
            Assert.That(Get<int>(hp, "CurrentHealth"), Is.EqualTo(30));
            Assert.That(Get<int>(energy, "CurrentEnergy"), Is.EqualTo(10));
        }

        [Test]
        public void EncounterOnlyOpensDoorAfterEveryRequiredEnemyDies()
        {
            var first = Add(Make("First Enemy"), "EnemyHealth");
            var second = Add(Make("Second Enemy"), "EnemyHealth");
            var door = Add(Make("Encounter Door"), "EncounterDoor");
            var open = door.transform.position;
            Set(door, "slideDuration", 0f);
            var encounterObject = Make("Encounter");
            encounterObject.SetActive(false);
            var encounter = Add(encounterObject, "EncounterController");
            var enemies = Array.CreateInstance(TypeOf("EnemyHealth"), 2);
            enemies.SetValue(first, 0); enemies.SetValue(second, 1);
            var doors = Array.CreateInstance(TypeOf("EncounterDoor"), 1);
            doors.SetValue(door, 0);
            Set(encounter, "enemies", enemies);
            Set(encounter, "doors", doors);
            encounterObject.SetActive(true);
            Call(encounter, "BeginEncounter");
            Assert.That(Get<bool>(encounter, "HasStarted"), Is.True);
            Assert.That(door.transform.position, Is.EqualTo(open + Vector3.down * Get<float>(door, "slideDistance")));
            Assert.That(Call<bool>(first, "TryTakeDamage", 50), Is.True);
            Assert.That(Call<bool>(first, "TryTakeDamage", 1), Is.False);
            Assert.That(Get<int>(encounter, "RemainingEnemyCount"), Is.EqualTo(1));
            Assert.That(Get<bool>(encounter, "IsComplete"), Is.False);
            Assert.That(door.transform.position, Is.Not.EqualTo(open));
            Assert.That(Call<bool>(second, "TryTakeDamage", 50), Is.True);
            Assert.That(Get<bool>(encounter, "IsComplete"), Is.True);
            Assert.That(door.transform.position, Is.EqualTo(open));
        }

        [Test]
        public void CapabilityRevocationCancelsActiveEffectsAndRestrictions()
        {
            var player = Player();
            var energy = Part(player, "PlayerEnergy");
            var healing = Part(player, "PlayerHealingAbility");
            var berserk = Part(player, "PlayerBerserkAbility");
            var combat = Part(player, "PlayerCombat");
            Set(energy, "maxCharges", 3);
            Call(energy, "AddEnergy", 250);
            Assert.That(Call<bool>(healing, "TryStartHealing"), Is.True);
            Assert.That(Call<bool>(berserk, "TryStartBerserk"), Is.True);
            Assert.That(Get<bool>(combat, "IsRangedMeleeForced"), Is.True);
            Assert.That(Get<bool>(combat, "CanUseProjectile"), Is.False);
            Assert.That(Get<bool>(energy, "CanGainEnergy"), Is.False);
            SetCapabilities("Energy, Projectile");
            Assert.That(Get<bool>(healing, "IsHealing"), Is.False);
            Assert.That(Get<bool>(berserk, "IsActive"), Is.False);
            Assert.That(Get<bool>(combat, "IsRangedMeleeForced"), Is.False);
            Assert.That(Get<bool>(combat, "CanUseProjectile"), Is.True);
            Assert.That(Get<bool>(energy, "CanGainEnergy"), Is.True);
            Assert.That(Get<int>(energy, "CurrentEnergy"), Is.EqualTo(50));
        }

        [UnityTest]
        public IEnumerator RoomSnapshotRestoresSpentResourcesAndEffectsWithoutPayingAgain()
        {
            var old = Player();
            var hp = Part(old, "PlayerHealth");
            var energy = Part(old, "PlayerEnergy");
            var healing = Part(old, "PlayerHealingAbility");
            var berserk = Part(old, "PlayerBerserkAbility");
            var movement = Part(old, "PlayerMovement");
            Set(energy, "maxCharges", 3);
            Call(energy, "AddEnergy", 260);
            Call(movement, "RestoreRoomResources", 1.75f, 1);
            Assert.That(Call<bool>(healing, "TryStartHealing"), Is.True);
            Assert.That(Call<bool>(berserk, "TryStartBerserk"), Is.True);
            var control = Part(old, "PlayerControlLock");
            var transition = EnumValue("PlayerControlLock+Reason", "SceneTransition");
            Call(control, "Acquire", transition);
            object healingState = Call(healing, "CaptureRoomState");
            float berserkTime = Call<float>(berserk, "CaptureRoomState");
            int health = Get<int>(hp, "CurrentHealth");
            int remaining = Get<int>(energy, "CurrentEnergy");
            yield return null;
            Assert.That(Call<float>(berserk, "CaptureRoomState"), Is.EqualTo(berserkTime));
            Assert.That(Get<double>(Call(healing, "CaptureRoomState"), "RemainingTime"), Is.EqualTo(Get<double>(healingState, "RemainingTime")));
            var snapshot = Call(TypeOf("PlayerRoomState"), "Capture", hp);
            Assert.That(snapshot, Is.Not.Null);
            Object.Destroy(old);
            yield return null;
            Assert.That(old == null, Is.True);
            var incoming = Player();
            var incomingHp = Part(incoming, "PlayerHealth");
            var incomingEnergy = Part(incoming, "PlayerEnergy");
            var incomingHealing = Part(incoming, "PlayerHealingAbility");
            var incomingBerserk = Part(incoming, "PlayerBerserkAbility");
            var incomingCombat = Part(incoming, "PlayerCombat");
            var incomingMovement = Part(incoming, "PlayerMovement");
            Set(incomingEnergy, "maxCharges", 3);
            Call(snapshot, "Restore", incomingHp);
            Assert.That(Get<int>(incomingHp, "CurrentHealth"), Is.EqualTo(health));
            Assert.That(Get<int>(incomingEnergy, "CurrentEnergy"), Is.EqualTo(remaining));
            Assert.That(Get<float>(incomingMovement, "CurrentFlightTime"), Is.EqualTo(1.75f));
            Assert.That(Get<int>(incomingMovement, "CurrentDashCharges"), Is.EqualTo(1));
            Assert.That(Get<bool>(incomingHealing, "IsHealing"), Is.True);
            Assert.That(Get<bool>(incomingBerserk, "IsActive"), Is.True);
            Assert.That(Call<float>(incomingBerserk, "CaptureRoomState"), Is.EqualTo(berserkTime));
            var restored = Call(incomingHealing, "CaptureRoomState");
            Assert.That(Get<double>(restored, "RemainingTime"), Is.EqualTo(Get<double>(healingState, "RemainingTime")));
            Assert.That(Get<double>(restored, "TimeUntilTick"), Is.EqualTo(Get<double>(healingState, "TimeUntilTick")));
            Assert.That(Get<bool>(incomingEnergy, "CanGainEnergy"), Is.False);
            Assert.That(
                Get<bool>(incomingCombat, "IsRangedMeleeForced"),
                Is.True
            );

            Assert.That(
                Get<bool>(incomingCombat, "CanUseProjectile"),
                Is.False
            );
        }

        [Test]
        public void CheckpointRestoresHealthWithoutRefillingEnergy()
        {
            var player = Player();
            var energy = Part(player, "PlayerEnergy");
            var health = Part(player, "PlayerHealth");
            Call(energy, "AddEnergy", 37);
            var checkpoint = Add(Make("Checkpoint"), "Checkpoint");
            Call(checkpoint, "Activate", health);
            Assert.That(Get<int>(health, "CurrentHealth"), Is.EqualTo(Get<int>(health, "MaxHealth")));
            Assert.That(Get<int>(energy, "CurrentEnergy"), Is.EqualTo(37));
        }

        [Test]
        public void FreshPlayerStartsWithEmptyEnergyFullMovementResourcesAndNoEffects()
        {
            var player = Player();
            var movement = Part(player, "PlayerMovement");
            Assert.That(Get<int>(Part(player, "PlayerEnergy"), "CurrentEnergy"), Is.Zero);
            Assert.That(Get<float>(movement, "CurrentFlightTime"), Is.EqualTo(Get<float>(movement, "MaxFlightTime")));
            Assert.That(Get<int>(movement, "CurrentDashCharges"), Is.EqualTo(Get<int>(movement, "MaxDashCharges")));
            Assert.That(Get<bool>(Part(player, "PlayerHealingAbility"), "IsHealing"), Is.False);
            Assert.That(Get<bool>(Part(player, "PlayerBerserkAbility"), "IsActive"), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DeadEnemiesCannotDealContactDamage(
            bool damageOnChild)
        {
            var player = Player();
            var playerHealth = Part(player, "PlayerHealth");

            var enemy = Make("Contact Enemy");
            var enemyHealth = Add(enemy, "EnemyHealth");

            GameObject damageObject = enemy;

            if (damageOnChild)
            {
                damageObject = Make("Contact Hitbox");

                damageObject.transform.SetParent(
                    enemy.transform,
                    false
                );
            }

            var contactDamage = Add(
                damageObject,
                "EnemyContactDamage"
            );

            int originalHealth =
                Get<int>(playerHealth, "CurrentHealth");

            Assert.That(
                Call<bool>(
                    enemyHealth,
                    "TryTakeDamage",
                    int.MaxValue
                ),
                Is.True
            );

            Assert.That(
                Get<bool>(enemyHealth, "IsDead"),
                Is.True
            );

            Call(
                contactDamage,
                "TryDamagePlayer",
                playerHealth
            );

            Assert.That(
                Get<int>(playerHealth, "CurrentHealth"),
                Is.EqualTo(originalHealth)
            );
        }

        [Test]
        public void NestedControlLocksDoNotReleaseEachOther()
        {
            var player = Player();
            var control = Part(player, "PlayerControlLock");
            var movement = (Behaviour)Part(player, "PlayerMovement");
            var rb = player.GetComponent<Rigidbody2D>();
            var pause = EnumValue("PlayerControlLock+Reason", "Pause");
            var hazard = EnumValue("PlayerControlLock+Reason", "HazardRecovery");
            Call(control, "Acquire", pause);
            Assert.That(Get<bool>(control, "IsInputLocked"), Is.True);
            Assert.That(rb.simulated, Is.True);
            Call(control, "Acquire", hazard);
            Assert.That(movement.enabled, Is.False);
            Assert.That(rb.simulated, Is.False);
            Call(control, "Release", pause);
            Assert.That(Get<bool>(control, "IsInputLocked"), Is.True);
            Assert.That(rb.simulated, Is.False);
            Call(control, "Release", hazard);
            Assert.That(Get<bool>(control, "IsInputLocked"), Is.False);
            Assert.That(rb.simulated, Is.True);
            Assert.That(movement.enabled, Is.True);
        }

        [Test]
        public void ProjectileIgnoresDefeatedEnemyAndHitsNextTarget()
        {
            var player = Player();
            var combat = Part(player, "PlayerCombat");

            var first = Make("Defeated Enemy");
            var firstCollider =
                first.AddComponent<BoxCollider2D>();

            var firstHealth = Add(first, "EnemyHealth");

            var second = Make("Living Enemy");
            var secondCollider =
                second.AddComponent<BoxCollider2D>();

            var secondHealth = Add(second, "EnemyHealth");

            var projectile = Make("Player Projectile");

            projectile.AddComponent<CircleCollider2D>()
                .isTrigger = true;

            var movement = Add(projectile, "Projectile");

            Set(movement, "damage", 10);

            Call(
                movement,
                "Initialize",
                Vector2.right,
                combat
            );

            Assert.That(
                Call<bool>(
                    firstHealth,
                    "TryTakeDamage",
                    int.MaxValue
                ),
                Is.True
            );

            Assert.That(
                Get<bool>(firstHealth, "IsDead"),
                Is.True
            );

            // A defeated enemy must not consume the projectile.
            Assert.That(
                Call<bool>(movement, "TryContact", firstCollider),
                Is.False
            );

            // The next living enemy should receive the hit.
            Assert.That(
                Call<bool>(movement, "TryContact", secondCollider),
                Is.True
            );

            Assert.That(
                Get<int>(secondHealth, "CurrentHealth"),
                Is.EqualTo(40)
            );
        }

        [TestCase(false, 17f)]
        [TestCase(true, 8.5f)]
        public void EarlyJumpReleaseRespectsJumpCut(
            bool releaseBeforePhysics,
            float expectedSpeed)
        {
            var player = Player();

            var movement =
                Part(player, "PlayerMovement");

            var rb = player.GetComponent<Rigidbody2D>();

            var locomotion =
                Get<object>(movement, "locomotion");

            Set(movement, "jumpSpeed", 17f);
            Set(movement, "jumpCutMultiplier", 0.5f);
            Set(movement, "coyoteTimeDuration", 0.1f);

            // Establish a valid jump opportunity.
            Call(
                locomotion,
                "ObserveGround",
                true,
                0.1f,
                0.02f,
                5f
            );

            Set(movement, "jumpPressed", true);

            if (releaseBeforePhysics)
            {
                Call(movement, "HandleJumpRelease");
            }

            Call(movement, "FixedUpdate");

            Assert.That(
                rb.linearVelocity.y,
                Is.EqualTo(expectedSpeed).Within(0.001f)
            );

            Assert.That(
                Get<bool>(movement, "jumpPressed"),
                Is.False
            );

            Assert.That(
                Get<bool>(movement, "jumpReleasePending"),
                Is.False
            );

            Assert.That(
                Get<bool>(locomotion, "canCutJump"),
                Is.EqualTo(!releaseBeforePhysics)
            );
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InterruptedHazardRecoveryReleasesControlLock(
            bool disableEntirePlayer)
        {
            var player = Player();

            var recovery = Add(
                player,
                "PlayerHazardRecovery"
            );

            var control = Part(
                player,
                "PlayerControlLock"
            );

            var rb = player.GetComponent<Rigidbody2D>();

            var hazard = EnumValue(
                "PlayerControlLock+Reason",
                "HazardRecovery"
            );

            Set(recovery, "recoveryPauseDuration", 5f);

            Call(recovery, "HandleHazardHit", 10);

            Assert.That(
                Get<bool>(recovery, "IsRecovering"),
                Is.True
            );

            Assert.That(
                Call<bool>(control, "HasLock", hazard),
                Is.True
            );

            Assert.That(rb.simulated, Is.False);

            if (disableEntirePlayer)
            {
                player.SetActive(false);
                player.SetActive(true);
            }
            else
            {
                ((Behaviour)recovery).enabled = false;
            }

            Assert.That(
                Get<bool>(recovery, "IsRecovering"),
                Is.False
            );

            Assert.That(
                Call<bool>(control, "HasLock", hazard),
                Is.False
            );

            Assert.That(
                Get<bool>(control, "IsFrozen"),
                Is.False
            );

            Assert.That(rb.simulated, Is.True);
        }

        [UnityTest]
        public IEnumerator InvincibilityExpiresAfterPlayerReactivation()
        {
            var player = Player();

            var health = Part(
                player,
                "PlayerHealth"
            );

            Set(health, "invincibilityDuration", 0.1f);

            int originalHealth =
                Get<int>(health, "CurrentHealth");

            Call(health, "TakeDamage", 10);

            Assert.That(
                Get<int>(health, "CurrentHealth"),
                Is.EqualTo(originalHealth - 10)
            );

            Assert.That(
                Get<bool>(health, "IsInvincible"),
                Is.True
            );

            // Interrupt the original damage response.
            player.SetActive(false);
            player.SetActive(true);

            // Reactivation must not grant an early damage window.
            Call(health, "TakeDamage", 10);

            Assert.That(
                Get<int>(health, "CurrentHealth"),
                Is.EqualTo(originalHealth - 10)
            );

            yield return new WaitForSeconds(0.15f);

            Assert.That(
                Get<bool>(health, "IsInvincible"),
                Is.False
            );

            Call(health, "TakeDamage", 10);

            Assert.That(
                Get<int>(health, "CurrentHealth"),
                Is.EqualTo(originalHealth - 20)
            );
        }

        [UnityTest]
        public IEnumerator AttackCooldownsSurvivePlayerReactivation()
        {
            var player = Player();

            var melee = Add(player, "PlayerAttack");

            var projectile = Add(
                player,
                "PlayerProjectileAttack"
            );

            Set(melee, "attackDuration", 0.05f);
            Set(melee, "attackCooldown", 0.05f);
            Set(projectile, "projectileCooldown", 0.1f);

            Call(melee, "BeginMeleeTiming");
            Call(projectile, "StartProjectileCooldown");

            Set(
                melee,
                "rangedMeleeReadyTime",
                Time.timeAsDouble + 0.1d
            );

            Assert.That(
                Get<bool>(melee, "CanAttack"),
                Is.False
            );

            Assert.That(
                Get<bool>(melee, "CanRangedMelee"),
                Is.False
            );

            Assert.That(
                Get<bool>(projectile, "CanFireProjectile"),
                Is.False
            );

            player.SetActive(false);
            player.SetActive(true);

            Assert.That(
                Get<bool>(melee, "hitboxActive"),
                Is.False
            );

            Assert.That(
                Get<bool>(melee, "CanAttack"),
                Is.False
            );

            Assert.That(
                Get<bool>(projectile, "CanFireProjectile"),
                Is.False
            );

            yield return new WaitForSeconds(0.15f);

            Assert.That(
                Get<bool>(melee, "CanAttack"),
                Is.True
            );

            Assert.That(
                Get<bool>(melee, "CanRangedMelee"),
                Is.True
            );

            Assert.That(
                Get<bool>(projectile, "CanFireProjectile"),
                Is.True
            );
        }

        [TestCase(0)]
        [TestCase(-10)]
        [TestCase(int.MinValue)]
        public void InvalidDamageDoesNotAffectPlayer(int amount)
        {
            var player = Player();
            var health = Part(player, "PlayerHealth");

            int originalHealth =
                Get<int>(health, "CurrentHealth");

            Call(health, "TakeDamage", amount);

            Assert.That(
                Get<int>(health, "CurrentHealth"),
                Is.EqualTo(originalHealth)
            );

            Assert.That(
                Get<bool>(health, "IsInvincible"),
                Is.False
            );

            Assert.That(
                Get<bool>(health, "IsDead"),
                Is.False
            );
        }

        [Test]
        public void PlayerHealingRejectsInvalidAmountsAndClampsOverflow()
        {
            var player = Player();
            var health = Part(player, "PlayerHealth");

            int originalHealth =
                Get<int>(health, "CurrentHealth");

            int maximum =
                Get<int>(health, "MaxHealth");

            Call(health, "Heal", -1000);

            Assert.That(
                Get<int>(health, "CurrentHealth"),
                Is.EqualTo(originalHealth)
            );

            Call(health, "Heal", int.MaxValue);

            Assert.That(
                Get<int>(health, "CurrentHealth"),
                Is.EqualTo(maximum)
            );

            Assert.That(
                Get<int>(manager, "currentHealth"),
                Is.EqualTo(maximum)
            );
        }

        [Test]
        public void EnemyHealingRejectsInvalidAmountsAndClampsOverflow()
        {
            var enemy = Make("Healing Enemy");
            var health = Add(enemy, "EnemyHealth");

            Call(health, "TryTakeDamage", 10);

            int originalHealth =
                Get<int>(health, "CurrentHealth");

            int maximum =
                Get<int>(health, "MaxHealth");

            Call(health, "Heal", -1000);

            Assert.That(
                Get<int>(health, "CurrentHealth"),
                Is.EqualTo(originalHealth)
            );

            Call(health, "Heal", int.MaxValue);

            Assert.That(
                Get<int>(health, "CurrentHealth"),
                Is.EqualTo(maximum)
            );
        }
    }
}
