// GPhys - Gorilla Physics
// Basically Garry's Mod in Gorilla Tag
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.

// the bits of the game Advisor.cs talks to that the Gonarch fixture doesnt have yet.
using System.Collections.Generic;
using UnityEngine;
using GPhys.Abstracts;

namespace GPhys.PhysNetwork
{
    public interface IGPhysObservable
    {
        void OnGPhysSerializeView(Dictionary<string, object> data);
        void OnGPhysDeserializeView(Dictionary<string, object> data);
    }
    public class NetworkedObject : MonoBehaviour { public bool isMine = true; }
}

namespace GorillaLocomotion
{
    public sealed partial class GTPlayer
    {
        public Vector3 AveragedVelocity => Vector3.zero;
    }
}

namespace GPhys.Abstracts
{
    public class GVehicle : MonoBehaviour { }
    public partial class GNPC
    {
        protected bool HoldsNetworkedFlight(Rigidbody body) => false;
        protected internal virtual float PossessedCameraDistance => 0f;
    }
}

namespace GPhys.Types
{
    internal static partial class NpcPossession { internal sealed partial class Driver { public static implicit operator bool(Driver it) => it != null; } }
    public partial class HL2FXLibrary
    {
        public class SmokeTrail
        {
            public float spawnRate, particleLifetime, startSize, endSize, spawnRadius, minSpeed, maxSpeed, opacity;
            public void SetLifetime(float lifetime) { }
            public void Remove() { }
        }
        public SmokeTrail CreateSmokeTrail(Transform follow = null) => null;
    }
    public sealed partial class ExplosionLibrary { public static implicit operator bool(ExplosionLibrary it) => it != null; public void ExplodeVisualOnly(string name, Vector3 at) { } }
}

namespace GPhys.Types.Objects
{
    internal static class SniperRound { internal static void Play(string clip, Vector3 at, float volume, float pitch = 1f, float near = 2f, float far = 80f) { } }

    // same flight as the real one, minus everything that isnt flight.
    public class Antlion : GNPC
    {
        public class LionSpit : MonoBehaviour
        {
            public static int Fired, Hits;
            public static float Closest = 99f;
            internal float gravity = 600f;
            internal string attacker = "Antlion";
            Vector3 speed;
            float dies;
            public static LionSpit SpawnSpit(int type, Vector3 at, Vector3 velocity, GNPC thrower)
            {
                // the real AcidSpit_P, dressed the way SetSpitSize does it.
                var ball = Instantiate(GPhys.Plugin.Instance.NPCBundle.LoadAsset<GameObject>("AcidSpit_P"), at, Quaternion.identity);
                foreach (var solid in ball.GetComponentsInChildren<Collider>(true)) Destroy(solid);
                if (ball.TryGetComponent<Rigidbody>(out var body)) body.isKinematic = true;
                string keep = type == 3 ? "spitball_large" : type == 2 ? "spitball_medium" : "spitball_small";
                foreach (string name in new[] { "spitball_small", "spitball_medium", "spitball_large" })
                    if (ball.transform.FindBone(name) is { } model) model.gameObject.SetActive(name == keep);
                var spit = ball.AddComponent<LionSpit>();
                spit.speed = velocity;
                spit.dies = Time.time + 5f;
                if (type == 3) Fired++;
                spit.big = type == 3;
                spit.loop = ball.transform.FindBone(type == 3 ? "big" : type == 2 ? "medium" : "small")?.GetComponent<ParticleSystem>();
                spit.hit = ball.transform.FindBone("boom")?.GetComponent<ParticleSystem>();
                if (spit.loop) spit.loop.Play();
                return spit;
            }
            bool big;
            ParticleSystem loop, hit;
            public static Vector3 LastHit;
            void Burst()
            {
                LastHit = transform.position;
                if (loop) { loop.transform.parent = null; loop.Stop(); Destroy(loop.gameObject, 5f); }
                if (hit) { hit.transform.parent = null; hit.Play(); Destroy(hit.gameObject, 5f); }
                Destroy(gameObject);
            }
            void FixedUpdate()
            {
                speed += Vector3.down * (gravity * .019f * Time.fixedDeltaTime);
                transform.position += speed * Time.fixedDeltaTime;
                float gap = GlobalGorillaTransform ? Vector3.Distance(transform.position, GlobalGorillaTransform.position) : 99f;
                if (big) Closest = Mathf.Min(Closest, gap);
                if (gap < 1f && big) { Hits++; Burst(); }
                else if (transform.position.y < 0f || Time.time > dies) Burst();
            }
        }
    }
}
