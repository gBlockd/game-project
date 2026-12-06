using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Faith.Tests
{
    public class PrefabTests
    {
        private static GameObject Load(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, path);
            Assert.That(prefab.GetComponentsInChildren<Component>(true).Any(c => c == null), Is.False,
                "Missing component in " + path);
            return prefab;
        }

        private static Component ComponentNamed(GameObject prefab, string name)
        {
            var components = prefab.GetComponents<Component>().Where(c => c != null && c.GetType().Name == name).ToArray();
            Assert.That(components.Length, Is.EqualTo(1), prefab.name + ": " + name);
            return components[0];
        }

        [Test]
        public void PlayerPrefabUsesSeparatedSystemsAndCurrentInputTargets()
        {
            var prefab = Load("Assets/Prefabs/Player.prefab");
            foreach (string name in new[] { "PlayerMovement", "PlayerHealth", "PlayerEnergy", "PlayerCombat",
                "PlayerControlLock", "PlayerSpriteTint", "PlayerHealingAbility", "PlayerBerserkAbility" })
                ComponentNamed(prefab, name);

            var input = new SerializedObject(ComponentNamed(prefab, "PlayerInput"));
            var events = input.FindProperty("m_ActionEvents");
            Assert.That(events, Is.Not.Null);
            AssertBinding(events, "OnHeal", ComponentNamed(prefab, "PlayerHealingAbility"));
            AssertBinding(events, "OnBoostAttack", ComponentNamed(prefab, "PlayerBerserkAbility"));
            AssertBinding(events, "OnAttack", ComponentNamed(prefab, "PlayerAttack"));
            AssertBinding(events, "OnFireProjectile", ComponentNamed(prefab, "PlayerProjectileAttack"));
        }

        private static void AssertBinding(SerializedProperty events, string method, Component expected)
        {
            int count = 0;
            for (int i = 0; i < events.arraySize; i++)
            {
                var calls = events.GetArrayElementAtIndex(i).FindPropertyRelative("m_PersistentCalls.m_Calls");
                if (calls == null) continue;
                for (int j = 0; j < calls.arraySize; j++)
                {
                    var call = calls.GetArrayElementAtIndex(j);
                    if (call.FindPropertyRelative("m_MethodName").stringValue != method) continue;
                    Assert.That(call.FindPropertyRelative("m_Target").objectReferenceValue, Is.EqualTo(expected));
                    Assert.That(call.FindPropertyRelative("m_CallState").enumValueIndex, Is.Not.Zero);
                    count++;
                }
            }
            Assert.That(count, Is.EqualTo(1), "Expected one active binding for " + method);
        }

        [TestCase("Crawler")]
        [TestCase("Simple Charger")]
        [TestCase("Simple Ranged")]
        [TestCase("(Miniboss) Ranged Charger")]
        public void EnemyPrefabsContainTintAndGameplayComponents(string name)
        {
            var prefab = Load("Assets/Prefabs/Enemies/" + name + ".prefab");
            foreach (string type in new[] { "EnemyHealth", "EnemyMark", "EnemyDamageFlash", "EnemySpriteTint" })
                ComponentNamed(prefab, type);
        }
    }
}
