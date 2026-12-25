using NUnit.Framework;
using UnityEngine;
using static Faith.Tests.GameApi;

namespace Faith.Tests
{
    public class ProgressionTests
    {
        [Test]
        public void CapabilityQueriesRequireAllFlagsAndRejectNone()
        {
            object caps = New("PlayerCapabilities");
            var flight = EnumValue("PlayerCapability", "Flight");
            var both = EnumValue("PlayerCapability", "Flight, Glide");
            Call(caps, "Replace", flight);
            Assert.That(Call<bool>(caps, "Has", flight), Is.True);
            Assert.That(Call<bool>(caps, "Has", both), Is.False);
            Assert.That(Call<bool>(caps, "Has", EnumValue("PlayerCapability", "None")), Is.False);
            Call(caps, "Replace", both);
            Assert.That(Call<bool>(caps, "Has", both), Is.True);
            Call(caps, "Replace", EnumValue("PlayerCapability", "None"));
            Assert.That(Call<bool>(caps, "Has", flight), Is.False);
        }

        [Test]
        public void LifeResetClearsKillsAndRestoresHealth()
        {
            object life = New("RunLifeState");
            Call(life, "SetHealth", 150, 80);
            Assert.That(Get<int>(life, "CurrentHealth"), Is.EqualTo(80));
            Call(life, "SetHealth", -5, 80);
            Assert.That(Get<int>(life, "CurrentHealth"), Is.Zero);
            Call(life, "RegisterKilledEnemy", "enemy-test");
            Call(life, "RegisterKilledEnemy", " ");
            Assert.That(Call<bool>(life, "IsEnemyKilled", "enemy-test"), Is.True);
            Assert.That(Call<bool>(life, "IsEnemyKilled", " "), Is.False);
            Call(life, "Reset", 120);
            Assert.That(Get<int>(life, "CurrentHealth"), Is.EqualTo(120));
            Assert.That(Call<bool>(life, "IsEnemyKilled", "enemy-test"), Is.False);
        }

        [Test]
        public void CheckpointTakesPriorityOverInitialSpawn()
        {
            object state = New("RunProgressionState");
            Call(state, "Reset", 100, "Start");
            Assert.That(Call<string>(state, "StartSceneName", "Fallback"), Is.EqualTo("Start"));
            Assert.That(Call<bool>(state, "TrySetInitialSpawn", "RoomA", Vector3.one), Is.True);
            Assert.That(Call<bool>(state, "TrySetInitialSpawn", "RoomB", Vector3.zero), Is.False);
            var checkpoint = new Vector3(4, 9, 0);
            Assert.That(Call<bool>(state, "TrySetCheckpoint", "RoomB", checkpoint), Is.True);
            Assert.That(Call<string>(state, "CheckpointSceneName", "Fallback"), Is.EqualTo("RoomB"));
            object[] args = { "RoomB", Vector3.zero };
            Assert.That(Call<bool>(state, "TryGetSpawnPosition", args), Is.True);
            Assert.That(args[1], Is.EqualTo(checkpoint));
        }

        [Test]
        public void ProgressionRoundTripPreservesUnlocksAndUniqueButtons()
        {
            object state = New("RunProgressionState");
            Call(state, "Reset", 150, "Start");
            var flight = EnumValue("PlayerAbilityType", "Flight");
            var dash = EnumValue("PlayerAbilityType", "Dash");
            Call(state, "UnlockAbility", flight);
            Assert.That(Call<bool>(state, "ActivateButton", "z"), Is.True);
            Assert.That(Call<bool>(state, "ActivateButton", "a"), Is.True);
            Assert.That(Call<bool>(state, "ActivateButton", "a"), Is.False);
            Assert.That(Call<bool>(state, "ActivateButton", " "), Is.False);
            Call(state, "TrySetCheckpoint", "RoomB", new Vector3(1, 2, 0));
            object data = Call(state, "CreateSaveData", 42);
            Assert.That(Get<System.Collections.Generic.List<string>>(data, "activatedButtonIds"), Is.EqualTo(new[] { "a", "z" }));
            object copy = New("RunProgressionState");
            Call(copy, "Apply", data);
            Assert.That(Get<int>(copy, "MaxHealth"), Is.EqualTo(150));
            Assert.That(Call<bool>(copy, "IsAbilityUnlocked", flight), Is.True);
            Assert.That(Call<bool>(copy, "IsAbilityUnlocked", dash), Is.False);
            Assert.That(Call<bool>(copy, "IsButtonActivated", "a"), Is.True);
            Assert.That(Call<string>(copy, "CheckpointSceneName", "Fallback"), Is.EqualTo("RoomB"));
            Call(copy, "Reset", 100, "Start");
            Assert.That(Call<bool>(copy, "IsAbilityUnlocked", flight), Is.False);
            Assert.That(Call<bool>(copy, "IsButtonActivated", "a"), Is.False);
            Assert.That(Get<bool>(copy, "HasCheckpoint"), Is.False);
        }
    }
}
