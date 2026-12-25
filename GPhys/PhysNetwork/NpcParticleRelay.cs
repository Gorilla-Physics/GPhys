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

using System.Collections.Generic;
using GPhys.Abstracts;
using GPhys.Types;
using UnityEngine;

namespace GPhys.PhysNetwork
{
    internal static class NpcParticleRelay
    {
        internal const char ParticleKind = 'p';
        internal const char OrientedParticleKind = 'r';
        internal const char GunshipMuzzleKind = 'm';
        internal const char ChopperMuzzleKind = 'c';
        internal const char StriderMuzzleKind = 's';
        private const int KeyLength = 9;

        internal static void Play(GNPC npc, ParticleSystem effect, bool orient = false)
        {
            if (!npc || !effect) return;
            SourceEffects.Fire(effect);
            Publish(npc, orient ? OrientedParticleKind : ParticleKind, effect.transform, effect.transform.forward);
        }

        internal static void Publish(GNPC npc, char kind, Transform anchor, Vector3 direction)
        {
            if (!npc || !anchor) return;
            PhysNetworking.PublishNpcEffect(npc, kind + PathHash(npc.transform, anchor), npc.transform.position, direction,
                anchor.position);
        }

        internal static void Replay(GNPC npc, string effect, Vector3 origin, Vector3 direction, Vector3 extra)
        {
            if (!npc || effect == null || effect.Length != KeyLength) return;
            char kind = effect[0];
            if (kind is not (ParticleKind or OrientedParticleKind or GunshipMuzzleKind or ChopperMuzzleKind or StriderMuzzleKind)) return;
            var index = npc.GetComponent<NpcFxIndex>() ?? npc.gameObject.AddComponent<NpcFxIndex>();
            Transform anchor = index.Find(effect.Substring(1));
            if (!anchor) return;
            switch (kind)
            {
                case ParticleKind:
                case OrientedParticleKind:
                    if (!anchor.TryGetComponent<ParticleSystem>(out var particles)) return;
                    if (kind == OrientedParticleKind && direction.sqrMagnitude > .5f)
                        anchor.rotation = Quaternion.LookRotation(direction);
                    SourceEffects.Fire(particles);
                    break;
                case GunshipMuzzleKind:
                    if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.GunshipMuzzleFlash(anchor, direction);
                    break;
                case StriderMuzzleKind:
                    if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.StriderMuzzleFlash(anchor, direction);
                    else if (anchor.TryGetComponent<ParticleSystem>(out var flash)) flash.Play();
                    break;
                case ChopperMuzzleKind:
                    if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.ChopperMuzzleFlash(anchor, direction);
                    break;
            }
        }

        internal static string PathHash(Transform root, Transform target)
        {
            uint hash = 2166136261u;
            var names = new List<string>(8);
            for (Transform t = target; t && t != root; t = t.parent) names.Add(t.name);
            for (int i = names.Count - 1; i >= 0; i--)
            {
                foreach (char c in names[i]) hash = (hash ^ c) * 16777619u;
                hash = (hash ^ '/') * 16777619u;
            }
            return hash.ToString("x8");
        }
    }

    internal sealed class NpcFxIndex : MonoBehaviour
    {
        private Dictionary<string, Transform> byHash;

        internal Transform Find(string hash)
        {
            if (byHash == null)
            {
                byHash = new Dictionary<string, Transform>();
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    if (t == transform) continue;
                    byHash.TryAdd(NpcParticleRelay.PathHash(transform, t), t);
                }
            }
            return byHash.TryGetValue(hash, out var found) ? found : null;
        }
    }
}
