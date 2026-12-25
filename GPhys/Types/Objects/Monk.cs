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
using GPhys.Abstracts;
using GPhys.Types.Choreo;
using GPhys.Types.Studio;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;
using DamageType = GPhys.Types.GTHealth.DamageType;

namespace GPhys.Types.Objects
{
    public sealed class Monk : GPlayerCompanion
    {
        const float MonkHealth = 100;
        const float BackAwayDistance = 180 * StudioAnimLibrary.HU;
        const float BackAwayHeight = 24 * StudioAnimLibrary.HU;
        const float MaxRange = 500 * StudioAnimLibrary.HU;
        const float MeleeRange = 70 * StudioAnimLibrary.HU;
        const float MeleeDamage = 15;
        const float PatrolPause = 1.5f;

        static readonly string[] Footsteps = { "monk_tile1", "monk_tile2", "monk_tile3", "monk_tile4" };
        static readonly string[] ReloadSounds = { "monk_shotgun_reload1", "monk_shotgun_reload2", "monk_shotgun_reload3" };
        static readonly string[] RantScenes = Series("monk_rant", 1, 22);
        static readonly string[] EnterScenes = Series("engage", 1, 9);
        static readonly string[] KillScenes = Series("monk_kill", 1, 11);
        static readonly string[] PainScenes = AvailableSeries("monk_pain", 1, 12, 11);
        static readonly string[] DangerScenes = Series("monk_danger", 1, 3);
        static readonly string[] HelpScenes = Series("monk_helpme", 1, 5);
        static readonly string[] CoverScenes = AvailableSeries("monk_coverme", 1, 7, 6);
        static readonly string[] MournScenes = Series("monk_mourn", 1, 7);
        static readonly string[] DeathScenes = Scenes("monk_death07");
        static readonly string[] AmmoScenes = Scenes("monk_giveammo01");
        static readonly string[] HealScenes = Scenes("monk_givehealth01");
        static readonly string[] GreetingScenes = Scenes("monk_overhere", "monk_followme");

        static readonly Dictionary<string, string[]> FallbackScenes = new(StringComparer.OrdinalIgnoreCase)
        {
            { Concepts.Idle, RantScenes }, { Concepts.Stare, RantScenes }, { Concepts.Look, RantScenes }, { "TLK_PIDLE", RantScenes },
            { Concepts.Hello, GreetingScenes }, { Concepts.HelloNpc, GreetingScenes }, { Concepts.FoundPlayer, GreetingScenes },
            { Concepts.StartFollow, GreetingScenes }, { Concepts.JoinPlayer, GreetingScenes }, { Concepts.Use, GreetingScenes },
            { Concepts.Attacking, EnterScenes }, { Concepts.StartCombat, EnterScenes }, { Concepts.SeeCombine, EnterScenes },
            { Concepts.HelpMe, HelpScenes }, { Concepts.Mobbed, HelpScenes }, { Concepts.ManyEnemies, HelpScenes },
            { Concepts.Danger, DangerScenes }, { Concepts.WatchOut, DangerScenes }, { Concepts.EnemyBurning, DangerScenes },
            { Concepts.Wound, PainScenes }, { Concepts.Shot, PainScenes }, { Concepts.Pain, PainScenes },
            { Concepts.EnemyDead, KillScenes }, { Concepts.Mortal, DeathScenes }, { Concepts.Death, DeathScenes },
            { Concepts.PlayerDead, MournScenes }, { Concepts.AllyKilled, MournScenes },
            { Concepts.HideAndReload, CoverScenes }, { Concepts.PlayerReload, CoverScenes },
            { Concepts.GiveAmmo, AmmoScenes }, { Concepts.Heal, HealScenes },
        };

        static int useFrame = -1;
        static bool useHeld;
        AudioSource footstepSource;
        readonly List<Vector3> patrolPoints = new();
        int patrolIndex;
        float nextPatrolPause;
        bool reloading;
        int shotsFired;

        public override string ClassName => "npc_monk";
        public override string FaceName => "MonkFace";
        public override string LibraryName => "MonkAnims";
        public bool PerfectAccuracy { get; set; }
        public bool LastShotWasHeadshot { get; private set; }
        public bool DeathVoicePlayed { get; private set; }
        public bool IsReloading => reloading;
        public int PatrolCount => patrolPoints.Count;
        public int PatrolIndex => patrolPoints.Count == 0 ? 0 : patrolIndex;

        static string[] Series(string prefix, int first, int last)
        {
            var names = new List<string>();
            for (int i = first; i <= last; i++) names.Add(prefix + i.ToString("00"));
            return Scenes(names.ToArray());
        }

        static string[] AvailableSeries(string prefix, int first, int last, int missing)
        {
            var names = new List<string>();
            for (int i = first; i <= last; i++)
            {
                if (i == missing) continue;
                names.Add(prefix + i.ToString("00"));
            }
            return Scenes(names.ToArray());
        }

        static string[] Scenes(params string[] names)
        {
            var scenes = new string[names.Length];
            for (int i = 0; i < names.Length; i++) scenes[i] = "scenes/ravenholm/" + names[i] + ".vcd";
            return scenes;
        }

        protected override void InitializeGNPC()
        {
            maxHealth = MonkHealth;
            isDangerous = false;
            base.InitializeGNPC();
            currentHealth = maxHealth;
        }

        protected override void OnBodyBuilt()
        {
            base.OnBodyBuilt();
            GiveWeapon(WeaponKind.Annabelle);
            footstepSource = gameObject.AddEmitter();
            footstepSource.spatialBlend = 1;
            footstepSource.rolloffMode = AudioRolloffMode.Linear;
            footstepSource.maxDistance = 24;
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
            Bind("Grigori");
            Bind("npc_monk");
            Bind("npc_citizen");
            Actor.Bindings.actors = bindings.ToArray();
            Actor.IdleExpression = "scenes/Expressions/CitizenIdle.vcd";
            Actor.AlertExpression = "scenes/Expressions/CitizenAlert_loop.vcd";
            Actor.CombatExpression = "scenes/Expressions/CitizenCombat_loop.vcd";
            Actor.PlayExpression(ExpressionForState(State));
        }

        protected override string ExpressionForState(NpcState state) => state switch
        {
            NpcState.Idle => Actor?.IdleExpression,
            NpcState.Alert => Actor?.AlertExpression,
            NpcState.Combat => Actor?.CombatExpression,
            _ => null,
        };

        protected override string IdleActivity
        {
            get
            {
                if (State == NpcState.Combat)
                    return enemy && Flat(enemy.position - transform.position).magnitude <= MaxRange ? "ACT_IDLE_ANGRY_SMG1" : "ACT_IDLE_ANGRY";
                if (State == NpcState.Alert) return "ACT_IDLE_ANGRY";
                return "ACT_IDLE";
            }
        }

        protected override string WalkActivity =>
            State == NpcState.Combat || State == NpcState.Alert ? "ACT_WALK_AIM_RIFLE" : "ACT_WALK";

        protected override string RunActivity =>
            State == NpcState.Combat || State == NpcState.Alert ? "ACT_RUN_AIM_RIFLE" : "ACT_RUN";

        protected override bool ReactToDanger(float now) => false;

        protected override Response FallbackResponse(string concept, IDictionary<string, string> modifiers)
        {
            if (concept == null || !FallbackScenes.TryGetValue(concept, out var lines) || lines == null || lines.Length == 0) return null;
            return new Response { Type = ResponseType.Scene, Value = lines[Random.Range(0, lines.Length)], Rule = "MonkFallback" };
        }

        protected override void PlayFootstep(int side, bool run)
        {
            var clip = GSounds.Get(Footsteps[Random.Range(0, Footsteps.Length)]);
            if (!clip || !footstepSource) return;
            footstepSource.pitch = Random.Range(.95f, 1.05f);
            footstepSource.PlayOneShot(clip, run ? .75f : 1f);
        }

        public float Laugh()
        {
            if (!Actor) return 0f;
            return Actor.PlaySound("ravenholm.madlaugh0" + Random.Range(1, 5));
        }

        public float Rant()
        {
            if (!Actor) return 0f;
            return PlayMonkScene(RantScenes[Random.Range(0, RantScenes.Length)]);
        }

        public float PlayMonkScene(string scene, Transform target = null)
        {
            if (!Actor || string.IsNullOrEmpty(scene) || !Actor.HasScene(scene)) return 0f;
            float duration = Actor.PlayScene(scene, target, GlobalGorillaTransform);
            if (duration > 0f) PublishScene(StudioActor.ExpandGender(scene, Actor.Female));
            return duration;
        }

        public void SetPatrol(params Vector3[] points)
        {
            patrolPoints.Clear();
            if (points != null)
                foreach (var point in points)
                    if (!float.IsNaN(point.x) && !float.IsNaN(point.y) && !float.IsNaN(point.z) &&
                        !float.IsInfinity(point.x) && !float.IsInfinity(point.y) && !float.IsInfinity(point.z)) patrolPoints.Add(point);
            patrolIndex = 0;
            nextPatrolPause = 0f;
            nextPath = 0f;
            commandGoal = null;
            holdingPosition = false;
            if (moving && !EnRoute) StopMoving();
        }

        public void ClearPatrol()
        {
            patrolPoints.Clear();
            patrolIndex = 0;
            nextPatrolPause = 0f;
        }

        public void SetPerch(Vector3 point)
        {
            patrolPoints.Clear();
            commandGoal = point;
            holdingPosition = false;
            nextPath = 0f;
            nextPatrolPause = 0f;
        }

        public void HoldPosition(Vector3 point)
        {
            patrolPoints.Clear();
            commandGoal = point;
            holdingPosition = true;
            nextPath = 0f;
            nextPatrolPause = 0f;
            if (moving && !EnRoute) StopMoving();
        }

        public void CommanderUse()
        {
            if (isDead) return;
            Laugh();
        }

        public override bool InPlayerSquad => false;

        public override void HandleFindSquad() { }

        public override void FollowCommand(string action, string[] param)
        {
            if (string.Equals(action, "stay", StringComparison.OrdinalIgnoreCase)) HoldPosition(transform.position);
        }

        public override void JoinSquad(Squad squad)
        {
            if (squad != null && squad.Type == Squad.SquadType.HostedByPlayer) return;
            base.JoinSquad(squad);
        }

        protected override void Update()
        {
            base.Update();
            if (!canThink || isDead || IsNetworkReplica || useFrame == Time.frameCount) return;
            useFrame = Time.frameCount;
            bool held = ControllerInputPoller.instance != null && ControllerInputPoller.instance.rightControllerPrimaryButton;
            bool use = held && !useHeld || Keyboard.current?.eKey.wasPressedThisFrame == true;
            useHeld = held;
            var player = GlobalGorillaTransform;
            if (use && player != null &&
                Physics.Raycast(player.position, player.forward, out var hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                hit.collider.GetComponentInParent<Monk>()?.CommanderUse();
        }

        protected override bool SelectCompanionSchedule(float now)
        {
            if (enemy || patrolPoints.Count == 0) return false;
            Vector3 point = patrolPoints[Mathf.Clamp(patrolIndex, 0, patrolPoints.Count - 1)];
            if (now < nextPatrolPause)
            {
                if (moving && !EnRoute) StopMoving();
                FaceTowards(point);
                Idle();
                return true;
            }
            if (Arrived || Flat(point - transform.position).magnitude <= .15f)
            {
                StopMoving();
                patrolIndex = (patrolIndex + 1) % patrolPoints.Count;
                nextPatrolPause = now + PatrolPause;
                nextPath = 0f;
                Idle();
                return true;
            }
            if (now >= nextPath && !EnRoute)
            {
                nextPath = now + .35f;
                if (!MoveTo(point, WalkActivity, .25f) && !EnRoute)
                {
                    patrolIndex = (patrolIndex + 1) % patrolPoints.Count;
                    nextPatrolPause = now + PatrolPause;
                }
            }
            return true;
        }

        public bool ShouldBackAway()
        {
            if (!enemy) return false;
            if (transform.position.y - enemy.position.y >= BackAwayHeight) return false;
            return Flat(transform.position - enemy.position).magnitude <= BackAwayDistance;
        }

        bool BackAwayStep(float now)
        {
            if (EnRoute) return true;
            if (now < nextPath) return false;
            nextPath = now + .7f;
            Vector3 away = Flat(transform.position - enemy.position).normalized;
            if (away.sqrMagnitude < .01f) away = -transform.forward;
            for (int i = 0; i < 7; i++)
            {
                var sample = transform.position + Quaternion.Euler(0, (i % 2 == 0 ? 1 : -1) * (i / 2) * 35f, 0) * away * 4f;
                if (MoveTo(sample, RunActivity, .3f)) return true;
            }
            return false;
        }

        bool CanShootAt(Vector3 aim)
        {
            if (!ClearLine(EyePosition(), aim, enemy)) return false;
            Vector3 origin = MuzzlePosition;
            Vector3 delta = aim - origin;
            float distance = delta.magnitude;
            if (distance < .01f) return true;
            var hit = Trace(origin, delta / distance, distance);
            if (!hit.collider) return true;
            var npc = hit.collider.GetComponentInParent<GNPC>();
            if (npc && Hostile(npc.transform)) return true;
            return hit.transform == enemy || hit.transform.IsChildOf(enemy) || AGrunt.HitTarget(hit.collider) == enemy;
        }

        Vector3 ShotTarget(out bool headshot)
        {
            headshot = false;
            if (!enemy) return transform.position + transform.forward * 4f;
            if (!IsZombie(enemy)) return AGrunt.AimPoint(enemy);
            headshot = PerfectAccuracy || shotsFired % 2 == 1;
            Vector3 body = AGrunt.AimPoint(enemy);
            if (!headshot) return body;
            var head = FindHead(enemy);
            return head ? head.position : body + Vector3.up * .45f;
        }

        static bool IsZombie(Transform target)
        {
            if (!target) return false;
            if (target.name.IndexOf("zombie", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            var npc = target.GetComponentInParent<GNPC>();
            string npcClass = npc != null ? npc.NpcClass : null;
            return !string.IsNullOrEmpty(npcClass) && npcClass.IndexOf("headcrab", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static Transform FindHead(Transform target)
        {
            foreach (var part in target.GetComponentsInChildren<Transform>(true))
            {
                if (part == target) continue;
                string name = part.name;
                if (name.IndexOf("head", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    name.IndexOf("headcrab", StringComparison.OrdinalIgnoreCase) < 0) return part;
            }
            return null;
        }

        static void MarkZombieHeadshot(Transform hit)
        {
            if (!hit) return;
            var npc = hit.GetComponentInParent<GNPC>();
            if (!npc) return;
            var field = npc.GetType().GetField("wasHeadshotted");
            if (field != null) field.SetValue(npc, true);
        }

        void FireAnnabelle(float now, Vector3 aimPoint, bool headshot)
        {
            if (!HasWeapon || weapon.Clip <= 0 || !enemy && !isBeingMindControlled) return;
            weapon.Clip--;
            lastShotEvent = now;
            nextFire = now + weapon.FireRate;
            LastShotWasHeadshot = headshot;
            shotsFired++;
            Vector3 start = MuzzlePosition;
            Vector3 dir = aimPoint - start;
            if (dir.sqrMagnitude < .0001f) dir = transform.forward;
            dir.Normalize();
            var shooting = ShootLibrary.Instance;
            var config = shooting?.GetBulletConfig(BulletType.Rifle);
            if (shooting != null && config != null)
            {
                var ignored = new List<Transform> { transform };
                if (!provoked && GorillaTagger.Instance != null) ignored.Add(GorillaTagger.Instance.transform);
                foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
                    if (npc && npc != this && !isBeingMindControlled && !Hostile(npc.transform)) ignored.Add(npc.transform);
                Action<Transform, float, Vector3> onHit = headshot ? (hit, damage, normal) => MarkZombieHeadshot(hit) : null;
                shooting.FireShot(BulletType.Rifle, start, start + dir * 50f, transform, onHit,
                    weapon.Damage / Mathf.Max(.01f, config.damage), ignored);
            }
            var clip = GSounds.Get("monk_shotgun_fire");
            if (clip && Actor) AudioSource.PlayClipAtPoint(clip, start, .8f);
            if (weapon.Flash) weapon.Flash.Play(true);
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gunfire, start, 1f, .3f, true);
            if (!IsNetworkReplica) PhysNetwork.PhysNetworking.PublishNpcEffect(this, "cfire", start, dir);
        }

        void StartReload()
        {
            if (!HasWeapon || reloading) return;
            reloading = true;
            if (!PlayActivityOnce("ACT_RELOAD_SMG1"))
            {
                weapon.Clip = Mathf.Min(weapon.MaxClip, weapon.Clip + 1);
                reloading = false;
            }
        }

        protected override void CombatThink(float now)
        {
            if (!enemy) return;
            bool visible = now - lastContact < .3f;
            float dist = Vector3.Distance(transform.position, enemy.position);
            bool inRange = dist <= MaxRange;
            Vector3 aimPoint = ShotTarget(out bool headshot);
            SetAim(aimPoint - MuzzlePosition, visible && inRange);
            if (!HasWeapon)
            {
                if (!moving) FaceTowards(enemy.position);
                Idle();
                return;
            }
            bool backing = ShouldBackAway();
            bool backingMoved = backing && BackAwayStep(now);
            if (!backing && moving && !EnRoute) StopMoving();
            if (weapon.Clip <= 0)
            {
                if (!PlayingOnce && !EnRoute && !reloading) StartReload();
                return;
            }
            if (!visible)
            {
                if (!moving && !EnRoute)
                {
                    FaceTowards(lastSeen);
                    Idle();
                }
                return;
            }
            if (!inRange)
            {
                FaceTowards(enemy.position);
                if (!moving && !EnRoute && !PlayingOnce) SetActivity(IdleActivity);
                return;
            }
            if (dist < MeleeRange && now >= nextMelee)
            {
                nextMelee = now + 1.6f;
                FaceTowards(enemy.position);
                if (PlayActivityOnce("ACT_MELEE_ATTACK") || PlayActivityOnce("ACT_MELEE_ATTACK_SWING"))
                {
                    MeleeStrike();
                    return;
                }
            }
            if (CanShootAt(aimPoint))
            {
                FaceTowards(enemy.position);
                if (!moving && !EnRoute) SetActivity("ACT_RANGE_ATTACK_SHOTGUN");
                if (now >= nextFire) FireAnnabelle(now, aimPoint, headshot);
                return;
            }
            if (backing && backingMoved) return;
            if (!moving) FaceTowards(enemy.position);
            if (!moving && !PlayingOnce) SetActivity(IdleActivity);
        }

        void MeleeStrike()
        {
            Vector3 center = transform.position + transform.forward * .8f + Vector3.up;
            if (isBeingMindControlled)
            {
                PossessedMelee(center, .8f, MeleeDamage, DamageType.Slash, out _);
                return;
            }
            foreach (var c in Physics.OverlapSphere(center, .8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(transform)) continue;
                var npc = c.GetComponentInParent<GNPC>();
                if (npc && Hostile(npc.transform))
                {
                    npc.TakeDamage(MeleeDamage, DamageType.Slash, c.ClosestPoint(center), -transform.forward, name);
                    return;
                }
                if (provoked && GTHealth.Instance && GlobalGorillaTransform && c.transform.IsChildOf(GlobalGorillaTransform.root))
                {
                    GTHealth.Instance.Damage(MeleeDamage, DamageType.Slash, name);
                    return;
                }
            }
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            float now = Time.time;
            if (PlayingOnce || !HasWeapon) return false;
            if (reload || weapon.Clip <= 0)
            {
                if (weapon.Clip < weapon.MaxClip) StartReload();
                return false;
            }
            if (now < nextFire) return false;
            FireAnnabelle(now, PossessionAimPoint(aim, 100f), false);
            HoldPossessedStance("ACT_RANGE_ATTACK_SHOTGUN", .6f);
            PlayMovingShot("ACT_GESTURE_RANGE_ATTACK_SHOTGUN");
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (PlayingOnce || Time.time < nextMelee) return true;
            if (!PlayActivityOnce("ACT_MELEE_ATTACK") && !PlayActivityOnce("ACT_MELEE_ATTACK_SWING")) return false;
            nextMelee = Time.time + 1.6f;
            // his ai lands it right on the swing too.
            MeleeStrike();
            return true;
        }

        protected override void PossessedTick(float now)
        {
            base.PossessedTick(now);
            if (reloading && !PlayingOnce)
            {
                weapon.Clip = Mathf.Min(weapon.MaxClip, weapon.Clip + 1);
                reloading = false;
            }
        }

        protected internal override void OnPossessionEnded()
        {
            reloading = false;
            base.OnPossessionEnded();
        }

        protected override void HandleAnimEvent(StudioAnimLibrary.Event e)
        {
            switch (e.id)
            {
                case 3015:
                    if (reloading && weapon != null)
                    {
                        weapon.Clip = Mathf.Min(weapon.MaxClip, weapon.Clip + 1);
                        reloading = false;
                        var clip = GSounds.Get(ReloadSounds[Random.Range(0, ReloadSounds.Length)]);
                        if (clip) AudioSource.PlayClipAtPoint(clip, MuzzlePosition, .7f);
                    }
                    return;
                case 3001:
                    MeleeStrike();
                    return;
            }
            base.HandleAnimEvent(e);
        }

        protected override void OnDie()
        {
            base.OnDie();
            LeaveSquad();
            DropWeapon();
            var body = BecomeRagdoll();
            var bank = ChoreoAssets.Bank;
            AudioClip clip = null;
            if (bank != null) bank.Resolve("ravenholm.monk_death07", false, out clip, out _);
            DeathVoicePlayed = body && clip;
            if (DeathVoicePlayed)
            {
                var source = body.AddEmitter();
                source.spatialBlend = 1;
                source.maxDistance = 24;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.PlayOneShot(clip, .6f);
            }
            Destroy(gameObject, .05f);
        }
    }
}
