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
using GPhys.Types.Choreo;
using GPhys.Types.Studio;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public sealed class OdessaCubbage : Citizen
    {
        public override string FaceName => "OdessaFace";
        public override string LibraryName => "OdessaAnims";
        protected override string AppearanceToken => "odessa";
        protected override void ApplyAppearanceToken(string token) { }
        protected override bool PlayCitizenDeathLine => false;
        public bool IsInChoreo => Actor != null && Actor.IsSpeaking;
        public float ChoreoDuration => Actor != null && Actor.Speech != null ? Actor.Speech.Duration : 0f;

        protected override void InitializeGNPC()
        {
            Type = CitizenType.Unique;
            UniqueModel = "odessa";
            Expression = ExpressionType.Normal;
            StartWeapon = WeaponKind.Rpg;
            StartGrenades = 0;
            base.InitializeGNPC();
        }

        protected override void OnBodyBuilt()
        {
            StartWeapon = WeaponKind.Rpg;
            StartGrenades = 0;
            base.OnBodyBuilt();
            grenades = 0;
            if (weapon == null || weapon.Kind != WeaponKind.Rpg) GiveWeapon(WeaponKind.Rpg);
            var bindings = new List<ActorBinding>();
            void Bind(string actorName)
            {
                if (string.IsNullOrEmpty(actorName)) return;
                foreach (var existing in bindings)
                    if (string.Equals(existing.name, actorName, System.StringComparison.OrdinalIgnoreCase)) return;
                var binding = new ActorBinding
                {
                    name = actorName, target = transform, lip = Actor.Lip, animationDriver = Actor.Driver, boneDriver = Actor.Driver,
                };
                binding.Bind();
                bindings.Add(binding);
            }
            Bind("Actor1");
            Bind("Odessa");
            Bind("Odessa1");
            Bind("Cubbage");
            Bind("npc_citizen");
            Bind("npc_odessa");
            Bind("male_01");
            Actor.Bindings.actors = bindings.ToArray();
            Actor.Speech.Completed += () => { if (State == NpcState.Script) SetState(NpcState.Idle); };
            Actor.Speech.MoveTo += (binding, position, distance, choreoEvent) =>
            {
                if (binding == null || binding.target != transform) return;
                if (!MoveTo(position, "ACT_WALK", .3f)) FaceTowards(position);
            };
        }

        protected override void GiveWeapon(WeaponKind kind) => base.GiveWeapon(WeaponKind.Rpg);

        protected override bool SelectIdleSpeech(Transform player) => false;
        protected override bool SelectAlertSpeech(Transform player) => false;
        public override bool Speak(string concept, IDictionary<string, string> modifiers = null, Transform target = null) => false;

        public override void CommanderUse() { }
        public override void HandleFindSquad() { }
        public override void FollowCommand(string action, string[] param) { }
        public override void JoinSquad(Squad squad)
        {
            if (squad != null && squad.Type == Squad.SquadType.HostedByPlayer) return;
            base.JoinSquad(squad);
        }
        public override bool InPlayerSquad => false;

        public bool HasChoreo(string scene) => Actor != null && !string.IsNullOrEmpty(scene) && Actor.HasScene(scene);

        public float PlayChoreo(string scene, Transform target = null, Transform until = null)
        {
            if (Actor == null || string.IsNullOrEmpty(scene) || !Actor.HasScene(scene)) return 0f;
            var player = until != null ? until : GlobalGorillaTransform;
            float duration = Actor.PlayScene(scene, target, player);
            if (duration <= 0f) return 0f;
            SetState(NpcState.Script);
            PublishScene(StudioActor.ExpandGender(scene, Actor.Female));
            return duration;
        }

        public void StopChoreo()
        {
            if (Actor == null) return;
            Actor.StopSpeaking();
            if (State == NpcState.Script) SetState(NpcState.Idle);
        }
    }
}
