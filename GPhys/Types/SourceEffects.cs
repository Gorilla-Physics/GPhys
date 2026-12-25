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
using System.Collections;
using System.Threading.Tasks;
using GPhys.Types.Maps.Source;
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GPhys.Types
{
    // valve's own .pcf effects for everything that isn't a source map. they ride in the bundle as one zip.
    internal sealed class SourceEffects : MonoBehaviour
    {
        internal const string PackName = "SourceParticles";
        private const int Most = 160;
        // own instance again, Singleton<T> found crying in Abstracts. leave it
        private static SourceEffects instance;

        private sealed class Playing
        {
            internal SourceParticleEffect Effect;
            internal Transform Owner;
            internal bool Owned;
        }

        private readonly List<Playing> playing = new();
        private readonly List<Object> owned = new();
        private SourceContent content;
        private SourceParticleStore store;
        private Task<int> reading;
        private Transform eye;

        internal static bool Ready => instance && instance.reading is { Status: TaskStatus.RanToCompletion, Result: > 0 };
        internal static SourceParticleStore Store => Ready ? instance.store : null;
        internal static int Active => instance ? instance.playing.Count : 0;
        internal static bool Has(string name) => Ready && instance.store.Library.Has(name);

        // the first use of a texture has to unpack it, so the ones that show up mid fight get unpacked early.
        internal static SourceEffects Install(byte[] pack, params string[] early)
        {
            if (pack == null || pack.Length == 0) return null;
            if (instance) Destroy(instance.gameObject);
            var host = new GameObject("source effects");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<SourceEffects>();
            instance.content = new SourceContent(pack, Array.Empty<string>(), instance.Own);
            instance.store = new SourceParticleStore(instance.content, instance.Own);
            var library = instance.store.Library;
            instance.reading = Task.Run(() => library.Count);
            instance.StartCoroutine(instance.Unpack(early));
            return instance;
        }

        private T Own<T>(T thing) where T : Object
        {
            owned.Add(thing);
            return thing;
        }

        private IEnumerator Unpack(string[] early)
        {
            while (!reading.IsCompleted) yield return null;
            if (reading.IsFaulted)
            {
                Log.Exception(reading.Exception);
                yield break;
            }
            Log.Info($"[Effects] {reading.Result} source particle effects, straight from the horse's crowbar.");
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var waiting = new Queue<SourceParticleLibrary.Node>();
            foreach (string name in early) if (store.Library.Has(name)) waiting.Enqueue(store.Library.Find(name));
            while (waiting.Count > 0)
            {
                var node = waiting.Dequeue();
                if (!seen.Add(node.Name)) continue;
                foreach (var link in node.List("children"))
                    if (link.Values.TryGetValue("child", out var child) && child is SourceParticleLibrary.Node inside) waiting.Enqueue(inside);
                store.Look(node.Text("material"));
                yield return null;
            }
        }

        // DispatchParticleEffect at a spot.
        internal static SourceParticleEffect Play(string name, Vector3 at, Quaternion facing)
        {
            var effect = Make(name, null);
            effect?.Pin(0, at, facing);
            return effect;
        }

        // DispatchParticleEffect with PATTACH_*_FOLLOW. it stops when the thing it sits on goes away, and what's in the air lands on its own.
        internal static SourceParticleEffect Attach(string name, Transform to, Vector3 offset = default)
        {
            if (!to) return null;
            var effect = Make(name, to);
            effect?.Follow(0, to, false, offset);
            return effect;
        }

        // swaps the particles of an old prefab for a valve effect. lights and sounds on it stay. false means the old ones keep the job.
        internal static bool Replace(GameObject old, string name, Vector3 offset = default)
        {
            if (!old || Attach(name, old.transform, offset) == null) return false;
            Mute(old);
            return true;
        }

        // fire doesn't care which way its owner is lying.
        internal static bool Burn(GameObject old, string name, Transform model = null)
        {
            if (!old || !Has(name)) return false;
            var spot = new GameObject("flames").transform;
            spot.SetParent(old.transform, false);
            spot.rotation = Quaternion.identity;
            var effect = Attach(name, spot);
            if (model) effect.Follow(1, model);
            Mute(old);
            return true;
        }

        // the npc's old muzzle keeps its place on the rig, and this decides what it looks like.
        internal static void Cast(ParticleSystem old, string name)
        {
            if (old) (old.GetComponent<SourceEffectRole>() ?? old.gameObject.AddComponent<SourceEffectRole>()).Name = name;
        }

        internal static void Fire(ParticleSystem old)
        {
            if (!old) return;
            if (old.TryGetComponent<SourceEffectRole>(out var role) && Attach(role.Name, old.transform) != null) return;
            old.Play();
        }

        internal static void Mute(GameObject old)
        {
            foreach (var part in old.GetComponentsInChildren<ParticleSystem>(true))
            {
                part.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (part.TryGetComponent<ParticleSystemRenderer>(out var picture)) picture.enabled = false;
            }
        }

        private static SourceParticleEffect Make(string name, Transform owner)
        {
            if (!Has(name)) return null;
            var all = instance.playing;
            if (all.Count >= Most)
            {
                all[0].Effect.Remove();
                all.RemoveAt(0);
            }
            var effect = new SourceParticleEffect(instance.store, null, instance.store.Library.Find(name), instance.transform);
            all.Add(new Playing { Effect = effect, Owner = owner, Owned = owner });
            return effect;
        }

        // after everything has moved, so nothing trails a frame behind its hand.
        private void LateUpdate() => Tick(Time.deltaTime);

        internal void Tick(float dt)
        {
            if (playing.Count == 0) return;
            if (!eye || !eye.gameObject.activeInHierarchy) eye = Camera.main ? Camera.main.transform : null;
            for (int i = playing.Count - 1; i >= 0; i--)
            {
                var item = playing[i];
                if (item.Owned && !item.Effect.Stopped && !(item.Owner && item.Owner.gameObject.activeInHierarchy)) item.Effect.Stop();
                item.Effect.Tick(dt, eye);
                if (!item.Effect.Finished) continue;
                item.Effect.Remove();
                playing.RemoveAt(i);
            }
        }

        private void OnDestroy()
        {
            foreach (var item in playing) item.Effect.Remove();
            playing.Clear();
            foreach (var thing in owned) if (thing) Destroy(thing);
            content?.Dispose();
            if (instance == this) instance = null;
        }
    }

    internal sealed class SourceEffectRole : MonoBehaviour
    {
        internal string Name;
    }
}
