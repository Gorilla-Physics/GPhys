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
using System.Linq;
using GPhys.Abstracts;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;
using GPhys.PhysNetwork;
using DamageType = GPhys.Types.GTHealth.DamageType;

namespace GPhys.Types.Objects
{
    public sealed class HGrunt : GNPC
    {
        public enum Loadout { Mp5, Shotgun, GrenadeLauncher }
        public enum CorpsePose { Stomach, Side, Sitting }
        private enum Schedule { Idle, EstablishFire, Cover, CoverAndReload, WaitInCover, Suppress, Shoot, Kick, Grenade, Reload, Signal, Flinch, Victory, Repel, Land, Dead }

        private const float Unit = .0254f;
        private const float KickRange = 64f * Unit;
        private const float FireRange = 2048f * Unit;
        private const float SquadRange = 18f;
        private const float WalkSpeed = 1.5f;
        private const float RunSpeed = 3.6f;
        private const float CoverTravelTimeout = 4f;
        private NavMeshPath path;
        private readonly Dictionary<string, float> lengths = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly RaycastHit[] groundHits = new RaycastHit[8];
        private NavMeshAgent agent;
        private Animator animator;
        private bool hasAimPitch;
        private static readonly int AimPitch = Animator.StringToHash("AimPitch");
        private Vector3 modelOrigin;
        private float groundOffset, groundOffsetVelocity;
        private Transform head, hand, muzzle, launcherMuzzle;
        private Transform enemy;
        private Schedule schedule;
        private Vector3 lastSeen, destination;
        private bool moving, running, hurt, crouched, reacquired, newEnemy;
        private float until, seenAt, nextPath, nextBind, nextSpeech, nextGrenade;
        private float nextTurn, repelEnd, coverDeadline;
        private Vector3 repelStart, repelLanding;
        private LineRenderer rope;
        private string sequence;
        private int ammo, bursts;
        private int firedShots, pendingShots;
        private bool OnMesh => agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;
        private NavMeshQueryFilter Filter => new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        private int ClipSize => Weapons == Loadout.Shotgun ? 8 : 36;
        public Loadout Weapons { get; set; }
        public CorpsePose? InitialCorpse { get; set; }
        public bool Commander { get; set; }
        public bool CorpseHasWeapon { get; set; } = true;
        public override string NpcClass => "HECU";

        protected override void InitializeGNPC()
        {
            maxHealth = InitialCorpse.HasValue ? 8f : 50f;
            deathCreatesRagdoll = false;
            path = new NavMeshPath();
            agent = GetComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>();
            if (animator != null)
            {
                modelOrigin = animator.transform.localPosition;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.gameObject.AddComponent<HGruntAnimationEvents>().Owner = this;
                hasAimPitch = animator.parameters.Any(parameter => parameter.nameHash == AimPitch);
                if (animator.runtimeAnimatorController != null)
                    foreach (var clip in animator.runtimeAnimatorController.animationClips)
                        lengths[ClipKey(clip.name)] = clip.length;
                var bones = animator.GetComponentsInChildren<Transform>(true);
                head = bones.FirstOrDefault(b => b.name == "Bip01 Head");
                hand = bones.FirstOrDefault(b => b.name == "Bip01 R Hand");
                muzzle = bones.FirstOrDefault(b => b.name == (Weapons == Loadout.Shotgun ? "HGruntShotgunMuzzle" : "HGruntMp5Muzzle"));
                launcherMuzzle = bones.FirstOrDefault(b => b.name == "HGruntLauncherMuzzle");
                ConfigureBodyGroups();
            }
            ammo = ClipSize;
            nextGrenade = Time.time + 1f;
            nextSpeech = Time.time + Random.Range(4f, 9f);
            InitializeAudio();
            if (InitialCorpse is CorpsePose pose)
            {
                isDangerous = false;
                if (!CorpseHasWeapon) HideWeapon();
                Begin(Schedule.Dead, pose == CorpsePose.Stomach ? "deadstomach" : pose == CorpsePose.Side ? "deadside" : "deadsitting");
            }
            else if (schedule != Schedule.Repel)
            {
                BindAgent();
                Begin(Schedule.Idle, "idle1");
            }
            else Play("repel_repel");
            base.InitializeGNPC();
        }

        private void BindAgent()
        {
            if (agent == null || OnMesh) return;
            bool found = NavMesh.SamplePosition(transform.position, out var hit, 2.5f, Filter);
            if (!found) return;
            agent.enabled = false;
            transform.position = hit.position;
            agent.updatePosition = true;
            agent.updateRotation = false;
            agent.enabled = true;
            if (OnMesh) agent.isStopped = true;
        }

        private static Vector3 Flat(Vector3 direction) => Vector3.ProjectOnPlane(direction, Vector3.up);
        private static string ClipKey(string name)
        {
            const string prefix = "hgrunt.qc_skeleton_";
            const string suffix = "Action";
            return name.StartsWith(prefix, StringComparison.Ordinal) && name.EndsWith(suffix, StringComparison.Ordinal)
                ? name.Substring(prefix.Length, name.Length - prefix.Length - suffix.Length) : name;
        }
        public override Vector3 EyePosition() => head != null ? head.position : transform.position + Vector3.up * 1.42f;
        private Vector3 GunPosition => muzzle != null ? muzzle.position :
            (hand != null ? hand.position : transform.position + Vector3.up * (crouched ? .85f : 1.35f)) + transform.forward * .42f;

        private bool IsHostile(Transform target)
        {
            if (!AGrunt.IsAlive(target) || target == transform) return false;
            return !target.TryGetComponent<GNPC>(out var npc) || npc.NpcClass != NpcClass && npc is not Hornet;
        }

        private RaycastHit Trace(Vector3 from, Vector3 to)
        {
            Vector3 ray = to - from;
            float nearest = ray.magnitude;
            RaycastHit result = default;
            if (nearest < .001f) return result;
            foreach (var hit in Physics.RaycastAll(from, ray / nearest, nearest, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= nearest || hit.transform.IsChildOf(transform)) continue;
                nearest = hit.distance;
                result = hit;
            }
            return result;
        }

        private bool ClearShot(Vector3 from, Transform target)
        {
            var hit = Trace(from, AGrunt.AimPoint(target));
            return hit.collider == null || AGrunt.HitTarget(hit.collider) == target;
        }

        public override bool CanSee(Transform target) => IsHostile(target) && ClearShot(EyePosition(), target);

        public override Transform Look()
        {
            Transform closest = null;
            float distance = FireRange * FireRange;
            Consider(GlobalGorillaTransform);
            foreach (var npc in GNPC.TargetableNPCs)
                if (npc != null) Consider(npc.transform);
            if (GlobalPlayerManager.Instance != null)
                foreach (var rig in GlobalPlayerManager.Instance.ActiveRigs)
                    if (rig != null && !rig.isLocal && rig.headMesh != null) Consider(rig.headMesh.transform);
            return closest;

            void Consider(Transform candidate)
            {
                if (!IsHostile(candidate)) return;
                Vector3 delta = candidate.position - transform.position;
                float range = delta.sqrMagnitude;
                if (range >= distance || Vector3.Dot(transform.forward, Flat(delta).normalized) < .2f || !CanSee(candidate)) return;
                closest = candidate;
                distance = range;
            }
        }

        private IEnumerable<HGrunt> Squadmates() => Plugin.SpawnedGNPCs_GNPCType.OfType<HGrunt>().Where(grunt =>
            grunt != this && grunt != null && !grunt.IsDead && (grunt.transform.position - transform.position).sqrMagnitude < SquadRange * SquadRange);

        public void Alert(Transform target)
        {
            if (!IsHostile(target) || target == enemy) return;
            enemy = target;
            lastSeen = AGrunt.AimPoint(target);
            seenAt = Time.time;
            newEnemy = true;
        }

        protected override void Think()
        {
            SetNextThink(.12f);
            float now = Time.time;
            if (schedule == Schedule.Repel)
            {
                ThinkRepel(now);
                return;
            }
            if (!OnMesh && now >= nextBind)
            {
                nextBind = now + 1f;
                BindAgent();
            }
            if (schedule == Schedule.Dead) return;

            if (now >= until && TryAvoidDanger()) return;
            if ((schedule == Schedule.Cover || schedule == Schedule.CoverAndReload) && moving)
            {
                if (now < coverDeadline && OnMesh && (agent.pathPending || agent.hasPath && agent.remainingDistance > .3f)) return;
                if (schedule == Schedule.CoverAndReload) Reload();
                else Begin(Schedule.WaitInCover, "crouching_wait", delay: .7f);
                return;
            }
            if (!IsHostile(enemy))
            {
                bool killedEnemy = enemy != null;
                enemy = null;
                Alert(Look());
                if (enemy == null)
                {
                    if (now < until) return;
                    if (killedEnemy) Begin(Schedule.Victory, "victorydance", true);
                    else if (schedule != Schedule.Idle) Begin(Schedule.Idle, "idle1");
                    IdleSpeech(now);
                    return;
                }
            }

            bool visible = CanSee(enemy);
            if (visible)
            {
                reacquired |= now - seenAt > 5f;
                seenAt = now;
                lastSeen = AGrunt.AimPoint(enemy);
            }
            if (now < until) return;
            if (!visible && now - seenAt > 8f)
            {
                enemy = null;
                Begin(Schedule.WaitInCover, "crouching_wait", delay: 1f);
                Speak("HG_TAUNT");
                return;
            }
            float range = Flat(lastSeen - transform.position).magnitude;
            bool fire = visible && range <= FireRange && ClearShot(GunPosition, enemy);
            if (newEnemy)
            {
                newEnemy = false;
                var mates = Squadmates().ToArray();
                bool leading = !mates.Any(grunt => grunt.enemy == enemy);
                foreach (var grunt in mates) grunt.Alert(enemy);
                if (!leading && TakeCover(lastSeen, false)) return;
                Speak(enemy == GlobalGorillaTransform ? "HG_ALERT" : "HG_MONST");
                if (fire && ammo > 0)
                {
                    bursts = 3;
                    Begin(Schedule.Signal, "advance_signal", true);
                    return;
                }
            }

            if (ammo == 0)
            {
                if (!TakeCover(lastSeen, true)) Reload();
                return;
            }
            if (hurt)
            {
                hurt = false;
                if (Random.value < .9f)
                {
                    if (range > 5.5f && range < 10f && TryDropGrenade()) return;
                    if (TakeCover(lastSeen, false)) return;
                }
                Begin(Schedule.Flinch, "smflinch", true);
                return;
            }
            if (visible && range <= KickRange && !enemy.TryGetComponent<Hornet>(out _))
            {
                Begin(Schedule.Kick, "frontkick", true);
                return;
            }
            bool engage = Squadmates().Count(grunt => grunt.enemy == enemy &&
                (grunt.schedule == Schedule.Shoot || grunt.schedule == Schedule.Suppress)) < 2;
            if ((!fire || !engage || Weapons == Loadout.GrenadeLauncher) && TryGrenade(range)) return;
            if (fire && engage)
            {
                if (reacquired)
                {
                    reacquired = false;
                    Speak("HG_ALERT");
                    Begin(Schedule.Signal, "flank_signal", true);
                    return;
                }
                Shoot(bursts > 0);
                return;
            }
            if (fire && TakeCover(lastSeen, false)) return;
            if (now >= nextPath)
            {
                nextPath = now + .4f;
                if (!EstablishFire()) Begin(Schedule.WaitInCover, "combatidle", delay: .7f);
            }
        }

        private bool EstablishFire()
        {
            Vector3 away = Flat(transform.position - lastSeen).normalized;
            if (away == Vector3.zero) away = -transform.forward;
            for (int i = 0; i < 9; i++)
            {
                float angle = i == 0 ? 0f : ((i + 1) / 2) * 36f * (i % 2 == 0 ? -1f : 1f);
                Vector3 candidate = lastSeen + Quaternion.AngleAxis(angle, Vector3.up) * away * (i == 0 ? 1.25f : 3.5f);
                if (!TryPath(candidate, out var goal) || !ClearShot(goal + Vector3.up * 1.32f, enemy)) continue;
                if (!moving) Speak("HG_CHARGE");
                return Move(Schedule.EstablishFire, goal, Flat(goal - transform.position).sqrMagnitude > 9f, .45f);
            }
            return TryPath(lastSeen, out var fallback) && Move(Schedule.EstablishFire, fallback, true, .65f);
        }

        private bool TakeCover(Vector3 threat, bool reload)
        {
            Vector3 away = Flat(transform.position - threat).normalized;
            if (away == Vector3.zero) away = -transform.forward;
            for (int i = 0; i < 12; i++)
            {
                float angle = ((i + 1) / 2) * 25f * (i % 2 == 0 ? -1f : 1f);
                Vector3 candidate = transform.position + Quaternion.AngleAxis(angle, Vector3.up) * away * (i < 6 ? 3f : 5f);
                if (!TryPath(candidate, out var goal)) continue;
                if (Trace(threat, goal + Vector3.up * 1.1f).collider == null) continue;
                Speak("HG_COVER");
                return Move(reload ? Schedule.CoverAndReload : Schedule.Cover, goal, true, .2f);
            }
            return false;
        }

        private bool TryPath(Vector3 candidate, out Vector3 goal)
        {
            goal = default;
            if (!OnMesh || !NavMesh.SamplePosition(candidate, out var hit, 1.75f, Filter)) return false;
            goal = hit.position;
            return Flat(goal - transform.position).sqrMagnitude > .25f && agent.CalculatePath(goal, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        private bool Move(Schedule next, Vector3 goal, bool run, float stoppingDistance)
        {
            if (!OnMesh) return false;
            if (!moving || (destination - goal).sqrMagnitude > .35f)
            {
                if (!agent.SetPath(path)) return false;
                destination = goal;
            }
            agent.isStopped = false;
            agent.stoppingDistance = stoppingDistance;
            agent.speed = (run ? RunSpeed : WalkSpeed) * (CurrentHealth <= 20f ? .65f : 1f);
            if (next == Schedule.Cover || next == Schedule.CoverAndReload)
                coverDeadline = Time.time + CoverTravelTimeout;
            schedule = next;
            moving = true;
            running = run;
            return true;
        }

        private void StopMoving()
        {
            moving = false;
            if (!OnMesh) return;
            agent.isStopped = true;
            agent.ResetPath();
            agent.nextPosition = transform.position;
        }

        protected internal override bool UsesNativePossessedGait => true;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => (sprint ? RunSpeed : WalkSpeed) * (CurrentHealth <= 20f ? .65f : 1f);

        protected internal override void UpdatePossessedMotion(Vector3 localVelocity)
        {
            if (!OnMesh || Time.time < possessedAnimationUntil) return;
            bool sprint = agent.speed > PossessedGroundSpeed(agent.speed, false) + .01f;
            Play(localVelocity.sqrMagnitude <= .01f ? "combatidle" : CurrentHealth <= 20f ? sprint ? "limpingrun" : "limpingwalk" : sprint ? "run" : "walk1");
        }

        private Vector3 possessedAim;
        protected internal override bool PossessedMovementLocked => Time.time < possessedAnimationUntil;
        private float possessedAnimationUntil;

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isBeingMindControlled) return;
            if (isDead || schedule == Schedule.Repel) return;
            if (!canThink)
            {
                if (moving) StopMoving();
                return;
            }
            Vector3 facing = enemy != null ? Flat(lastSeen - transform.position) : Vector3.zero;
            if (moving && OnMesh)
            {
                facing = Flat(agent.desiredVelocity);
                if (facing.sqrMagnitude < .01f && agent.hasPath)
                    facing = Flat(agent.steeringTarget - agent.nextPosition);
                string clip = CurrentHealth <= 20f ? running ? "limpingrun" : "limpingwalk" : running ? "run" : "walk1";
                if (facing.sqrMagnitude > .01f)
                {
                    float turn = Vector3.SignedAngle(transform.forward, facing, Vector3.up);
                    if (Mathf.Abs(turn) >= 75f && Time.time >= nextTurn)
                    {
                        Play(turn > 0f ? "180R" : "180L", true);
                        nextTurn = Time.time + .55f;
                    }
                }
                if (Time.time >= nextTurn && (agent.velocity.sqrMagnitude > .025f || agent.pathPending))
                {
                    Play(clip);
                }
                else if (Time.time >= nextTurn) Play("combatidle");
            }
            if (facing.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing),
                    (moving ? 260f : 210f) * Time.fixedDeltaTime);
        }

        private void Begin(Schedule next, string clip, bool timed = false, float delay = 0f)
        {
            schedule = next;
            HandleStateChange();
            until = Time.time + (timed && lengths.TryGetValue(clip, out float length) ? length : timed ? .7f : delay);
            Play(clip, true);
        }

        private void LateUpdate()
        {
            if (IsBarnacleCaptive || animator == null || animator.transform.parent == null || schedule == Schedule.Dead) return;
            if (schedule == Schedule.Repel)
            {
                FlushShots();
                return;
            }
            float offset = 0f;
            if (OnMesh)
            {
                Vector3 position = transform.position;
                int hits = Physics.RaycastNonAlloc(position + Vector3.up * .28f, Vector3.down, groundHits, .6f,
                    groundLayer, QueryTriggerInteraction.Ignore);
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < hits; i++)
                {
                    var hit = groundHits[i];
                    if (hit.distance >= nearest || hit.normal.y < .55f || hit.transform.IsChildOf(transform) ||
                        AGrunt.HitTarget(hit.collider) != null) continue;
                    nearest = hit.distance;
                    offset = Mathf.Clamp(hit.point.y - position.y, -.18f, .12f);
                }
            }
            groundOffset = Mathf.SmoothDamp(groundOffset, offset, ref groundOffsetVelocity, .055f);
            animator.transform.localPosition = modelOrigin +
                animator.transform.parent.InverseTransformVector(Vector3.up * groundOffset);
            FlushShots();
        }

        private void Play(string clip, bool restart = false)
        {
            if (!restart && sequence == clip) return;
            sequence = clip;
            firedShots = pendingShots = 0;
            if (animator == null || animator.runtimeAnimatorController == null) return;
            int state = Animator.StringToHash("Base Layer." + clip);
            if (animator.HasState(0, state)) animator.CrossFadeInFixedTime(state, .07f, 0, 0f);
        }

        protected override void HandleStateChange() => StopMoving();
        public override string GetCurrentState() => schedule.ToString();
        public override void HandleForceChangeState(string newState)
        {
            if (isDead || !Enum.TryParse(newState, true, out Schedule requested)) return;
            switch (requested)
            {
                case Schedule.Idle: enemy = null; Begin(Schedule.Idle, "idle1"); break;
                case Schedule.Reload: Reload(); break;
                case Schedule.Flinch: Begin(Schedule.Flinch, "smflinch", true); break;
                case Schedule.Victory: Begin(Schedule.Victory, "victorydance", true); break;
                default: Alert(Look()); until = 0f; break;
            }
        }

        private const string AudioRoot = "assets/bundledassets/gphys/audio/hgrunt/";
        private const string ModelRoot = "assets/bundledassets/gphys/models/betterhgrunt/";
        private const string AttackerName = "Human Grunt";
        private static readonly string[] HeadGroups = { "grunthead", "commanderhead", "m203_head", "shotgunhead" };
        private static float radioReady;
        private AudioSource voice, effects;
        private AudioClip[] gunSounds, pains, deaths, steps;
        private AudioClip reload, shotgun, launcher;
        private Material muzzleFlash, ropeMaterial;
        private Renderer[] heldWeapons = Array.Empty<Renderer>();
        private Transform grenadeEnemy;
        private Vector3 grenadeTarget;
        private readonly HashSet<ScentManager.Scent> reactedDangers = new HashSet<ScentManager.Scent>();
        private bool dropGrenade, droppedWeapon, helmet, headshot;
        private float painReady;

        private void ConfigureBodyGroups()
        {
            var renderers = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var weapons = renderers.Where(r => r.name.StartsWith("gunreference", StringComparison.OrdinalIgnoreCase)).ToArray();
            foreach (var weapon in weapons)
                weapon.enabled = weapon.name == (Weapons == Loadout.Shotgun ? "gunreference(shotgun)" : "gunreference");
            if (Weapons == Loadout.Mp5)
            {
                var renderer = weapons.FirstOrDefault(weapon => weapon.enabled);
                var mesh = Plugin.Instance.LoadAsset<Mesh>(ModelRoot + "hgrunt mp5.asset");
                if (renderer != null && mesh != null)
                {
                    renderer.sharedMesh = mesh;
                    renderer.sharedMaterials = renderer.sharedMaterials.Take(1).ToArray();
                }
            }
            heldWeapons = weapons.Where(r => r.enabled).Cast<Renderer>().ToArray();

            string chosen = Commander ? "commanderhead" : InitialCorpse.HasValue ? "grunthead" : HeadGroups[Random.Range(0, HeadGroups.Length)];
            bool darkSkin = chosen switch
            {
                "commanderhead" => false, // face2 and headside use the light skin textures.
                "m203_head" => true,      // headmap uses the dark skin texture.
                _ => Random.value >= .5f
            };
            Material arm = null, handMaterial = null, helmetMaterial = null;
            if (darkSkin)
            {
                arm = Plugin.Instance.LoadAsset<Material>(ModelRoot + "newarm.bmp dark.mat");
                handMaterial = Plugin.Instance.LoadAsset<Material>(ModelRoot + "handback.bmp dark.mat");
                helmetMaterial = Plugin.Instance.LoadAsset<Material>(ModelRoot + "helmet.bmp dark.mat");
                darkSkin = arm != null && handMaterial != null && helmetMaterial != null;
                if (!darkSkin && chosen == "m203_head")
                    chosen = "grunthead";
            }

            foreach (var renderer in renderers)
                if (Array.IndexOf(HeadGroups, renderer.name) >= 0)
                    renderer.enabled = renderer.name == chosen;
            helmet = chosen == "grunthead";

            if (!darkSkin) return;
            foreach (var renderer in renderers)
            {
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var replacement = materials[i]?.name.ToLowerInvariant() switch
                    {
                        "newarm.bmp" => arm,
                        "handback.bmp" => handMaterial,
                        "helmet.bmp" => helmetMaterial,
                        _ => null
                    };
                    if (replacement == null) continue;
                    materials[i] = replacement;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        private void InitializeAudio()
        {
            effects = GetComponent<AudioSource>();
            if (effects == null) effects = gameObject.AddComponent<AudioSource>();
            effects.spatialBlend = 1f;
            voice = gameObject.AddEmitter();
            voice.spatialBlend = 1f;
            voice.minDistance = 2f;
            voice.maxDistance = 45f;
            gunSounds = Clips("gr_mgun", 3);
            pains = Clips("gr_pain", 5);
            deaths = Clips("gr_die", 3);
            steps = Clips("gr_step", 4);
            reload = Clip("gr_reload1");
            shotgun = Clip("sbarrel1");
            launcher = Clip("glauncher");
            muzzleFlash = Plugin.Instance.LoadAsset<Material>("assets/bundledassets/gphys/models/betteragrunt/agrunt_muzzleflash.mat");
        }

        private static AudioClip Clip(string name) => Plugin.Instance.LoadAsset<AudioClip>(AudioRoot + name + ".wav");
        private static AudioClip[] Clips(string stem, int count) => Enumerable.Range(1, count).Select(i => Clip(stem + i)).Where(c => c != null).ToArray();
        private void Sound(AudioClip clip, float volume = 1f) { if (clip != null && effects != null) effects.PlayOneShot(clip, volume); }
        private void Sound(AudioClip[] clips, float volume = 1f) { if (clips != null && clips.Length > 0) Sound(clips[Random.Range(0, clips.Length)], volume); }

        private bool Speak(string group)
        {
            if (IsNetworkReplica || isDead || Time.time < radioReady || voice == null || voice.isPlaying || SentencesSystem.Instance == null) return false;
            if (!SentencesSystem.Instance.PlayRandomHGruntSentence(group, voice, out int sentence)) return false;
            GPhys.PhysNetwork.PhysNetworking.PublishNpcVoice(this, group, sentence);
            radioReady = Time.time + Random.Range(2f, 3f);
            return true;
        }

        internal override void ReplayNpcVoice(string token, float index)
        {
            if (token.StartsWith("HG_", StringComparison.Ordinal) && index is >= 0f and < 512f && index == (int)index)
                SentencesSystem.Instance?.TryPlayHGruntSentence(token, (int)index, voice);
        }

        private void IdleSpeech(float now)
        {
            if (now < nextSpeech || moving) return;
            nextSpeech = now + Random.Range(5f, 12f);
            string group = Random.value < .5f ? "HG_CHECK" : "HG_QUEST";
            var mate = Squadmates().FirstOrDefault(grunt => grunt.enemy == null && grunt.schedule == Schedule.Idle);
            if (mate != null && Speak(group))
            {
                string reply = group == "HG_CHECK" ? "HG_CLEAR" : "HG_ANSWER";
                mate.ScheduleTask(() => { if (mate.enemy == null) mate.Speak(reply); }, 3.2f);
            }
            else Speak("HG_IDLE");
        }

        private void Shoot(bool suppress)
        {
            if (suppress) bursts--;
            crouched = Random.value < .45f && ClearShot(transform.position + Vector3.up * .85f, enemy);
            string posture = crouched ? "crouching_" : "standing_";
            string weapon = Weapons == Loadout.Shotgun ? "shotgun" : "mp5";
            UpdateAimPitch(transform.position + Vector3.up * (crouched ? .75f : 1.05f));
            Begin(suppress ? Schedule.Suppress : Schedule.Shoot, posture + weapon + "_blend01", true);
        }

        private void UpdateAimPitch(Vector3 origin)
        {
            if (!hasAimPitch || !IsHostile(enemy)) return;
            Vector3 aim = AGrunt.AimPoint(enemy) - origin;
            animator.SetFloat(AimPitch, Mathf.Atan2(aim.y, Flat(aim).magnitude) * Mathf.Rad2Deg);
        }

        private void Reload()
        {
            crouched = true;
            Begin(Schedule.Reload, Weapons == Loadout.Shotgun ? "reload_shotgun" : "reload_mp5", true);
        }

        internal void HandleAnimationEvent(AnimationEvent evt)
        {
            if (IsNetworkReplica) return;
            if (evt.isFiredByAnimator)
            {
                string eventClip = ClipKey(evt.animatorClipInfo.clip.name);
                if (eventClip != sequence &&
                    (!hasAimPitch || !eventClip.EndsWith("_blend02", StringComparison.Ordinal) ||
                     eventClip.Substring(0, eventClip.Length - 2) + "01" != sequence))
                    return;
            }
            if (evt.intParameter == 11 && isDead) DropWeapon();
            if (isDead || (!canThink && !isBeingMindControlled)) return;
            if (isBeingMindControlled && evt.intParameter is not 12 && !PossessedMovementLocked) return;

            switch (evt.intParameter)
            {
                case 2 when schedule == Schedule.Reload:
                    Sound(reload);
                    ammo = ClipSize;
                    break;
                case 3 when schedule == Schedule.Kick: Kick(); break;
                case >= 4 and <= 6 when schedule == Schedule.Suppress || schedule == Schedule.Shoot || schedule == Schedule.Repel:
                    int bit = 1 << (evt.intParameter - 4);
                    if ((firedShots & bit) == 0 && (Weapons != Loadout.Shotgun || evt.intParameter == 4))
                    {
                        firedShots |= bit;
                        pendingShots |= bit;
                    }
                    break;
                case >= 7 and <= 9 when schedule == Schedule.Grenade: ThrowGrenade(evt.intParameter == 8, evt.intParameter == 9); break;
                case 12 when moving || isBeingMindControlled && OnMesh && agent.velocity.sqrMagnitude > .025f: Sound(steps, .55f); break;
            }
        }

        private void FlushShots()
        {
            int shots = pendingShots;
            pendingShots = 0;
            for (int i = 0; i < 3; i++)
                if ((shots & (1 << i)) != 0) Fire(i == 0);
        }

        private void Fire(bool firstShot)
        {
            if (ammo <= 0) return;
            Vector3 start = GunPosition;
            if (isBeingMindControlled)
            {
                if (PossessedMovementLocked) FireAlong(start, (possessedAim - start).normalized, firstShot);
                return;
            }
            if (!IsHostile(enemy)) return;
            if (!ClearShot(start, enemy)) return;
            Vector3 direction = (AGrunt.AimPoint(enemy) - start).normalized;
            if (Vector3.Dot(transform.forward, Flat(direction).normalized) < .5f) return;
            FireAlong(start, direction, firstShot);
        }

        protected internal override float PossessedAttackInterval => Weapons == Loadout.Shotgun ? .7f : .12f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (PossessedMovementLocked || reload && ammo == ClipSize) return true;
            if (reload || ammo <= 0) Reload();
            else
            {
                possessedAim = PossessionAimPoint(aim, FireRange);
                if (hasAimPitch)
                    animator.SetFloat(AimPitch, Mathf.Atan2(aim.y, Flat(aim).magnitude) * Mathf.Rad2Deg);
                string weapon = Weapons == Loadout.Shotgun ? "shotgun" : "mp5";
                Begin(Schedule.Shoot, "standing_" + weapon + "_blend01", true);
            }
            possessedAnimationUntil = until;
            return true;
        }

        private void FireAlong(Vector3 start, Vector3 direction, bool firstShot)
        {
            var shooting = ShootLibrary.Instance;
            var config = shooting?.GetBulletConfig(BulletType.Defense);
            if (config == null) return;

            bool scatter = Weapons == Loadout.Shotgun;
            if (scatter) Sound(shotgun);
            else if (firstShot) Sound(gunSounds);
            ammo--;
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gunfire, start, 1f, .25f, true);
            Vector3 barrel = muzzle != null ? muzzle.forward : direction;
            var flash = Controller.CreateSprite("HGrunt muzzle flash", muzzleFlash, start + barrel * .025f, scatter ? .34f : .23f);
            if (flash != null) Destroy(flash.gameObject, .035f);

            Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
            Vector3 up = Vector3.Cross(direction, right);
            float damageMultiplier = (scatter ? 5f : 4f) / config.damage;
            var ignored = new List<Transform> { transform };
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
                if (npc != null && npc != this && !IsHostile(npc.transform))
                    ignored.Add(npc.transform);

            for (int i = 0; i < (scatter ? 5 : 1); i++)
            {
                Vector2 spread = Random.insideUnitCircle * (scatter ? .09f : .017f);
                Vector3 shotDirection = direction + right * spread.x + up * spread.y;
                shooting.FireShot(BulletType.Defense, start, start + shotDirection, transform,
                    (hit, damage, _) => HurtRemotePlayer(hit, damage), damageMultiplier, ignored);
            }
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (PossessedMovementLocked) return true;
            possessedAim = PossessionAimPoint(aim, KickRange);
            Begin(Schedule.Kick, "frontkick", true);
            possessedAnimationUntil = until;
            return true;
        }

        private void Kick()
        {
            if (isBeingMindControlled)
            {
                var contact = Trace(WorldSpaceCenter(), possessedAim);
                var victim = contact.collider ? AGrunt.HitTarget(contact.collider) : null;
                if (victim) ApplyKick(victim, contact);
                return;
            }
            if (!IsHostile(enemy)) return;
            Vector3 end = AGrunt.AimPoint(enemy);
            if (Flat(end - transform.position).sqrMagnitude > KickRange * KickRange ||
                Vector3.Dot(transform.forward, Flat(end - transform.position).normalized) < .7f) return;
            var hit = Trace(WorldSpaceCenter(), end);
            if (hit.collider != null && AGrunt.HitTarget(hit.collider) != enemy) return;
            ApplyKick(enemy, hit);
        }

        private void ApplyKick(Transform victim, RaycastHit hit)
        {
            Hurt(victim, 10f, DamageType.Normal, hit);
            if (victim == GlobalGorillaTransform && GTHealth.Instance != null)
                GTHealth.Instance.DoLaunch(transform.forward * 7f + Vector3.up * 2.8f);
            else if (victim.TryGetComponent<Rigidbody>(out var body) && !body.isKinematic)
                body.AddForce(transform.forward * 4f + Vector3.up * 2f, ForceMode.VelocityChange);
        }

        protected internal override void HitWithPossessedMelee(GNPC target, Vector3 point, Vector3 direction) =>
            ApplyKick(target.transform, default);

        private void Hurt(Transform victim, float damage, DamageType type, RaycastHit hit)
        {
            if (victim.TryGetComponent<GNPC>(out var npc))
            {
                if (hit.collider != null) npc.TakeDamage(damage, type, hit.point, hit.normal, AttackerName);
                else npc.TakeDamage(damage, type, AttackerName);
            }
            else if (victim == GlobalGorillaTransform && GTHealth.Instance != null)
                GTHealth.Instance.Damage(damage, type, AttackerName);
            else
                RetroPlayerTargets.DamageRemote(victim, damage, AttackerName, this, type);
        }

        private void HurtRemotePlayer(Transform hit, float damage) =>
            RetroPlayerTargets.DamageRemote(hit, damage, AttackerName, this, DamageType.Bullet);

        private bool TryGrenade(float range)
        {
            if (Time.time < nextGrenade || range < 5.5f || range > 23f || moving && OnMesh && agent.velocity.sqrMagnitude > .15f) return false;
            nextGrenade = Time.time + .7f;
            bool launch = Weapons == Loadout.GrenadeLauncher;
            if ((launch ? Plugin.Instance.SMGGrenadePrefab : Plugin.Instance.GrenadePrefab) == null) return false;
            Vector3 point = lastSeen;
            var ground = Trace(point + Vector3.up * .2f, point - Vector3.up * 3.2f);
            if (ground.collider == null) return false;
            point = ground.point + Vector3.up * .18f;
            if (Squadmates().Any(grunt => (grunt.transform.position - point).sqrMagnitude < 4.5f * 4.5f)) return false;
            Vector3 origin = launch && launcherMuzzle != null ? launcherMuzzle.position : GunPosition;
            if (!GrenadeArc(origin, point, launch, out _)) return false;
            grenadeTarget = point;
            grenadeEnemy = enemy;
            dropGrenade = false;
            Begin(Schedule.Grenade, launch ? "launchgrenade" : "throwgrenade", true);
            return true;
        }

        private bool GrenadeArc(Vector3 origin, Vector3 target, bool launch, out Vector3 velocity)
        {
            float travel = Mathf.Clamp(Flat(target - origin).magnitude / (launch ? 24f : 11f), .55f, 1.85f);
            velocity = (target - origin) / travel - .5f * Physics.gravity * travel;
            Vector3 last = origin;
            for (int i = 1; i <= 8; i++)
            {
                float time = travel * i / 8f;
                Vector3 next = origin + velocity * time + .5f * Physics.gravity * time * time;
                var hit = Trace(last, next);
                if (hit.collider != null)
                    return (hit.point - target).sqrMagnitude < 2.25f &&
                        (i == 8 || launch && AGrunt.HitTarget(hit.collider) == enemy);
                last = next;
            }
            return true;
        }

        private bool TryDropGrenade()
        {
            if (!OnMesh || Weapons == Loadout.GrenadeLauncher || Time.time < nextGrenade ||
                Plugin.Instance.GrenadePrefab == null || Squadmates().Any()) return false;
            Vector3 retreat = Flat(transform.position - lastSeen).normalized;
            if (!TryPath(transform.position + retreat * 6f, out var escape)) return false;
            grenadeTarget = escape;
            dropGrenade = true;
            Begin(Schedule.Grenade, "drop_grenade", true);
            return true;
        }

        private void ThrowGrenade(bool launch, bool drop)
        {
            if (drop != dropGrenade) return;
            nextGrenade = Time.time + 6f;
            Vector3 start = launch && launcherMuzzle != null ? launcherMuzzle.position : GunPosition;
            Vector3 velocity = Vector3.zero;
            if (!drop && (!IsHostile(grenadeEnemy) || !GrenadeArc(start, grenadeTarget, launch, out velocity))) return;
            var explosive = SpawnGrenade(start, velocity, launch, drop, true);
            if (!explosive) return;
            GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "hgruntgrenade", start, velocity,
                new Vector3(launch ? 1f : 0f, drop ? 1f : 0f, 0f));
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.SmellDanger,
                drop ? start : grenadeTarget, 3f, explosive.explosionDelay, true);
            Speak("HG_THROW");
            if (launch) Sound(launcher);
            if (drop && TryPath(grenadeTarget, out var escape))
                Move(Schedule.Cover, escape, true, .2f);
        }

        private ExplosiveObject SpawnGrenade(Vector3 start, Vector3 velocity, bool launch, bool drop, bool authoritative)
        {
            var prefab = launch ? Plugin.Instance.SMGGrenadePrefab : Plugin.Instance.GrenadePrefab;
            if (prefab == null) return null;
            var grenade = Instantiate(prefab, start, Quaternion.identity);
            if (!launch) HL2Grenade.Apply(grenade);
            var explosive = grenade.GetComponent<ExplosiveObject>() ?? grenade.AddComponent<ExplosiveObject>();
            explosive.Authoritative = authoritative;
            explosive.effect = grenade.GetComponentInChildren<ParticleSystem>();
            explosive.source = grenade.GetComponentInChildren<AudioSource>();
            explosive.destructOnTouch = launch;
            explosive.explosionDelay = launch ? 5f : drop ? 3f : 3.5f;
            var defaultExplosion = ExplosionLibrary.Instance.GetExplosionData("Default");
            if (defaultExplosion != null)
                explosive.explosionData = new ExplosionLibrary.ExplosionData
                {
                    ParticlePrefab = defaultExplosion.ParticlePrefab,
                    BoomSFX = launch || HL2Grenade.ExplosionClips.Length == 0 ? defaultExplosion.BoomSFX : HL2Grenade.ExplosionClips,
                    ExplosionForce = defaultExplosion.ExplosionForce,
                    ExplosionRadius = 4.5f,
                    DamageAmount = 100f,
                    IsLethal = false
                };
            if (grenade.TryGetComponent<Rigidbody>(out var body))
            {
                foreach (var collider in grenade.GetComponentsInChildren<Collider>())
                    foreach (var own in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(collider, own);
                body.velocity = velocity;
            }
            return explosive;
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            if (effect != "hgruntgrenade" || direction.sqrMagnitude > 10000f) return;
            if (SpawnGrenade(point, direction, extra.x > .5f, extra.y > .5f, false) && extra.x > .5f)
                Sound(launcher);
        }

        private bool TryAvoidDanger()
        {
            if (schedule == Schedule.Cover || schedule == Schedule.CoverAndReload) return false;
            reactedDangers.RemoveWhere(scent => scent == null || scent.Duration <= 0f);
            ScentManager.Scent danger = null;
            float closest = 6f * 6f;
            foreach (var scent in ScentManager.cachedScents)
            {
                if (scent == null || scent.ScentKind != ScentManager.Scents.SmellDanger ||
                    scent.Duration <= 0f || reactedDangers.Contains(scent)) continue;
                float distance = (scent.transform.position - transform.position).sqrMagnitude;
                if (distance > closest) continue;
                closest = distance;
                danger = scent;
            }
            if (danger == null) return false;
            reactedDangers.Add(danger);
            Speak("HG_GREN");
            if (TakeCover(danger.transform.position, false)) return true;
            Vector3 away = Flat(transform.position - danger.transform.position).normalized;
            if (away == Vector3.zero) away = -transform.forward;
            return TryPath(transform.position + away * 6f, out var goal) && Move(Schedule.Cover, goal, true, .2f);
        }

        public void BeginRepel(Vector3 landing)
        {
            repelStart = transform.position;
            repelLanding = landing;
            if (agent == null) agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            StopMoving();
            if (agent != null) agent.enabled = false;
            schedule = Schedule.Repel;
            rope = gameObject.AddComponent<LineRenderer>();
            rope.positionCount = 2;
            rope.startWidth = rope.endWidth = .035f;
            var shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                ropeMaterial = new Material(shader);
                rope.sharedMaterial = ropeMaterial;
            }
            rope.startColor = rope.endColor = new Color(.3f, .28f, .22f);
        }

        private void ThinkRepel(float now)
        {
            if (!IsHostile(enemy)) Alert(Look());
            if (enemy != null && CanSee(enemy) && ammo > 0)
            {
                if (now >= repelEnd)
                {
                    string clip = "repel_shoot_blend01";
                    Play(clip, true);
                    repelEnd = now + (lengths.TryGetValue(clip, out var length) ? length : 1f);
                }
                Vector3 direction = Flat(AGrunt.AimPoint(enemy) - transform.position);
                if (direction.sqrMagnitude > .01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 22f);
            }
            else if (now >= repelEnd) Play("repel_repel");
        }

        protected override void Update()
        {
            base.Update();
            if (!isDead && canThink && (schedule is Schedule.Suppress or Schedule.Shoot || schedule == Schedule.Repel))
                UpdateAimPitch(GunPosition);
            if (schedule != Schedule.Repel || isDead || !canThink) return;
            transform.position = Vector3.MoveTowards(transform.position, repelLanding, 4f * Time.deltaTime);
            if (rope != null)
            {
                rope.SetPosition(0, repelStart + Vector3.up);
                rope.SetPosition(1, transform.position + Vector3.up * 1.35f);
            }
            if ((transform.position - repelLanding).sqrMagnitude > .0025f) return;
            if (rope != null) Destroy(rope);
            BindAgent();
            Begin(Schedule.Land, "repel_land", true);
        }

        private bool NearHead(Vector3 point) => head != null && (point - head.position).sqrMagnitude < .21f * .21f;
        internal bool HelmetHit(Vector3 point) => helmet && NearHead(point);

        public override void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal)
        {
            headshot = NearHead(point);
            if (HelmetHit(point) && (type == DamageType.Bullet || type == DamageType.Slash)) damage = Mathf.Max(.01f, damage - 20f);
            base.TakeDamage(damage, type, point, normal);
            headshot = false;
        }

        protected override void OnTakeDamage(float damage)
        {
            if (IsBarnacleCaptive || damage <= .01f || CurrentHealth <= 0f) return;
            hurt = true;
            if (Time.time < painReady) return;
            painReady = Time.time + 1f;
            Sound(pains);
        }

        private void DropWeapon()
        {
            if (droppedWeapon) return;
            droppedWeapon = true;
            HideWeapon();
        }

        private void HideWeapon()
        {
            foreach (var renderer in heldWeapons) if (renderer != null) renderer.enabled = false;
        }

        protected override void OnDie()
        {
            if (InitialCorpse.HasValue)
            {
                Gib();
                return;
            }
            if (rope != null) Destroy(rope);
            if (voice != null) voice.enabled = false;
            Sound(deaths);
            string clip = schedule == Schedule.Repel ? "repel_die" : headshot ? "dieheadshot" : Random.value < .5f ? "diesimple" : "dieforward";
            Begin(Schedule.Dead, clip, true);
            if (agent != null) agent.enabled = false;
            if (TryGetComponent<Collider>(out var hull)) hull.enabled = false;
            Destroy(gameObject, 25f);
        }

        public override void Gib()
        {
            DropWeapon();
            base.Gib();
        }

        protected override void OnDestroy()
        {
            if (ropeMaterial != null) Destroy(ropeMaterial);
            base.OnDestroy();
        }
    }

    internal sealed class HGruntAnimationEvents : MonoBehaviour
    {
        internal HGrunt Owner;
        public void HGruntEvent(AnimationEvent evt) => Owner?.HandleAnimationEvent(evt);
    }
}
