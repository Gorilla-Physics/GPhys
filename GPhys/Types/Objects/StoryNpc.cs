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
using System.Collections.Generic;
using GPhys.Types.Choreo;
using GPhys.Types.Studio;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public abstract class StoryNpc : GActor
    {
        public const float StoryHealth = 8f;
        static readonly string[] StepLeft = { "story_step1", "story_step2" };
        static readonly string[] StepRight = { "story_step3", "story_step4" };

        AudioSource footstepSource;

        public override string NpcClass => "Friendly";
        public abstract string ClassName { get; }
        protected virtual string[] ActorAliases => Array.Empty<string>();
        public bool IsInChoreo => Actor != null && Actor.IsSpeaking;
        public Transform LookTarget => Actor != null ? Actor.LookTarget : null;
        public float ChoreoDuration => Actor != null && Actor.Speech != null ? Actor.Speech.Duration : 0f;

        public override bool CanTakeDamageOfType(GTHealth.DamageType type) => false;

        public override void TakeDamage(float damage) { }

        protected override void ApplyDamageAmount(float amount, string context) { }

        protected abstract string[] IdleLines { get; }
        float nextLine;
        int lineIndex;

        public float SpeakLine(string sound, Transform listener = null)
        {
            if (!Actor || isDead || IsNetworkReplica || Actor.IsSpeaking || State == NpcState.Script ||
                !Actor.Rig.gameObject.activeInHierarchy || string.IsNullOrEmpty(sound)) return 0;
            float duration = Actor.PlaySound(sound);
            if (duration <= 0) return 0;
            if (listener) Actor.AddLookTarget(listener, 1, duration, .3f);
            TalkMonster.RoomVoiceReady = Mathf.Max(TalkMonster.RoomVoiceReady, Time.time + duration);
            nextLine = Time.time + duration + UnityEngine.Random.Range(25f, 40f);
            PublishVoiceTake();
            return duration;
        }

        protected override void Think()
        {
            SetNextThink(.5f);
            var player = GlobalGorillaTransform;
            if (!player || !Actor || State != NpcState.Idle || SuppressSourceIdleVoice ||
                Time.time < nextLine || Time.time < TalkMonster.RoomVoiceReady || Actor.IsSpeaking ||
                (player.position - transform.position).sqrMagnitude > 36f ||
                !InViewCone(player.position, .15f) || !CanSee(player)) return;
            SpeakIdleLine(player);
        }

        public void SpeakIdleLine(Transform player)
        {
            if (SpeakLine(IdleLines[lineIndex], player) > 0)
                lineIndex = (lineIndex + 1) % IdleLines.Length;
        }

        // no weapons and no fight in any of them, but they can all talk your ear off.
        protected internal override float PossessedAttackInterval => 1f;
        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (!Actor || Actor.IsSpeaking) return false;
            SpeakIdleLine(null);
            return true;
        }

        protected override void OnDie() { }

        protected override void InitializeGNPC()
        {
            maxHealth = StoryHealth;
            isDangerous = false;
            base.InitializeGNPC();
            currentHealth = maxHealth;
        }

        protected override void OnBodyBuilt()
        {
            base.OnBodyBuilt();
            nextLine = Time.time + UnityEngine.Random.Range(2f, 5f);
            footstepSource = gameObject.AddEmitter();
            footstepSource.spatialBlend = 1f;
            footstepSource.rolloffMode = AudioRolloffMode.Linear;
            footstepSource.maxDistance = 22f;
            footstepSource.playOnAwake = false;

            var bindings = new List<ActorBinding>();
            void Bind(string actorName)
            {
                if (string.IsNullOrEmpty(actorName)) return;
                foreach (var existing in bindings)
                    if (string.Equals(existing.name, actorName, StringComparison.OrdinalIgnoreCase)) return;
                var binding = new ActorBinding
                {
                    name = actorName, target = transform, lip = Actor.Lip, animationDriver = Actor.Driver, boneDriver = Actor.Driver,
                };
                binding.Bind();
                bindings.Add(binding);
            }
            Bind("Actor1");
            Bind(ClassName);
            foreach (string alias in ActorAliases) Bind(alias);
            Actor.Bindings.actors = bindings.ToArray();

            Actor.IdleExpression = "scenes/Expressions/CitizenIdle.vcd";
            Actor.AlertExpression = "scenes/Expressions/CitizenAlert_loop.vcd";
            Actor.CombatExpression = "scenes/Expressions/CitizenCombat_loop.vcd";
            Actor.Speech.MoveTo += OnChoreoMoveTo;
            Actor.Speech.Completed += OnChoreoCompleted;
            Actor.PlayExpression(ExpressionForState(State));
        }

        protected override string ExpressionForState(NpcState state) => state switch
        {
            NpcState.Idle => Actor?.IdleExpression,
            NpcState.Alert => Actor?.AlertExpression,
            NpcState.Combat => Actor?.CombatExpression,
            _ => null,
        };

        public bool HasChoreo(string scene) => Actor != null && !string.IsNullOrEmpty(scene) && Actor.HasScene(scene);

        public float PlayChoreo(string scene, Transform target = null, Transform until = null)
        {
            if (Actor == null || string.IsNullOrEmpty(scene) || !Actor.HasScene(scene)) return 0f;
            var player = until != null ? until : GlobalGorillaTransform;
            if (Actor.IsSpeaking) Actor.StopSpeaking();
            float duration = Actor.PlayScene(scene, target, player);
            if (duration <= 0f) return 0f;
            unseenTime = 0f;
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

        public void LookAt(Transform target, float importance = 1f, float duration = 2.5f, float ramp = .25f)
        {
            if (Actor == null || target == null) return;
            Actor.AddLookTarget(target, importance, duration, ramp);
        }

        void OnChoreoMoveTo(ActorBinding binding, Vector3 position, float distance, ChoreoEvent choreoEvent)
        {
            if (binding == null || binding.target != transform) return;
            if (!MoveTo(position, "ACT_WALK", .3f)) FaceTowards(position);
        }

        void OnChoreoCompleted()
        {
            if (State == NpcState.Script) SetState(NpcState.Idle);
        }

        protected override void PlayFootstep(int side, bool run)
        {
            var names = side == 0 ? StepLeft : StepRight;
            var clip = GSounds.Get(names[UnityEngine.Random.Range(0, names.Length)]);
            if (!clip || !footstepSource) return;
            footstepSource.pitch = UnityEngine.Random.Range(.94f, 1.04f);
            footstepSource.PlayOneShot(clip, run ? .65f : .45f);
        }

        protected float unseenTime;
    }
}
