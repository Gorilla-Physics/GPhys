// the bits of the game Gonarch talks to that the shared fixture doesnt have.
using System;
using System.Collections.Generic;
using UnityEngine;
using GPhys.Abstracts;
using GPhys.Types.Objects;

namespace GPhys.PhysNetwork
{
    public static partial class PhysNetworking
    {
        internal static void MarkObjectGibbed(GameObject obj) { }
    }
}

public partial class GTHealth
{
    public static float LastPlayerSpawnTime = -100f;
    public const float PlayerSpawnProtectionDuration = 5f;
    public void Damage(float damage, string cause) => Damage(damage, DamageType.Normal, cause);
}

namespace GorillaLocomotion
{
    public sealed partial class GTPlayer { }
}

namespace GPhys.Types
{
    public static partial class GlobalEffects
    {
        public partial class ScreenEffects
        {
            public static int Shakes;
            public static float LastAmplitude;
            public void INTERN_SCREENSHAKE(Vector3 at, float amplitude, float frequency, float duration, float radius, bool air)
            {
                Shakes++;
                LastAmplitude = amplitude;
            }
            public void FollowObject(GameObject obj, bool snap) { }
            public void HidePlayerAndCosmetics() { }
            public void ShowPlayerAndCosmetics() { }
            public void FlashScreen(float duration, Color color) { }
            public void RestartFollowing(bool snap) { }
            public void StopFollowingObject() { }
        }
    }

    public static partial class BloodSystem
    {
        public static void SplashBlood(Vector3 point, float scale, float[] rgb) { }
    }

    public static partial class GibSystem
    {
        public class GibCollider : MonoBehaviour { public bool alien; }
        internal static void AttachProp(GameObject root, Rigidbody body) { }
    }

    internal static partial class MusicPlayer
    {
        internal static AudioSource Source;
        internal static void PlayMusic(int track, bool loop = false) => CurrentIndex = track;
        internal static void CrossFade(int track, float seconds) => CurrentIndex = track;
    }

    public sealed partial class HEVSuit
    {
        public sealed class HEVHand
        {
            public static class HEVInput { public enum HEVHandInputType { Trigger } }
            public sealed class Manager { public float GetInput(HEVInput.HEVHandInputType type) => 0f; }
            public readonly Manager manager = new Manager();
            public Transform handTransform;
        }
        public readonly HEVHand leftHEVHand = new HEVHand(), rightHEVHand = new HEVHand();
    }

    // runs after everything has posed, so a frame is what a player would see.
    [DefaultExecutionOrder(32000)]
    public sealed class FixtureLateFrame : MonoBehaviour
    {
        public static Action Next;
        void LateUpdate()
        {
            var run = Next;
            Next = null;
            run?.Invoke();
        }
    }
}

namespace GPhys.Types.Objects
{
    public class RocketLauncher : MonoBehaviour { }

    public class Teleporter : MonoBehaviour
    {
        public enum TeleporterType { CampaignRoom }
        public TeleporterType teleporterType;
        public GMap campaignMapRoom;
    }

    // somebody for her to hate who isnt the player.
    public sealed class FixtureVictim : GNPC
    {
        public override string NpcClass => "Human";
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up;
        protected override void OnDie()
        {
            transform.rotation *= Quaternion.Euler(90f, 0f, 0f);
            GetComponent<Collider>().enabled = false;
        }
    }
}

namespace GPhys
{
    public sealed partial class Plugin
    {
        public GameObject mortarPrefab => LoadAsset<GameObject>("Mortar_P");
        public GameObject mortarBoomPrefab => LoadAsset<GameObject>("MortarBoom_P");
        public GameObject TPTPrtedPrefab, TeleporterPrefab;
        public AudioClip TeleportSound;
        public void IgnoreAllPlayerColliders(GameObject player, Collider other) { }
        public GNPC SpawnHeadcrab(Vector3 p, Quaternion q, HeadcrabType type)
        {
            var crab = UnityEngine.Object.Instantiate(LoadAsset<GameObject>("BabyHeadcrab_P"), p, q).AddComponent<Headcrab>();
            crab.HeadcrabattackSounds = crab.HeadcrabdeathSounds = crab.HeadcrabidleSounds = Array.Empty<AudioClip>();
            createdObjects.Add(crab.gameObject);
            return crab;
        }
    }
}

namespace GPhys.Abstracts
{
    public partial class GNPC
    {
        readonly Dictionary<string, Coroutine> namedCoroutines = new Dictionary<string, Coroutine>();
        protected Coroutine StartNamedCoroutine(string name, System.Collections.IEnumerator routine)
        {
            StopNamedCoroutine(name);
            return namedCoroutines[name] = StartCoroutine(routine);
        }
        protected void StopNamedCoroutine(string name)
        {
            if (namedCoroutines.TryGetValue(name, out var running) && running != null) StopCoroutine(running);
            namedCoroutines.Remove(name);
        }
        public virtual float StepHeight() => .35f;
        public virtual void OnBleedEffect(Vector3 hit, float size = 1f) { }
        internal virtual bool PaintBlood(Vector3 point, Vector3 direction) => false;
    }
}

namespace GPhys.Types
{
    // a flat card instead of a real projected decal. right picture, right size, right spot.
    internal static partial class DecalSystem
    {
        internal const string BloodGroup = "blood";
        internal static int Cards;
        internal static GameObject Project(RaycastHit hit, Texture texture, bool removeGrayBackground, string group, float size = .1f, float lifetime = 10f)
        {
            Cards++;
            var card = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.Destroy(card.GetComponent<Collider>());
            card.name = "decal card " + texture.name;
            card.transform.SetPositionAndRotation(hit.point + hit.normal * (.01f + Cards % 20 * .0005f), Quaternion.LookRotation(-hit.normal));
            card.transform.localScale = Vector3.one * size;
            var material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = 2950;
            card.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.Destroy(card, lifetime);
            return card;
        }
    }
}

namespace GPhys.Types
{
    public static class Usings
    {
        public static int Sparks;
        public static void SpawnRic(Vector3 position, Quaternion rotation = default, bool playSound = true) => Sparks++;
    }

    public static class FixtureComponents
    {
        public static T AddComponent<T>(this Component on) where T : Component => on.gameObject.AddComponent<T>();
    }
}

namespace GPhys.Types.Maps.Source
{
    // the bits of the map engine the particle player leans on.
    internal sealed class SourceBsp
    {
        internal const float Units = GPhys.Types.Maps.GoldSrc.GoldSrcBsp.UnitsToMetres;
        internal static Vector3 World(Vector3 vector) => GPhys.Types.Maps.GoldSrc.GoldSrcBsp.ToWorld(vector);
        internal static Vector3 Direction(Vector3 vector) => new Vector3(vector.x, vector.z, vector.y);
        internal bool SampleAmbient(Vector3 at, System.Span<Color> sides) => false;
    }

    internal sealed class SourceMaterialProxies
    {
        internal sealed class Proxy
        {
            internal readonly string Name;
            internal readonly Dictionary<string, string> Args = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            internal Proxy(string name) => Name = name.ToLowerInvariant();
            internal string Get(string key) => Args.TryGetValue(key, out var value) ? value : null;
        }
    }

    internal sealed partial class SourceGeometry
    {
        SourceContent content;
        Material Own(Material material) => material;
    }

    internal sealed partial class SourceEntityIO : MonoBehaviour
    {
        SourceGeometry visualGeometry;
        Transform PlayerEye => null;
        internal static bool TryNumber(string text, out float value) =>
            float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value) && float.IsFinite(value);
        internal static bool TryVector(string text, out Vector3 vector)
        {
            vector = default;
            var parts = (text ?? "").Split(new[] { ' ', '[', ']' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3 || !TryNumber(parts[0], out float x) || !TryNumber(parts[1], out float y) || !TryNumber(parts[2], out float z)) return false;
            vector = new Vector3(x, y, z);
            return true;
        }
    }
}
