using System;
using System.Reflection;
using Unity.Entities;
using UnityEngine;

namespace UniSplines.Tests
{
    static class BakingUtilityAccess
    {
        public static void Bake(World world, GameObject[] roots, BlobAssetStore store)
        {
            var assembly = typeof(BakingSystem).Assembly;
            var settingsType = assembly.GetType("Unity.Entities.BakingSettings", true);
            var utilityType = assembly.GetType("Unity.Entities.BakingUtility", true);
            var settings = Activator.CreateInstance(settingsType, true);
            settingsType.GetProperty("BlobAssetStore", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(settings, store);
            var bake = utilityType.GetMethod("BakeGameObjects", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(World), typeof(GameObject[]), settingsType }, null);
            bake.Invoke(null, new object[] { world, roots, settings });
        }
    }
}
