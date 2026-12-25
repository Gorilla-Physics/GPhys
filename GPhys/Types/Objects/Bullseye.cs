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

using System;
using GPhys.Abstracts;
using GPhys.Types.Maps.Source;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public sealed class Bullseye : GNPC
    {
        public const int SF_BULLSEYE_NONSOLID = 1 << 16;
        public const int SF_BULLSEYE_NODAMAGE = 1 << 17;
        public const int SF_BULLSEYE_ENEMYDAMAGEONLY = 1 << 18;
        public const int SF_BULLSEYE_BLEED = 1 << 19;
        public const int SF_BULLSEYE_PERFECTACC = 1 << 20;
        public const int SF_BULLSEYE_VPHYSICSSHADOW = 1 << 21;

        // npc_bullseye.cpp:84,115: sk_bullseye_health is 0.
        public const float DefaultHealth = 0f;
        public const float HullSize = 32f * SourceBsp.Units;

        public override string NpcClass => "Bullseye";

        // npc_bullseye.cpp:154: only the bleed flag gives the bullseye blood.
        public override bool CanBleed => HasFlag((SpawnFlags)SF_BULLSEYE_BLEED);

        bool Flag(int flag) => ((ulong)SpawnFlags & (ulong)flag) != 0u;

        protected override void Start()
        {
            deathCreatesRagdoll = false;
            var box = gameObject.GetComponent<BoxCollider>();
            if (!box) box = gameObject.AddComponent<BoxCollider>();
            box.size = Vector3.one * HullSize;
            box.isTrigger = Flag(SF_BULLSEYE_NONSOLID);
            base.Start();
        }

        // npc_bullseye.cpp:426: nodamage and enemy damage only are checked before health is lost.
        protected override void ApplyDamageAmount(float amount, string context)
        {
            if (!isDead)
            {
                if (Flag(SF_BULLSEYE_NODAMAGE)) return;
                if (Flag(SF_BULLSEYE_ENEMYDAMAGEONLY) && !DamagedByEnemy()) return;
            }
            base.ApplyDamageAmount(amount, context);
        }

        bool DamagedByEnemy()
        {
            string attacker = lastAttacker;
            if (string.IsNullOrEmpty(attacker) || attacker.Equals("player", StringComparison.OrdinalIgnoreCase) ||
                attacker.Equals("localplayer", StringComparison.OrdinalIgnoreCase) ||
                attacker == SourceGameHooks.LocalPlayerName) return false;
            string label = attacker.Replace(" ", string.Empty);
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
            {
                if (!npc || npc == this || npc.IsDead) continue;
                if (!label.Equals(npc.gameObject.name.Replace(" ", string.Empty), StringComparison.OrdinalIgnoreCase) &&
                    !label.Equals(npc.GetType().Name, StringComparison.OrdinalIgnoreCase) &&
                    !label.Equals(npc.NpcClass.Replace(" ", string.Empty), StringComparison.OrdinalIgnoreCase)) continue;
                if (npc.SourceMapCanTarget?.Invoke(transform) == true) return true;
            }
            return false;
        }

        // baseentity.h:1168: SetHealth stores the value without a clamp or a kill.
        public override void SetHealth(float health)
        {
            if (isDead) return;
            currentHealth = health;
        }

        protected override void Think()
        {
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState() => "idle";

        public override void HandleForceChangeState(string newState)
        {
        }

        // npc_bullseye.cpp:227: no ragdoll, the hull is disabled and the entity is removed shortly after death.
        protected override void OnDie()
        {
            var box = GetComponent<Collider>();
            if (box) box.enabled = false;
            Destroy(gameObject, .1f);
        }
    }
}
