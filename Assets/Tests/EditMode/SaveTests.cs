using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static Faith.Tests.GameApi;

namespace Faith.Tests
{
    public class SaveTests
    {
        private Type api;
        private int slot;
        private string path;
        private bool ownsSlot;

        [SetUp]
        public void SetUp()
        {
            api = TypeOf("SaveSystem");
            ownsSlot = false;
            for (int i = 0; i < 30; i++)
            {
                slot = 1000000 + (BitConverter.ToInt32(Guid.NewGuid().ToByteArray(), 0) & 0x3fffffff);
                path = Call<string>(api, "GetSaveFilePath", slot);
                if (!Call<bool>(api, "SaveSlotExists", slot)) return;
            }
            Assert.Fail("Could not find a free regression test save slot.");
        }

        [TearDown]
        public void TearDown()
        {
            if (ownsSlot) Assert.That(Call<bool>(api, "TryDeleteSlot", slot), Is.True);
        }

        private object CreateSlot()
        {
            object[] args = { slot, "RegressionRoom", 120, null };
            Assert.That(Call<bool>(api, "TryCreateNewSlot", args), Is.True);
            ownsSlot = true;
            return args[3];
        }

        private string Load(out object data)
        {
            object[] args = { slot, null };
            string result = Call(api, "TryLoadSlot", args).ToString();
            data = args[1];
            return result;
        }

        [Test]
        public void MissingSlotIsNotAnInvalidSave()
        {
            Assert.That(Load(out var data), Is.EqualTo("Missing"));
            Assert.That(data, Is.Null);
        }

        [Test]
        public void SaveAndReloadPreservesProgressionAndCreatesBackup()
        {
            object data = CreateSlot();
            string original = File.ReadAllText(path);
            Set(data, "flightUnlocked", true);
            Set(data, "hasCheckpoint", true);
            Set(data, "checkpointSceneName", "RegressionCheckpoint");
            Set(data, "checkpointPosition", new Vector3(3, 7, 0));
            Assert.That(Call<bool>(api, "TrySaveSlot", data), Is.True);
            Assert.That(Load(out var loaded), Is.EqualTo("Loaded"));
            Assert.That(Get<bool>(loaded, "flightUnlocked"), Is.True);
            Assert.That(Get<Vector3>(loaded, "checkpointPosition"), Is.EqualTo(new Vector3(3, 7, 0)));
            Assert.That(Get<int>(loaded, "maxHealth"), Is.EqualTo(120));
            Assert.That(File.ReadAllText(path + ".bak"), Is.EqualTo(original));
            Assert.That(File.Exists(path + ".tmp"), Is.False);
        }

        [Test]
        public void InvalidPrimaryIsNeverOverwrittenByNewGame()
        {
            CreateSlot();
            const string damaged = "{}";
            File.WriteAllText(path, damaged);
            LogAssert.Expect(LogType.Error, new Regex("Failed to load slot " + slot + ":"));
            Assert.That(Load(out var data), Is.EqualTo("Failed"));
            Assert.That(data, Is.Null);
            LogAssert.Expect(LogType.Error, new Regex("Failed to load slot " + slot + ":"));
            LogAssert.Expect(LogType.Error, new Regex("Failed to save slot " + slot + ":"));
            object[] args = { slot, "RegressionRoom", 100, null };
            Assert.That(Call<bool>(api, "TryCreateNewSlot", args), Is.False);
            Assert.That(File.ReadAllText(path), Is.EqualTo(damaged));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InterruptedWriteDoesNotPreventFutureSaves(
            bool validTemporaryFile)
        {
            object data = CreateSlot();
            string original = File.ReadAllText(path);

            File.WriteAllText(
                path + ".tmp",
                validTemporaryFile ? original : "{"
            );

            Assert.That(Load(out var loaded), Is.EqualTo("Loaded"));

            Set(loaded, "flightUnlocked", true);

            Assert.That(
                Call<bool>(api, "TrySaveSlot", loaded),
                Is.True
            );

            Assert.That(Load(out var updated), Is.EqualTo("Loaded"));
            Assert.That(Get<bool>(updated, "flightUnlocked"), Is.True);

            Assert.That(File.Exists(path + ".tmp"), Is.False);
            Assert.That(File.ReadAllText(path + ".bak"), Is.EqualTo(original));
        }

        [Test]
        public void RecoveryFilePreventsTreatingSlotAsMissing()
        {
            CreateSlot();
            File.Move(path, path + ".bak");
            Assert.That(Call<bool>(api, "SaveSlotExists", slot), Is.True);
            LogAssert.Expect(LogType.Error, new Regex("Failed to load slot " + slot + ":"));
            Assert.That(Load(out var data), Is.EqualTo("Failed"));
            Assert.That(data, Is.Null);
            Assert.That(File.Exists(path + ".bak"), Is.True);
        }

        [Test]
        public void LegacySchemaZeroLoadsAsCurrentVersion()
        {
            object data = CreateSlot();
            Set(data, "schemaVersion", 0);
            File.WriteAllText(path, JsonUtility.ToJson(data));
            Assert.That(Load(out var loaded), Is.EqualTo("Loaded"));
            Assert.That(Get<int>(loaded, "schemaVersion"), Is.EqualTo(Get<int>(api, "CurrentSchemaVersion")));
        }
    }
}
