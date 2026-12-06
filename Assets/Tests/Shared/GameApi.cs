using System;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using UnityEngine;

namespace Faith.Tests
{
    // Test-only bridge to the predefined gameplay assembly. Keep reflection here.
    public static class GameApi
    {
        private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static;

        public static Type TypeOf(string name)
        {
            var type = System.Type.GetType(name + ", Assembly-CSharp");
            Assert.That(type, Is.Not.Null, "Missing gameplay type: " + name);
            return type;
        }

        public static object New(string name, params object[] args) =>
            Activator.CreateInstance(TypeOf(name), args);

        public static Component Add(GameObject go, string name) => go.AddComponent(TypeOf(name));
        public static object EnumValue(string name, string value) => Enum.Parse(TypeOf(name), value);

        public static T Get<T>(object target, string name)
        {
            var type = target as Type ?? target.GetType();
            var instance = target is Type ? null : target;
            var property = type.GetProperty(name, Members);
            if (property != null) return (T)property.GetValue(instance);
            var field = type.GetField(name, Members);
            Assert.That(field, Is.Not.Null, type.Name + "." + name);
            return (T)field.GetValue(instance);
        }

        public static void Set(object target, string name, object value)
        {
            var field = target.GetType().GetField(name, Members);
            Assert.That(field, Is.Not.Null, target.GetType().Name + "." + name);
            field.SetValue(target, value);
        }

        public static object Call(object target, string name, params object[] args)
        {
            var type = target as Type ?? target.GetType();
            var instance = target is Type ? null : target;
            // All tested methods have unique names/arity. Fail loudly on API changes.
            var methods = type.GetMethods(Members).Where(m => m.Name == name &&
                m.GetParameters().Length == args.Length && m.IsStatic == (instance == null)).ToArray();
            Assert.That(methods.Length, Is.EqualTo(1), type.Name + "." + name + " arity " + args.Length);
            try { return methods[0].Invoke(instance, args); }
            catch (TargetInvocationException e) when (e.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                throw;
            }
        }

        public static T Call<T>(object target, string name, params object[] args) =>
            (T)Call(target, name, args);
    }
}
