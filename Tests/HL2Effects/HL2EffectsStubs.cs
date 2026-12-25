global using static GPhys.Types.Usings;
using System.Collections.Generic;
using UnityEngine;

namespace GorillaLocomotion
{
    public class GTPlayer
    {
        public static GTPlayer Instance;
        public Collider headCollider;
        public static implicit operator bool(GTPlayer player) => player != null;
    }
}

namespace GorillaLocomotion.Swimming
{
    public class WaterVolume : MonoBehaviour { }
}

namespace GPhys
{
    public class Plugin
    {
        public static Plugin Instance = new();
        public List<Types.Objects.GPhysWaterVolume> allWaterVolumes = new();
        public static implicit operator bool(Plugin plugin) => plugin != null;
    }
}

namespace GPhys.Types.Objects
{
    public class GPhysWaterVolume : MonoBehaviour { public GorillaLocomotion.Swimming.WaterVolume water; }
}

namespace GPhys.Types
{
    public static class Usings { public static T PrecacheAsset<T>(string name) where T : Object => null; }
    public static class GSounds
    {
        public static readonly List<string> Played = new();
        public static AudioClip Get(string name) { Played.Add(name); return null; }
    }
    public static class ComponentExtensions { public static void PlayClipAtPoint(AudioClip clip, Vector3 at, float volume = 1f) { } }
    public class GTWaterSplashManager
    {
        public static GTWaterSplashManager Instance;
        public void SpawnSplash(Vector3 at, Quaternion turn, float scale) { }
        public static implicit operator bool(GTWaterSplashManager manager) => manager != null;
    }
}
