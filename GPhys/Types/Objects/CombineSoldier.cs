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
using GPhys.Types.Objects.BossNPCs;
using GPhys.Types.Objects.FlyingNPCs;
using GPhys.Types.Studio;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public sealed class CombineSoldier : GActor
    {
        public enum WeaponType { Smg1, Ar2, Shotgun }
        public enum ModelType { Soldier, PrisonGuard, Elite }
        public enum Variant { StandardSoldier, Shotgunner, PrisonGuard, Elite, Rifleman, PrisonRifleman, PrisonShotgunner }
        public enum ScheduleType
        {
            Idle, Alert, SignalSuppress, Suppress, RangeAttack, EnterOverwatch, Overwatch, WaitInCover,
            PressAttack, EstablishLineOfFire, Assault, TakeCover, Flank, HideAndReload, MoveToMelee, MeleeAttack,
            ThrowGrenade, AltFire, Repel
        }

        sealed class WeaponState
        {
            public WeaponType Kind;
            public string ClassName;
            public int Clip, MaxClip, ReserveClips;
            public float FireRate, Damage, Spread, Range;
            public int MinBurst, MaxBurst, Pellets;
            public GameObject Model;
            public Transform Muzzle;
            public SkinnedMeshRenderer[] Renderers;
        }

        sealed class SquadSlots
        {
            public CombineSoldier First, Second, Overwatch;
            public float FirstUntil, SecondUntil, OverwatchUntil;
        }

        const float SoldierHealth = 50f;
        const float GuardHealth = 70f;
        const float SimpleHealth = 30f;
        const float SquadRange = 20f;
        const int MaxSquadMembers = 4;
        const float EnemyMemory = 6f;
        const float CloseAwareness = 3f;
        const float MeleeRange = 64f * HU;
        const float MeleeHitRadius = 28f * HU + .25f;
        const float MeleeMinDot = .7f;
        const float ShotgunMeleeFallback = 7f;
        const float GrenadeMinRange = 3f;
        const float GrenadeMaxRange = 20f;
        const float GrenadeCooldown = 6f;
        const float GrenadeSquadDefer = 5f;
        const float GrenadeFuse = 3.5f;
        const float GrenadeSpeed = 11f;
        const float AltFireCharge = .8f;
        const float AltFireCooldown = 10f;
        const float RepelSpeed = 4f;

        static readonly List<CombineSoldier> soldiers = new();
        static readonly Dictionary<Squad, SquadSlots> squadSlots = new();
        static readonly Dictionary<string, AudioClip> optionalSounds = new();
        static readonly string[] WalkLeft = { "combine_tile1", "combine_tile2" };
        static readonly string[] WalkRight = { "combine_tile3", "combine_tile4" };
        static readonly string[] RunLeft = { "combine_gear1", "combine_gear3", "combine_gear5" };
        static readonly string[] RunRight = { "combine_gear2", "combine_gear4", "combine_gear6" };
        static readonly string[] PainLines = { "COMBINE_PAIN", "COMBINE_PAIN" };
        static readonly string[] KickLines = { "COMBINE_KICK" };

        public WeaponType StartWeapon = WeaponType.Smg1;
        public ModelType StartModel = ModelType.Soldier;
        public bool WeaponDrawn;
        public bool Simple;
        public bool AllowChatter = true;
        public bool LookEnabled = true;
        public bool Patrolling;
        public int SmgClips = 5;
        public int Ar2Clips = 4;
        public int ShotgunClips = 4;
        public int Grenades = 2;

        protected Transform enemy;
        protected Vector3 lastSeen;
        protected float lastContact = -100f;
        protected float lastEnemyTime = -100f;
        protected bool hasLastSeen;

        WeaponState weapon;
        AudioSource radioVoice;
        AudioSource chirpSource;
        AudioSource stepSource;
        ScheduleType schedule = ScheduleType.Idle;
        float scheduleStart, scheduleUntil, signalFireAt;
        float nextSight, nextSquadSearch, nextPath, nextIdleChatter, nextPainSound, nextLostSound, nextLeaderCall, nextAlertSound, nextSchedule;
        float nextMeleeAttack, bashHitTime, nextCoverCheck, lastDamageTime = -100f, nextShot, nextBurst;
        float radioReady, nextGlobalRadio, queuedUntil;
        float reloadDone, coverUntil, recentDamage;
        int burstLeft;
        bool reloading, inCover, outOfAmmoSpoken, bashPending, heavyPainPlayed, lightPainPlayed, heavyCoverSpoken;
        bool hasOverwatchSlot, hasFlankGoal;
        Vector3 flankGoal;
        string queuedRadio;
        int queuedPriority;
        float nextGrenade, grenadeFireAt, nextAltFire, altFireFireAt;
        bool grenadePending, altFirePending, altFireFired, repelling;
        Vector3 grenadeTarget, grenadeVelocity, altFireTarget, repelStart, repelLanding;
        LineRenderer rope;
        Material ropeMaterial;

        public bool HasWeapon => weapon != null;
        public bool IsElite => StartModel == ModelType.Elite;
        public Variant SpawnVariant { get; private set; } = Variant.StandardSoldier;
        public int GrenadeThrows { get; private set; }
        public int AltFires { get; private set; }
        public bool IsRepelling => repelling;
        public ExplosiveObject LastGrenade { get; private set; }
        public WeaponType CurrentWeapon => weapon != null ? weapon.Kind : StartWeapon;
        public ModelType CurrentModel => StartModel;
        public int CurrentClip => weapon != null ? weapon.Clip : 0;
        public int ReserveClips => weapon != null ? weapon.ReserveClips : 0;
        public bool IsReloading => reloading;
        public bool InCover => inCover;
        public bool HasAttackSlot { get; private set; }
        public bool HasOverwatchSlot => hasOverwatchSlot;
        public ScheduleType CurrentSchedule => schedule;
        public string ScheduleName => schedule.ToString();
        public string LastVoiceGroup { get; private set; }
        public int RadioChirps { get; private set; }
        public int VoiceCalls { get; private set; }
        public int ShotsFired { get; private set; }
        public int BashHits { get; private set; }
        public float KickDamage => StartModel == ModelType.PrisonGuard || StartModel == ModelType.Elite ? 15f : 10f;
        public override string NpcClass => "Combine";
        public override string FaceName
        {
            get
            {
                if (StartModel == ModelType.Elite) return "CombineEliteFace";
                if (StartModel == ModelType.PrisonGuard)
                    return StartWeapon == WeaponType.Shotgun ? "CombinePrisonGuardShotgunFace" : "CombinePrisonGuardFace";
                return StartWeapon == WeaponType.Shotgun ? "CombineSoldierShotgunFace" : "CombineSoldierFace";
            }
        }
        public override string LibraryName => "CombineSoldierAnims";

        protected override void InitializeGNPC()
        {
            maxHealth = Simple ? SimpleHealth : StartModel == ModelType.PrisonGuard || StartModel == ModelType.Elite ? GuardHealth : SoldierHealth;
            isCombine = true;
            isDangerous = true;
            base.InitializeGNPC();
            currentHealth = maxHealth;
            soldiers.Add(this);
            nextIdleChatter = Time.time + Random.Range(4f, 9f);
            ResetThinkTimers();
        }

        void ResetThinkTimers()
        {
            nextSight = Time.time;
            nextSquadSearch = Time.time;
            nextPath = Time.time;
            nextShot = Time.time;
            nextBurst = Time.time;
            nextMeleeAttack = Time.time;
            nextSchedule = Time.time;
            nextGrenade = Time.time + 1f;
            nextAltFire = Time.time;
        }

        public void ApplyVariant(Variant variant)
        {
            SpawnVariant = variant;
            switch (variant)
            {
                case Variant.Rifleman:
                case Variant.PrisonRifleman:
                    StartWeapon = WeaponType.Ar2;
                    StartModel = variant == Variant.Rifleman ? ModelType.Soldier : ModelType.PrisonGuard;
                    Grenades = 2;
                    break;
                case Variant.PrisonShotgunner:
                case Variant.Shotgunner:
                    StartWeapon = WeaponType.Shotgun;
                    StartModel = variant == Variant.Shotgunner ? ModelType.Soldier : ModelType.PrisonGuard;
                    Grenades = 1;
                    break;
                case Variant.PrisonGuard:
                    StartWeapon = WeaponType.Smg1;
                    StartModel = ModelType.PrisonGuard;
                    Grenades = 2;
                    break;
                case Variant.Elite:
                    StartWeapon = WeaponType.Ar2;
                    StartModel = ModelType.Elite;
                    Grenades = 1;
                    break;
                default:
                    StartWeapon = WeaponType.Smg1;
                    StartModel = ModelType.Soldier;
                    Grenades = 2;
                    break;
            }
            if (!Actor) return;
            maxHealth = Simple ? SimpleHealth : StartModel == ModelType.PrisonGuard || StartModel == ModelType.Elite ? GuardHealth : SoldierHealth;
            if (currentHealth > maxHealth || currentHealth <= 0f) currentHealth = maxHealth;
            if (weapon == null || weapon.Kind != StartWeapon) BuildWeapon(StartWeapon);
            ApplyWeaponVisibility();
            PublishAppearance();
        }

        protected override void OnBodyBuilt()
        {
            base.OnBodyBuilt();
            EnsureVoice();
            EnsureStepSource();
            if (!IsNetworkReplica) WeaponDrawn = true;
            BuildWeapon(StartWeapon);
            ApplyWeaponVisibility();
        }

        protected override void OnDestroy()
        {
            soldiers.Remove(this);
            ReleaseTacticalSlot();
            CleanupRope();
            var squad = currentSquad;
            if (squad != null && squad.NumMembers == 0) squadSlots.Remove(squad);
            base.OnDestroy();
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse(newState, true, out ScheduleType forced))
            {
                SetSchedule(forced, Time.time);
                return;
            }
            base.HandleForceChangeState(newState);
        }

        void DrawWeapon()
        {
            if (!WeaponDrawn) SetWeaponDrawn(true);
        }

        public void SetWeaponDrawn(bool drawn)
        {
            if (WeaponDrawn == drawn) return;
            WeaponDrawn = drawn;
            ApplyWeaponVisibility();
            PublishAppearance();
        }

        void BuildWeapon(WeaponType kind)
        {
            if (weapon?.Model) Destroy(weapon.Model);
            weapon = kind switch
            {
                WeaponType.Ar2 => new WeaponState
                {
                    Kind = kind, ClassName = "weapon_ar2", MaxClip = 30, FireRate = .1f, Damage = 3f, Spread = 4f,
                    Range = 1800f * HU, MinBurst = 2, MaxBurst = 5, Pellets = 1
                },
                WeaponType.Shotgun => new WeaponState
                {
                    Kind = kind, ClassName = "weapon_shotgun", MaxClip = 6, FireRate = 1.05f, Damage = 3f, Spread = 9f,
                    Range = 1000f * HU, MinBurst = 1, MaxBurst = 1, Pellets = 8
                },
                _ => new WeaponState
                {
                    Kind = kind, ClassName = "weapon_smg1", MaxClip = 45, FireRate = .075f, Damage = 3f, Spread = 6f,
                    Range = 1400f * HU, MinBurst = 3, MaxBurst = 8, Pellets = 1
                },
            };
            weapon.ReserveClips = kind == WeaponType.Smg1 ? SmgClips : kind == WeaponType.Ar2 ? Ar2Clips : ShotgunClips;
            weapon.Clip = weapon.MaxClip;
            burstLeft = 0;
            nextShot = Time.time;
            nextBurst = Time.time;
            reloading = false;
            bashPending = false;
            outOfAmmoSpoken = false;
            recentDamage = 0f;
            if (Actor && Actor.Rig) AttachWeaponModel(weapon);
        }

        void AttachWeaponModel(WeaponState state)
        {
            if (!Actor || !Actor.Rig || state == null) return;
            const string joint = "ValveBiped.Bip01_R_Hand";
            string key = state.Kind switch
            {
                WeaponType.Ar2 => "cit_prop_w_irifle",
                WeaponType.Shotgun => "cit_prop_w_shotgun",
                _ => "cit_prop_w_smg1",
            };
            var hand = Actor.Rig.Bone(joint);
            var asset = StudioAssets.Face(key);
            if (!hand || asset == null) return;
            int index = Array.FindIndex(asset.Bones, bone => string.Equals(bone.name, joint, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
                index = Array.FindIndex(asset.Bones, bone => bone.name != null &&
                    bone.name.EndsWith("Bip01_R_Hand", StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                Log.Warn("CombineSoldier prop or joint unavailable: " + key);
                return;
            }
            var rig = asset.Build(hand);
            var bind = asset.Bones[index].bindPose;
            rig.transform.SetLocalPositionAndRotation(bind.GetColumn(3), bind.rotation);
            foreach (var renderer in rig.Renderers) renderer.localBounds = renderer.sharedMesh.bounds;
            foreach (var child in rig.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = gameObject.layer;
            state.Muzzle = FindMuzzle(rig);
            state.Model = rig.gameObject;
            state.Renderers = rig.Renderers;
        }

        static Transform FindMuzzle(StudioRig rig)
        {
            if (rig == null) return null;
            Transform muzzle = rig.Bone("muzzle") ?? rig.Bone("ValveBiped.GunControl_muzzle") ?? rig.Bone("Muzzle");
            if (muzzle) return muzzle;
            foreach (var t in rig.GetComponentsInChildren<Transform>(true))
                if (t.name.IndexOf("muzzle", StringComparison.OrdinalIgnoreCase) >= 0) return t;
            return null;
        }

        void ApplyWeaponVisibility()
        {
            if (weapon?.Model) weapon.Model.SetActive(WeaponDrawn);
        }

        void PublishAppearance()
        {
            if (IsNetworkReplica || isDead) return;
            GPhys.PhysNetwork.PhysNetworking.PublishNpcVoice(this, AppearanceToken, 0);
        }

        protected override string AppearanceToken => "app-" + (int)StartWeapon + "-" + (int)StartModel + "-" + (WeaponDrawn ? 1 : 0);

        protected override void ApplyAppearanceToken(string token)
        {
            var p = token.Split('-');
            if (p.Length < 4 || !int.TryParse(p[1], out int kind) || !int.TryParse(p[2], out int model) ||
                !int.TryParse(p[3], out int drawn)) return;
            StartWeapon = kind == (int)WeaponType.Ar2 ? WeaponType.Ar2 : kind == (int)WeaponType.Shotgun ? WeaponType.Shotgun : WeaponType.Smg1;
            StartModel = model == (int)ModelType.Elite ? ModelType.Elite : model == (int)ModelType.PrisonGuard ? ModelType.PrisonGuard : ModelType.Soldier;
            WeaponDrawn = drawn != 0;
            if (!Actor) return;
            if (weapon == null || weapon.Kind != StartWeapon) BuildWeapon(StartWeapon);
            ApplyWeaponVisibility();
        }

        Vector3 MuzzlePosition
        {
            get
            {
                if (weapon?.Muzzle) return weapon.Muzzle.position;
                if (Actor?.Rig != null)
                {
                    var hand = Actor.Rig.Bone("ValveBiped.Bip01_R_Hand");
                    if (hand) return hand.position + transform.forward * .25f;
                }
                return EyePosition() + transform.forward * .3f;
            }
        }

        Vector3 GrenadeHandPosition
        {
            get
            {
                if (Actor?.Rig != null)
                {
                    if (Actor.Rig.Attachment("lefthand", out var pos, out _)) return pos;
                    if (Actor.Rig.Attachment("anim_attachment_LH", out pos, out _)) return pos;
                    var hand = Actor.Rig.Bone("ValveBiped.Bip01_L_Hand");
                    if (hand) return hand.position;
                }
                return EyePosition() + transform.forward * .25f;
            }
        }

        protected override string IdleActivity
        {
            get
            {
                if (weapon == null || !WeaponDrawn) return "ACT_IDLE";
                if (weapon.Kind == WeaponType.Smg1)
                    return State == NpcState.Combat || State == NpcState.Alert ? "ACT_IDLE_ANGRY_SMG1" : "ACT_IDLE_SMG1";
                if (weapon.Kind == WeaponType.Shotgun)
                    return State == NpcState.Combat || State == NpcState.Alert ? "ACT_IDLE_ANGRY_SHOTGUN" : "ACT_IDLE";
                return State == NpcState.Combat || State == NpcState.Alert ? "ACT_IDLE_ANGRY" : "ACT_IDLE";
            }
        }

        protected override string WalkActivity
        {
            get
            {
                if (weapon?.Kind == WeaponType.Shotgun) return State == NpcState.Combat ? "ACT_WALK_AIM_SHOTGUN" : "ACT_WALK_AIM_SHOTGUN";
                if (State == NpcState.Combat) return "ACT_WALK_AIM_RIFLE";
                return "ACT_WALK_RIFLE";
            }
        }

        protected override string RunActivity
        {
            get
            {
                if (weapon?.Kind == WeaponType.Shotgun) return "ACT_RUN_AIM_SHOTGUN";
                if (State == NpcState.Combat) return "ACT_RUN_AIM_RIFLE";
                return "ACT_RUN_RIFLE";
            }
        }

        bool SetAnyActivity(params string[] names)
        {
            if (names == null) return false;
            foreach (var name in names)
                if (!string.IsNullOrEmpty(name) && SetActivity(name)) return true;
            return false;
        }

        bool PlayAnyActivityOnce(params string[] names)
        {
            if (names == null) return false;
            foreach (var name in names)
                if (!string.IsNullOrEmpty(name) && PlayActivityOnce(name)) return true;
            return false;
        }

        static AudioClip OptionalClip(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (optionalSounds.TryGetValue(name, out var cached)) return cached;
            var bundle = Plugin.Instance != null ? Plugin.Instance.AssetBundle : null;
            var clip = bundle ? bundle.LoadAsset<AudioClip>(name) : null;
            optionalSounds[name] = clip;
            return clip;
        }

        static void PlaySoundAt(string name, Vector3 position, float volume)
        {
            var clip = OptionalClip(name);
            if (clip) AudioSource.PlayClipAtPoint(clip, position, volume);
        }

        static void LaunchPlayer(Vector3 direction, float strength)
        {
            if (!GTHealth.Instance || direction.sqrMagnitude < .0001f) return;
            float scale = ModdingLockedMeasures.isInModdedLobby ? strength : Mathf.Min(strength, .95f);
            GTHealth.Instance.DoLaunch(direction.normalized * scale);
        }

        void EnsureVoice()
        {
            if (!radioVoice)
            {
                radioVoice = gameObject.AddEmitter();
                radioVoice.spatialBlend = 1f;
                radioVoice.rolloffMode = AudioRolloffMode.Linear;
                radioVoice.minDistance = 1.5f;
                radioVoice.maxDistance = 30f;
                radioVoice.playOnAwake = false;
                radioVoice.dopplerLevel = 0f;
            }
            if (!chirpSource)
            {
                chirpSource = gameObject.AddEmitter();
                chirpSource.spatialBlend = 1f;
                chirpSource.rolloffMode = AudioRolloffMode.Linear;
                chirpSource.minDistance = 1.2f;
                chirpSource.maxDistance = 26f;
                chirpSource.playOnAwake = false;
                chirpSource.dopplerLevel = 0f;
            }
        }

        void EnsureStepSource()
        {
            if (stepSource) return;
            stepSource = gameObject.AddEmitter();
            stepSource.spatialBlend = 1f;
            stepSource.rolloffMode = AudioRolloffMode.Linear;
            stepSource.minDistance = 1.5f;
            stepSource.maxDistance = 22f;
            stepSource.playOnAwake = false;
            stepSource.dopplerLevel = 0f;
        }

        protected override void PlayFootstep(int side, bool run)
        {
            EnsureStepSource();
            var names = run ? (side == 0 ? RunLeft : RunRight) : (side == 0 ? WalkLeft : WalkRight);
            var clip = GSounds.Get(names[Random.Range(0, names.Length)]);
            if (!clip || !stepSource) return;
            stepSource.pitch = Random.Range(.95f, 1.05f);
            stepSource.PlayOneShot(clip, run ? .75f : 1f);
        }

        static string ChirpForGroup(string group)
        {
            if (string.IsNullOrEmpty(group)) return "copy";
            string g = group.ToUpperInvariant();
            if (g.Contains("ALERT") || g.Contains("FOUND") || g.Contains("MONST") || g.Contains("KILL")) return "alert";
            if (g.Contains("FLANK") || g.Contains("ASSAULT") || g.Contains("OVERWATCH") || g.Contains("MOVE")) return "moveup";
            if (g.Contains("COVER") || g.Contains("RELOAD")) return "cover";
            if (g.Contains("LOST") || g.Contains("CLEAR")) return "lost";
            return "copy";
        }

        void RadioChirp(string kind)
        {
            if (string.IsNullOrEmpty(kind)) kind = "copy";
            EnsureVoice();
            RadioChirps++;
            var clip = GSounds.Get("combine_chirp_" + kind);
            if (clip && chirpSource)
            {
                chirpSource.pitch = Random.Range(.96f, 1.04f);
                chirpSource.PlayOneShot(clip, .75f);
            }
            if (!IsNetworkReplica)
            {
                float index = kind == "alert" ? 0f : kind == "moveup" ? 1f : kind == "cover" ? 2f : kind == "lost" ? 3f : 4f;
                GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "cchirp", WorldSpaceCenter(), new Vector3(index, 0f, 0f));
            }
        }

        public bool SpeakGroup(string group, int priority = 0, bool force = false) => Speak(group, priority, force);

        bool Speak(string group, int priority = 0, bool force = false)
        {
            if (string.IsNullOrEmpty(group) || isDead || IsNetworkReplica) return false;
            if (!AllowChatter && priority < 2) return false;
            EnsureVoice();
            if (!radioVoice) return false;
            float now = Time.time;
            if (force && !radioVoice.isPlaying) radioReady = 0f;
            if (now < radioReady || radioVoice.isPlaying || now < nextGlobalRadio && priority < 2)
            {
                if (priority >= 1 && (string.IsNullOrEmpty(queuedRadio) || priority > queuedPriority))
                {
                    queuedRadio = group;
                    queuedPriority = priority;
                    queuedUntil = now + (priority >= 2 ? 3f : 2f);
                }
                return false;
            }
            return PlayRadioNow(group);
        }

        bool PlayRadioNow(string group)
        {
            EnsureVoice();
            var sentences = SentencesSystem.Instance;
            if (!radioVoice) return false;
            LastVoiceGroup = group;
            VoiceCalls++;
            // HL2 radio sentences carry their own on/off clicks; the chirp is only the fallback
            bool played = sentences != null && sentences.PlayRandomSentence(group, radioVoice);
            if (!played) RadioChirp(ChirpForGroup(group));
            float now = Time.time;
            radioReady = now + (played ? 1.1f : .35f);
            nextGlobalRadio = now + .25f;
            if (!IsNetworkReplica && group.Length <= 77)
                GPhys.PhysNetwork.PhysNetworking.PublishNpcVoice(this, "cm-" + group, 0);
            return played;
        }

        void UpdateSpeechQueue(float now)
        {
            if (string.IsNullOrEmpty(queuedRadio)) return;
            if (now > queuedUntil)
            {
                queuedRadio = null;
                return;
            }
            if (radioVoice && radioVoice.isPlaying) return;
            if (now < radioReady || now < nextGlobalRadio && queuedPriority < 2) return;
            string group = queuedRadio;
            queuedRadio = null;
            PlayRadioNow(group);
        }

        public void AlertSound()
        {
            Speak("COMBINE_GO_ALERT", 1);
        }

        public void FoundEnemySound()
        {
            Speak("COMBINE_ALERT", 2);
        }

        public void LostEnemySound()
        {
            float now = Time.time;
            if (now < nextLostSound) return;
            if (Speak("COMBINE_CLEAR", 0)) nextLostSound = now + Random.Range(5f, 15f);
        }

        public void HeardSomething()
        {
            Speak("COMBINE_CHECK", 1);
        }

        public void AnnounceAssault()
        {
            Speak("COMBINE_ASSAULT", 1);
            RadioChirp("moveup");
        }

        public void AnnounceFlank()
        {
            Speak("COMBINE_FLANK", 2);
            RadioChirp("moveup");
        }

        public void AnnounceTakeCover()
        {
            Speak("COMBINE_COVER", 2);
            RadioChirp("cover");
        }

        public void AnnounceOutOfAmmo()
        {
            Speak("COMBINE_RELOAD", 2);
        }

        public void AnnounceLowAmmo()
        {
            Speak("COMBINE_RELOAD", 0);
        }

        public void DeathSound()
        {
            Speak("COMBINE_DIE", 3, true);
        }

        static string TargetSuffix(Transform target)
        {
            if (!target) return null;
            if (target == GlobalGorillaTransform) return "PLAYER";
            if (target.GetComponentInParent<BaseZombie>() || target.GetComponentInParent<RetroZombie>()) return "ZOMBIES";
            if (target.GetComponentInParent<Antlion>() || target.GetComponentInParent<AntlionGuard>() ||
                target.GetComponentInParent<ClassicAntlion>() || target.GetComponentInParent<ClassicAntlionGuard>()) return "BUGS";
            if (target.GetComponentInParent<Headcrab>() || target.GetComponentInParent<Barnacle>() ||
                target.GetComponentInParent<RetroBarnacle>() || target.GetComponentInParent<BigMama>() || target.GetComponentInParent<Gonarch>()) return "PARASITES";
            if (target.TryGetComponent<GNPC>(out var npc))
            {
                if (npc is BarneyCalhoun || npc is AlyxVance) return "CHARACTER";
                if (npc is Vortigaunt || npc is GPlayerAlly || npc is Citizen || npc is Scientist) return "CITIZENS";
                if (npc.NpcClass.StartsWith("Xen-AntlionSpecies", StringComparison.OrdinalIgnoreCase)) return "BUGS";
                if (npc.NpcClass.StartsWith("Xen-Headcrab", StringComparison.OrdinalIgnoreCase) ||
                    npc.NpcClass.Equals("Xen-Barnacle", StringComparison.OrdinalIgnoreCase) ||
                    npc.NpcClass.Equals("Xalien", StringComparison.OrdinalIgnoreCase)) return "PARASITES";
            }
            return null;
        }

        bool ShouldAnnounceToSquad(Transform target)
        {
            if (currentSquad == null) return true;
            var leader = currentSquad.Leader?.NPC;
            if (leader == null || leader == this) return true;
            if (leader is CombineSoldier other) return other.enemy != target;
            return true;
        }

        public void AnnounceEnemyType(Transform target)
        {
            if (!target || !ShouldAnnounceToSquad(target)) return;
            string suffix = TargetSuffix(target);
            Speak(suffix == null ? "COMBINE_MONST" : "COMBINE_MONST_" + suffix, 2);
        }

        public void AnnounceEnemyKill(Transform target)
        {
            if (!target) return;
            string suffix = TargetSuffix(target);
            Speak("COMBINE_KILL_" + (suffix ?? "MONST"), 2);
        }

        internal void NotifySquadmateDeath(bool lastOfSquad)
        {
            if (isDead) return;
            if (!string.IsNullOrEmpty(queuedRadio)) queuedRadio = null;
            Speak(lastOfSquad ? "COMBINE_LAST_OF_SQUAD" : "COMBINE_MAN_DOWN", 1);
        }

        void IdleSpeech(float now)
        {
            if (!AllowChatter || isDead || IsNetworkReplica || moving || queuedRadio != null) return;
            nextIdleChatter = now + Random.Range(5f, 12f);
            CombineSoldier mate = null;
            if (currentSquad != null)
            {
                foreach (var member in currentSquad.SquadMembers)
                {
                    if (member.NPC is CombineSoldier other && other && other != this && !other.IsDead && other.enemy == null)
                    {
                        mate = other;
                        if (Random.value < .5f) break;
                    }
                }
            }
            if (mate != null)
            {
                string question = Random.value < .5f ? "COMBINE_CHECK" : "COMBINE_QUEST";
                if (Speak(question, 0))
                {
                    string answer = question.EndsWith("CHECK", StringComparison.Ordinal) ? "COMBINE_CLEAR" : "COMBINE_ANSWER";
                    mate.ScheduleTask(() =>
                    {
                        if (mate && !mate.isDead && mate.enemy == null) mate.SpeakGroup(answer, 0);
                    }, Random.Range(2.5f, 3.6f));
                    return;
                }
            }
            Speak("COMBINE_IDLE", 0);
        }

        void FindSquad()
        {
            if (currentSquad != null)
            {
                if (currentSquad.Type != Squad.SquadType.HostedByNPC)
                {
                    LeaveSquad();
                    return;
                }
                var leader = currentSquad.Leader?.NPC;
                if (leader == null || leader.IsDeadNPC())
                    currentSquad.SetLeader(new Squad.Member(Squad.Member.MemberType.Leader, transform, this));
                return;
            }
            foreach (var other in soldiers)
            {
                if (!other || other == this || other.IsDead) continue;
                if ((other.transform.position - transform.position).sqrMagnitude > SquadRange * SquadRange) continue;
                if (other.currentSquad != null && other.currentSquad.Type == Squad.SquadType.HostedByNPC && !other.currentSquad.IsFull)
                {
                    JoinSquad(other.currentSquad);
                    return;
                }
                if (other.currentSquad == null)
                {
                    var squad = new Squad(Squad.SquadType.HostedByNPC,
                        new Squad.Member(Squad.Member.MemberType.Leader, other.transform, other));
                    squad.MaxMembers = MaxSquadMembers;
                    Squad.AllSquads.Add(squad);
                    JoinSquad(squad);
                    return;
                }
            }
        }

        void ShareSquadEnemy(float now)
        {
            if (currentSquad == null) return;
            CombineSoldier source = null;
            Transform shared = null;
            Vector3 seen = default;
            float newest = -100f;
            foreach (var member in currentSquad.SquadMembers)
            {
                if (member.NPC is not CombineSoldier other || !other || other == this || other.IsDead || !other.enemy) continue;
                if (!Hostile(other.enemy)) continue;
                if (other.lastContact <= newest) continue;
                newest = other.lastContact;
                source = other;
                shared = other.enemy;
                seen = other.hasLastSeen ? other.lastSeen : other.enemy.position;
            }
            if (source == null || shared == null) return;
            if (enemy == null || !Hostile(enemy))
            {
                enemy = shared;
                lastSeen = seen;
                hasLastSeen = true;
                lastContact = Mathf.Max(lastContact, Mathf.Min(now - .5f, newest));
            }
            else if (enemy == shared && newest > lastContact)
            {
                lastSeen = seen;
                hasLastSeen = true;
                lastContact = Mathf.Min(now - .5f, newest);
            }
        }

        bool IsSquadLeader => currentSquad == null || currentSquad.Leader?.NPC == this;

        int SquadIndex()
        {
            if (currentSquad == null) return 0;
            int index = 0;
            foreach (var member in currentSquad.SquadMembers)
            {
                if (member.NPC is not CombineSoldier other || !other || other.IsDead) continue;
                if (other == this) return index;
                index++;
            }
            return index;
        }

        bool Hostile(Transform target)
        {
            if (!target || target == transform || !AGrunt.IsAlive(target)) return false;
            if (SourceMapCanTarget?.Invoke(target) is bool hostile) return hostile;
            if (target == GlobalGorillaTransform) return noTarget.GetInt() == 0;
            if (!target.TryGetComponent<GNPC>(out var npc)) return false;
            if (npc is CombineSoldier || npc is Metropolice || npc.NpcClass.Equals("Combine", StringComparison.OrdinalIgnoreCase)) return false;
            if (currentSquad != null && npc.currentSquad == currentSquad) return false;
            if (npc is GPlayerAlly || npc is Citizen || npc is Scientist || npc is Vortigaunt || npc is BarneyCalhoun || npc is AlyxVance) return true;
            if (npc.IsDangerous) return true;
            string cls = npc.NpcClass;
            return cls.Equals("Hostile", StringComparison.OrdinalIgnoreCase) ||
                   cls.Equals("HECU", StringComparison.OrdinalIgnoreCase) ||
                   cls.Equals("United States", StringComparison.OrdinalIgnoreCase) ||
                   cls.Equals("Black Ops", StringComparison.OrdinalIgnoreCase) ||
                   cls.Equals("Race-X", StringComparison.OrdinalIgnoreCase) ||
                   cls.StartsWith("Xen-", StringComparison.OrdinalIgnoreCase) ||
                   cls.Equals("Xalien", StringComparison.OrdinalIgnoreCase) ||
                   cls.Equals("Extremely-Hostile", StringComparison.OrdinalIgnoreCase);
        }

        public override bool CanSee(Transform target) => Hostile(target) && base.CanSee(target);

        public override Transform Look()
        {
            if (!LookEnabled) return null;
            float range = 3500f * HU;
            float best = range * range;
            Transform found = null;
            void Check(Transform candidate)
            {
                if (!Hostile(candidate)) return;
                Vector3 delta = candidate.position - transform.position;
                if (delta.sqrMagnitude >= best) return;
                if (delta.sqrMagnitude > CloseAwareness * CloseAwareness && !InViewCone(candidate.position, -.2f)) return;
                if (!base.CanSee(candidate)) return;
                best = delta.sqrMagnitude;
                found = candidate;
            }
            var player = GlobalGorillaTransform;
            if (player) Check(player);
            foreach (var npc in GNPC.TargetableNPCs)
                if (npc && npc != this && !npc.IsDeadNPC()) Check(npc.transform);
            return found;
        }

        protected override void Update()
        {
            if (repelling)
            {
                UpdateRepel();
                return;
            }
            base.Update();
        }

        public void InputLook(bool enabled) => LookEnabled = enabled;

        public void InputThrowGrenadeAt(Transform target)
        {
            if (target)
            {
                enemy = target;
                lastSeen = target.position;
                hasLastSeen = true;
                lastContact = Time.time;
            }
            SetSchedule(ScheduleType.ThrowGrenade, Time.time);
        }

        public void BeginRepel(Vector3 landing)
        {
            if (isDead || IsNetworkReplica) return;
            if (repelling)
            {
                repelLanding = landing;
                return;
            }
            repelStart = transform.position;
            repelLanding = landing;
            repelling = true;
            grenadePending = false;
            altFirePending = false;
            altFireFired = false;
            bashPending = false;
            ReleaseTacticalSlot();
            inCover = false;
            if (moving) StopMoving();
            SetSchedule(ScheduleType.Repel, Time.time);
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            if (agent) agent.enabled = false;
            if (rope == null)
            {
                rope = gameObject.AddComponent<LineRenderer>();
                rope.positionCount = 2;
                rope.startWidth = rope.endWidth = .035f;
                rope.useWorldSpace = true;
                rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rope.receiveShadows = false;
                var shader = Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    ropeMaterial = new Material(shader);
                    rope.sharedMaterial = ropeMaterial;
                }
                rope.startColor = rope.endColor = new Color(.3f, .28f, .22f);
            }
            rope.enabled = true;
            UpdateRopePositions();
            SetAnyActivity("ACT_RAPPEL_LOOP", "ACT_GLIDE", "ACT_IDLE");
        }

        void UpdateRepel()
        {
            if (isDead)
            {
                repelling = false;
                CleanupRope();
                return;
            }
            float dt = Time.deltaTime;
            if (dt < 0f) dt = 0f;
            transform.position = Vector3.MoveTowards(transform.position, repelLanding, RepelSpeed * dt);
            Vector3 flat = Flat(repelLanding - transform.position);
            if (flat.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), 180f * dt);
            UpdateRopePositions();
            if ((transform.position - repelLanding).sqrMagnitude > .0025f) return;
            FinishRepel();
        }

        void FinishRepel()
        {
            repelling = false;
            CleanupRope();
            moving = false;
            BindAgent();
            nextSight = Time.time;
            nextPath = Time.time;
            nextGrenade = Time.time;
            nextAltFire = Time.time;
            if (Actor && !isDead)
            {
                if (!PlayAnyActivityOnce("ACT_RAPPEL_LAND", "ACT_LAND", "ACT_IDLE")) SetActivity(IdleActivity);
            }
        }

        void UpdateRopePositions()
        {
            if (!rope) return;
            rope.SetPosition(0, repelStart + Vector3.up);
            rope.SetPosition(1, transform.position + Vector3.up * 1.35f);
        }

        void CleanupRope()
        {
            if (rope)
            {
                rope.enabled = false;
                Destroy(rope);
                rope = null;
            }
            if (ropeMaterial)
            {
                Destroy(ropeMaterial);
                ropeMaterial = null;
            }
        }

        protected override void Think()
        {
            if (isDead || IsNetworkReplica || repelling) return;
            float now = Time.time;
            UpdatePendingMelee(now);
            UpdateSpeechQueue(now);
            if (now >= nextSquadSearch)
            {
                nextSquadSearch = now + 2f;
                FindSquad();
                ShareSquadEnemy(now);
            }
            UpdateEnemy(now);
            switch (State)
            {
                case NpcState.Idle:
                    IdleThink(now);
                    break;
                case NpcState.Alert:
                    AlertThink(now);
                    break;
                case NpcState.Combat:
                    CombatThink(now);
                    break;
            }
            if (Actor)
            {
                Actor.Enemy = enemy;
                Actor.EnemyVisible = enemy && now - lastContact < .3f;
            }
        }

        void IdleThink(float now)
        {
            RelaxAim();
            if (moving && Arrived) StopMoving();
            var player = GlobalGorillaTransform;
            if (Actor && player && now >= nextLookAdd && (player.position - transform.position).sqrMagnitude < (128f * HU) * (128f * HU))
            {
                nextLookAdd = now + .5f;
                Actor.AddLookTarget(player, .75f, 5f);
            }
            if (now >= nextIdleChatter) IdleSpeech(now);
        }

        float nextLookAdd;

        void AlertThink(float now)
        {
            RelaxAim();
            if (hasLastSeen && now - stateTime < 4f)
            {
                if (now >= nextPath)
                {
                    nextPath = now + .6f;
                    MoveTo(lastSeen, RunActivity, 1.5f);
                }
                SetAim(lastSeen + Vector3.up - EyePosition(), false);
                if (Arrived) StopMoving();
            }
            else
            {
                if (moving) StopMoving();
                hasLastSeen = false;
            }
            if (now - stateTime > 12f && now - lastEnemyTime > 12f) SetState(NpcState.Idle);
        }

        void SetSchedule(ScheduleType next, float now)
        {
            if (schedule == next) return;
            schedule = next;
            scheduleStart = now;
        }

        void BeginSignalSuppress(float now)
        {
            if (moving) StopMoving();
            inCover = false;
            SetSchedule(ScheduleType.SignalSuppress, now);
            scheduleUntil = now + 1.15f;
            signalFireAt = now + .45f;
            FaceTowards(enemy ? enemy.position : lastSeen);
            PlayAnyActivityOnce("ACT_SIGNAL_GROUP", "ACT_GESTURE_RANGE_ATTACK_SMG1");
            Speak("COMBINE_ALERT", 2);
            RadioChirp("contact");
        }

        void BeginSuppress(float now)
        {
            if (moving) StopMoving();
            inCover = false;
            SetSchedule(ScheduleType.Suppress, now);
            scheduleUntil = now + Random.Range(1.2f, 2.2f);
            FaceTowards(enemy ? enemy.position : lastSeen);
            SetAttackActivity();
            RadioChirp("contact");
        }

        bool TryClaimAttackSlot(float now, out int slot)
        {
            slot = 0;
            var squad = currentSquad;
            if (squad == null)
            {
                HasAttackSlot = true;
                return true;
            }
            if (!squadSlots.TryGetValue(squad, out var state))
            {
                state = new SquadSlots();
                squadSlots[squad] = state;
            }
            if (state.First == this && now < state.FirstUntil)
            {
                slot = 0;
                HasAttackSlot = true;
                return true;
            }
            if (state.Second == this && now < state.SecondUntil)
            {
                slot = 1;
                HasAttackSlot = true;
                return true;
            }
            if (!state.First || state.First.IsDead || now >= state.FirstUntil) state.First = null;
            if (!state.Second || state.Second.IsDead || now >= state.SecondUntil) state.Second = null;
            if (state.First == null)
            {
                state.First = this;
                state.FirstUntil = now + Random.Range(2.5f, 6f);
                slot = 0;
                HasAttackSlot = true;
                return true;
            }
            if (state.Second == null)
            {
                state.Second = this;
                state.SecondUntil = now + Random.Range(2.5f, 6f);
                slot = 1;
                HasAttackSlot = true;
                return true;
            }
            HasAttackSlot = false;
            return false;
        }

        void ReleaseAttackSlot()
        {
            HasAttackSlot = false;
            foreach (var state in squadSlots.Values)
            {
                if (state.First == this) state.First = null;
                if (state.Second == this) state.Second = null;
            }
        }

        bool TryClaimOverwatch(float now)
        {
            var squad = currentSquad;
            if (squad == null) return false;
            if (!squadSlots.TryGetValue(squad, out var state))
            {
                state = new SquadSlots();
                squadSlots[squad] = state;
            }
            if (state.Overwatch == this && now < state.OverwatchUntil)
            {
                hasOverwatchSlot = true;
                return true;
            }
            if (!state.Overwatch || state.Overwatch.IsDead || now >= state.OverwatchUntil) state.Overwatch = null;
            if (state.Overwatch != null) return false;
            state.Overwatch = this;
            state.OverwatchUntil = now + Random.Range(4f, 7f);
            hasOverwatchSlot = true;
            return true;
        }

        void ReleaseOverwatch()
        {
            if (!hasOverwatchSlot && currentSquad == null) return;
            hasOverwatchSlot = false;
            foreach (var state in squadSlots.Values)
                if (state.Overwatch == this) state.Overwatch = null;
        }

        void ReleaseTacticalSlot()
        {
            ReleaseAttackSlot();
            ReleaseOverwatch();
        }

        bool FindCover(float now)
        {
            if (!enemy) return false;
            Vector3 threat = enemy.position;
            Vector3 away = Flat(transform.position - threat).normalized;
            if (away.sqrMagnitude < .01f) away = -transform.forward;
            Vector3 best = default;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < 12; i++)
            {
                float angle = (i % 4 - 1.5f) * 38f;
                float distance = i < 8 ? Random.Range(3.5f, 6.5f) : Random.Range(6.5f, 10f);
                Vector3 sample = transform.position + Quaternion.Euler(0f, angle, 0f) * (away * distance);
                if (!TryPath(sample, out var goal)) continue;
                bool hidden = !ClearLine(goal + Vector3.up * 36f * HU, threat + Vector3.up, enemy);
                float score = (goal - threat).magnitude + (hidden ? 12f : 0f) + Vector3.Dot(Flat(goal - transform.position).normalized, away) * 2f;
                if (score <= bestScore) continue;
                bestScore = score;
                best = goal;
            }
            if (bestScore == float.NegativeInfinity || !MoveTo(best, RunActivity, .45f)) return false;
            inCover = true;
            coverUntil = now + Random.Range(3.5f, 5.5f);
            hasFlankGoal = false;
            SetSchedule(ScheduleType.TakeCover, now);
            AnnounceTakeCover();
            return true;
        }

        bool BeginTakeCover(float now)
        {
            ReleaseTacticalSlot();
            if (inCover && moving) return true;
            if (!FindCover(now))
            {
                inCover = false;
                return false;
            }
            return true;
        }

        bool FindFlankPosition(out Vector3 goal)
        {
            goal = default;
            if (!enemy) return false;
            Vector3 toSelf = Flat(transform.position - enemy.position);
            float dist = toSelf.magnitude;
            if (dist < .1f) toSelf = -Flat(transform.forward);
            toSelf.Normalize();
            float side = SquadIndex() % 2 == 0 ? 1f : -1f;
            float stand = Mathf.Clamp(dist * .65f, 5f, 11f);
            float best = float.NegativeInfinity;
            bool found = false;
            for (int i = 0; i < 7; i++)
            {
                float angle = side * Mathf.Lerp(38f, 112f, i / 6f);
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * toSelf;
                Vector3 sample = enemy.position + dir * stand;
                if (!TryPath(sample, out var candidate)) continue;
                if (!ClearLine(candidate + Vector3.up * 52f * HU, AGrunt.AimPoint(enemy), enemy)) continue;
                float score = -(candidate - transform.position).sqrMagnitude;
                if (score <= best) continue;
                best = score;
                goal = candidate;
                found = true;
            }
            return found;
        }

        void BeginFlank(float now, Vector3 aimPoint)
        {
            ReleaseTacticalSlot();
            inCover = false;
            if (moving) StopMoving();
            if (schedule != ScheduleType.Flank) AnnounceFlank();
            SetSchedule(ScheduleType.Flank, now);
            if (!FindFlankPosition(out var goal))
            {
                if (schedule == ScheduleType.Flank) BeginAssault(now);
                return;
            }
            flankGoal = goal;
            hasFlankGoal = true;
            if (!MoveTo(goal, RunActivity, .8f))
            {
                hasFlankGoal = false;
                BeginAssault(now);
            }
        }

        bool FlankThink(float now, Vector3 aimPoint, float dist, bool visible)
        {
            if (schedule != ScheduleType.Flank) return false;
            if (moving)
            {
                if (Arrived) StopMoving();
                else return true;
            }
            if (hasFlankGoal && Flat(transform.position - flankGoal).sqrMagnitude > 1f && now >= nextPath)
            {
                nextPath = now + .8f;
                if (FindFlankPosition(out var goal))
                {
                    flankGoal = goal;
                    MoveTo(goal, RunActivity, .8f);
                    if (moving) return true;
                }
                hasFlankGoal = false;
            }
            hasFlankGoal = false;
            if (visible && CanShoot(aimPoint) && TryClaimAttackSlot(now, out _))
            {
                FaceTowards(enemy.position);
                SetSchedule(ScheduleType.RangeAttack, now);
                SetAttackActivity();
                TryFireBurst(now, dist);
                return true;
            }
            return false;
        }

        void BeginEstablishLineOfFire(float now)
        {
            ReleaseTacticalSlot();
            inCover = false;
            if (schedule != ScheduleType.EstablishLineOfFire) Speak("COMBINE_ASSAULT", 1);
            SetSchedule(ScheduleType.EstablishLineOfFire, now);
            Vector3 target = hasLastSeen ? lastSeen : enemy ? enemy.position : transform.position + transform.forward;
            Vector3 best = target;
            if (enemy)
            {
                Vector3 toEnemy = Flat(enemy.position - transform.position);
                float dist = toEnemy.magnitude;
                if (dist > .1f)
                {
                    Vector3 dir = toEnemy / dist;
                    Vector3 side = Vector3.Cross(Vector3.up, dir);
                    float bestScore = float.NegativeInfinity;
                    for (int i = 0; i < 9; i++)
                    {
                        float forward = i < 3 ? 2f + i * 1.5f : 3f + (i % 3) * 2f;
                        float lateral = i < 3 ? 0f : ((i % 2 == 0 ? 1f : -1f) * Mathf.Lerp(1.5f, 4.5f, (i - 3) / 5f));
                        Vector3 sample = transform.position + dir * forward + side * lateral;
                        if (!TryPath(sample, out var candidate)) continue;
                        if (!ClearLine(candidate + Vector3.up * 52f * HU, AGrunt.AimPoint(enemy), enemy)) continue;
                        float score = -(candidate - transform.position).sqrMagnitude;
                        if (score <= bestScore) continue;
                        bestScore = score;
                        best = candidate;
                    }
                }
            }
            if (!MoveTo(best, RunActivity, 1.1f) && moving) StopMoving();
        }

        bool EstablishThink(float now, Vector3 aimPoint, float dist, bool visible)
        {
            if (schedule != ScheduleType.EstablishLineOfFire) return false;
            if (moving)
            {
                if (Arrived) StopMoving();
                else return true;
            }
            return false;
        }

        void BeginPressAttack(float now)
        {
            ReleaseOverwatch();
            if (moving) StopMoving();
            inCover = false;
            if (schedule != ScheduleType.PressAttack) Speak("COMBINE_ASSAULT", 1);
            SetSchedule(ScheduleType.PressAttack, now);
            if (!enemy) return;
            if (!MoveTo(enemy.position, RunActivity, 1.6f)) nextPath = now + .5f;
        }

        bool PressAttackThink(float now, Vector3 aimPoint, float dist, bool visible)
        {
            if (schedule != ScheduleType.PressAttack) return false;
            if (moving)
            {
                if (Arrived) StopMoving();
                if (visible && CanShoot(aimPoint) && now >= nextBurst && Flat(enemy.position - transform.position).magnitude < 9f)
                {
                    FaceTowards(enemy.position);
                    SetAttackActivity();
                    TryFireBurst(now, dist);
                }
                return true;
            }
            return false;
        }

        void BeginAssault(float now)
        {
            ReleaseOverwatch();
            inCover = false;
            if (schedule != ScheduleType.Assault)
            {
                SetSchedule(ScheduleType.Assault, now);
                AnnounceAssault();
                nextPath = now;
            }
            SquadAdvanceThink(now);
        }

        bool AssaultThink(float now, Vector3 aimPoint, float dist, bool visible)
        {
            if (schedule != ScheduleType.Assault) return false;
            if (moving)
            {
                if (Arrived) StopMoving();
                else return true;
            }
            if (now >= nextPath)
            {
                nextPath = now + Random.Range(1.2f, 2.5f);
                SquadAdvanceThink(now);
                if (moving) return true;
            }
            return false;
        }

        void SquadAdvanceThink(float now)
        {
            if (!enemy) return;
            Vector3 goal = hasLastSeen ? lastSeen : enemy.position;
            Vector3 toEnemy = Flat(enemy.position - transform.position);
            if (toEnemy.sqrMagnitude < .01f) return;
            float side = SquadIndex() % 2 == 0 ? 1f : -1f;
            Vector3 dir = Quaternion.Euler(0f, side * Random.Range(35f, 70f), 0f) * toEnemy.normalized;
            float dist = toEnemy.magnitude;
            float stand = Mathf.Clamp(dist * .55f, 4f, 11f);
            goal = enemy.position - dir * stand;
            if (!TryPath(goal, out var sampled)) return;
            MoveTo(sampled, RunActivity, 1.2f);
        }

        bool MoveToEnemyMelee(float now)
        {
            if (!enemy) return false;
            if (schedule != ScheduleType.MoveToMelee)
            {
                ReleaseTacticalSlot();
                inCover = false;
                SetSchedule(ScheduleType.MoveToMelee, now);
            }
            if (moving)
            {
                if (Arrived) StopMoving();
                else return true;
            }
            if (now >= nextPath)
            {
                nextPath = now + .45f;
                MoveTo(enemy.position, RunActivity, 1f);
            }
            return moving;
        }

        void BeginEnterOverwatch(float now)
        {
            if (!TryClaimOverwatch(now)) return;
            ReleaseAttackSlot();
            if (moving) StopMoving();
            inCover = false;
            SetSchedule(ScheduleType.EnterOverwatch, now);
            scheduleUntil = now + .35f;
            FaceTowards(enemy ? enemy.position : lastSeen);
            RadioChirp("moveup");
        }

        bool OverwatchThink(float now, Vector3 aimPoint, float dist, bool visible)
        {
            if (schedule != ScheduleType.Overwatch && schedule != ScheduleType.EnterOverwatch) return false;
            if (schedule == ScheduleType.EnterOverwatch)
            {
                if (now < scheduleUntil)
                {
                    if (moving) StopMoving();
                    FaceTowards(enemy ? enemy.position : lastSeen);
                    return true;
                }
                SetSchedule(ScheduleType.Overwatch, now);
                scheduleUntil = Time.time + Random.Range(4f, 7f);
            }
            if (!TryClaimOverwatch(now))
            {
                ReleaseAttackSlot();
                return false;
            }
            if (moving) StopMoving();
            FaceTowards(enemy ? enemy.position : lastSeen);
            if (visible && enemy && dist <= weapon.Range && CanShoot(aimPoint) && TryClaimAttackSlot(now, out _))
            {
                ReleaseOverwatch();
                SetSchedule(ScheduleType.RangeAttack, now);
                SetAttackActivity();
                TryFireBurst(now, dist);
                return true;
            }
            if (now >= scheduleUntil)
            {
                ReleaseOverwatch();
                return false;
            }
            return true;
        }

        void SetAttackActivity()
        {
            if (NeedsStride) return;
            if (weapon == null) return;
            string attack = weapon.Kind switch
            {
                WeaponType.Ar2 => inCover ? "ACT_RANGE_ATTACK_AR2_LOW" : "ACT_RANGE_ATTACK_AR2",
                WeaponType.Shotgun => inCover ? "ACT_RANGE_ATTACK_SHOTGUN_LOW" : "ACT_RANGE_ATTACK_SHOTGUN",
                _ => inCover ? "ACT_RANGE_ATTACK_SMG1_LOW" : "ACT_RANGE_ATTACK_SMG1",
            };
            string normal = weapon.Kind switch
            {
                WeaponType.Ar2 => "ACT_RANGE_ATTACK_AR2",
                WeaponType.Shotgun => "ACT_RANGE_ATTACK_SHOTGUN",
                _ => "ACT_RANGE_ATTACK_SMG1",
            };
            SetAnyActivity(attack, normal, IdleActivity);
        }

        void SetCoverActivity()
        {
            if (weapon == null)
            {
                SetAnyActivity("ACT_COVER_LOW", "ACT_COVER", IdleActivity);
                return;
            }
            if (weapon.Kind == WeaponType.Smg1) SetAnyActivity("ACT_RANGE_AIM_SMG1_LOW", "ACT_COVER_LOW", "ACT_COVER", IdleActivity);
            else if (weapon.Kind == WeaponType.Ar2) SetAnyActivity("ACT_RANGE_AIM_AR2_LOW", "ACT_COVER_LOW", "ACT_COVER", IdleActivity);
            else SetAnyActivity("ACT_COVER_LOW", "ACT_COVER", IdleActivity);
        }

        void StartReload(float now)
        {
            if (weapon == null || reloading) return;
            if (weapon.ReserveClips <= 0)
            {
                if (!outOfAmmoSpoken)
                {
                    outOfAmmoSpoken = true;
                    AnnounceOutOfAmmo();
                }
                return;
            }
            float duration = weapon.Kind == WeaponType.Shotgun ? 1.8f : 1.4f;
            string act = inCover ? "ACT_RELOAD_LOW" : "ACT_RELOAD";
            if (PlayAnyActivityOnce(act, "ACT_RELOAD") && Anim && Anim.SequenceDuration() > .1f)
                duration = Mathf.Clamp(Anim.SequenceDuration(), .9f, 3.2f);
            reloading = true;
            reloadDone = now + duration;
            burstLeft = 0;
            ReleaseAttackSlot();
            FaceTowards(enemy ? enemy.position : hasLastSeen ? lastSeen : transform.position + transform.forward);
            if (weapon.Kind == WeaponType.Shotgun) PlaySoundAt("combine_shotgun_reload1", MuzzlePosition, .7f);
            else if (weapon.Kind == WeaponType.Ar2 && AR2.ReloadFirst) AudioSource.PlayClipAtPoint(AR2.ReloadFirst, MuzzlePosition, .55f);
            if (!IsNetworkReplica) GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "creload", MuzzlePosition, transform.forward);
        }

        void FinishReload()
        {
            if (!reloading) return;
            reloading = false;
            if (weapon != null && weapon.ReserveClips > 0 && weapon.Clip < weapon.MaxClip)
            {
                weapon.ReserveClips--;
                weapon.Clip = weapon.MaxClip;
                outOfAmmoSpoken = false;
            }
            burstLeft = 0;
            float now = Time.time;
            nextShot = now + .15f;
            nextBurst = now + .15f;
            if (weapon != null && weapon.Clip <= 0 && !outOfAmmoSpoken)
            {
                outOfAmmoSpoken = true;
                AnnounceOutOfAmmo();
            }
        }

        void EmptyWeaponThink(float now, bool visible, float dist)
        {
            if (weapon == null) return;
            if (reloading) return;
            if (weapon.ReserveClips <= 0)
            {
                if (!outOfAmmoSpoken)
                {
                    outOfAmmoSpoken = true;
                    AnnounceOutOfAmmo();
                }
                ReleaseTacticalSlot();
                if (inCover)
                {
                    if (moving)
                    {
                        if (Arrived) StopMoving();
                        return;
                    }
                    FaceTowards(enemy ? enemy.position : hasLastSeen ? lastSeen : transform.position + transform.forward);
                    SetCoverActivity();
                    return;
                }
                if (visible && enemy && now >= nextCoverCheck)
                {
                    nextCoverCheck = now + 6f;
                    if (BeginTakeCover(now)) return;
                }
                if (moving)
                {
                    if (Arrived) StopMoving();
                    if (moving) return;
                }
                if (enemy && Flat(enemy.position - transform.position).magnitude > 2f) BeginAssault(now);
                return;
            }
            if (inCover)
            {
                if (moving)
                {
                    if (Arrived) StopMoving();
                    return;
                }
                SetSchedule(ScheduleType.HideAndReload, now);
                StartReload(now);
                return;
            }
            if (schedule == ScheduleType.HideAndReload && moving)
            {
                if (Arrived)
                {
                    StopMoving();
                    StartReload(now);
                }
                return;
            }
            if (visible && enemy && now >= nextCoverCheck)
            {
                nextCoverCheck = now + 6f;
                if (BeginTakeCover(now))
                {
                    SetSchedule(ScheduleType.HideAndReload, now);
                    return;
                }
            }
            SetSchedule(ScheduleType.HideAndReload, now);
            StartReload(now);
        }

        bool CoverThink(float now, Vector3 aimPoint, float dist, bool visible)
        {
            if (schedule == ScheduleType.TakeCover)
            {
                if (moving)
                {
                    if (Arrived) StopMoving();
                    return true;
                }
                SetSchedule(ScheduleType.WaitInCover, now);
                return true;
            }
            if (moving)
            {
                if (Arrived) StopMoving();
                return true;
            }
            if (hasOverwatchSlot && (schedule == ScheduleType.Overwatch || schedule == ScheduleType.EnterOverwatch))
                return false;
            if (now >= coverUntil)
            {
                inCover = false;
                return false;
            }
            if (visible && enemy && CanShoot(aimPoint) && TryClaimAttackSlot(now, out _))
            {
                FaceTowards(enemy.position);
                SetSchedule(ScheduleType.RangeAttack, now);
                SetAttackActivity();
                TryFireBurst(now, dist);
                return true;
            }
            ReleaseAttackSlot();
            FaceTowards(visible && enemy ? enemy.position : hasLastSeen ? lastSeen : transform.position + transform.forward);
            SetCoverActivity();
            return true;
        }

        bool CanShoot(Vector3 aim)
        {
            if (!enemy) return false;
            Vector3 origin = MuzzlePosition;
            Vector3 flat = Flat(aim - origin);
            if (flat.sqrMagnitude > .001f &&
                Vector3.Dot(Flat(transform.forward).normalized, flat.normalized) < .55f &&
                flat.magnitude > 2f) return false;
            return ClearLine(EyePosition(), aim, enemy) && !AllyInLine(origin, aim);
        }

        bool AllyInLine(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance < .01f) return false;
            var hit = Trace(from, delta / distance, distance);
            if (!hit.collider) return false;
            var target = AGrunt.HitTarget(hit.collider);
            if (!target || target == transform || target == enemy) return false;
            if (!target.TryGetComponent<GNPC>(out var npc)) return false;
            return npc && !Hostile(target);
        }

        int BurstMin() => weapon?.MinBurst ?? 1;

        int BurstMax()
        {
            if (weapon == null) return 1;
            if (weapon.Kind == WeaponType.Shotgun) return 1;
            return Mathf.Max(weapon.MinBurst, weapon.MaxBurst + Random.Range(-1, 2));
        }

        float RestMin() => weapon?.Kind switch
        {
            WeaponType.Shotgun => .55f,
            WeaponType.Ar2 => .4f,
            _ => .25f,
        };

        float RestMax() => weapon?.Kind switch
        {
            WeaponType.Shotgun => 1.1f,
            WeaponType.Ar2 => .85f,
            _ => .6f,
        };

        void TryFireBurst(float now, float dist)
        {
            if (weapon == null || weapon.Clip <= 0 || enemy == null) return;
            if (weapon.Kind == WeaponType.Shotgun)
            {
                if (now < nextShot) return;
                FireWeapon();
                weapon.Clip--;
                nextShot = now + weapon.FireRate;
                nextBurst = now + weapon.FireRate + Random.Range(.15f, .45f);
                if (weapon.Clip <= 0)
                {
                    if (weapon.ReserveClips > 0) StartReload(now);
                    else
                    {
                        outOfAmmoSpoken = true;
                        AnnounceOutOfAmmo();
                    }
                }
                return;
            }
            if (burstLeft <= 0)
            {
                if (now < nextBurst) return;
                int min = BurstMin();
                int max = Mathf.Max(min, BurstMax());
                burstLeft = Mathf.Min(Random.Range(min, max + 1), weapon.Clip);
            }
            if (now < nextShot) return;
            FireWeapon();
            weapon.Clip--;
            burstLeft--;
            if (weapon.Clip <= 0)
            {
                burstLeft = 0;
                if (weapon.ReserveClips > 0) StartReload(now);
                else
                {
                    outOfAmmoSpoken = true;
                    AnnounceOutOfAmmo();
                }
                return;
            }
            if (burstLeft > 0) nextShot = now + weapon.FireRate;
            else nextBurst = now + Random.Range(RestMin(), RestMax());
        }

        static AudioClip ShotClip(WeaponType kind)
        {
            if (kind == WeaponType.Smg1) return SMG.ShotSound;
            if (kind == WeaponType.Ar2) return AR2.ShotSound;
            return GSounds.Get(Random.value < .5f ? "combine_shotgun_fire1" : "combine_shotgun_fire2");
        }

        string ShotGesture => CurrentWeapon switch
        {
            WeaponType.Ar2 => "ACT_GESTURE_RANGE_ATTACK_AR2",
            WeaponType.Shotgun => "ACT_GESTURE_RANGE_ATTACK_SHOTGUN",
            _ => "ACT_GESTURE_RANGE_ATTACK_SMG1",
        };

        void FireWeapon()
        {
            if (weapon == null || enemy == null && !isBeingMindControlled) return;
            var type = weapon.Kind == WeaponType.Ar2 ? BulletType.AR2 : BulletType.Pistol;
            var shooting = ShootLibrary.Instance;
            var config = shooting?.GetBulletConfig(type);
            Vector3 start = MuzzlePosition;
            Vector3 dir = ((isBeingMindControlled ? possessedAim : AGrunt.AimPoint(enemy)) - start).normalized;
            if (dir.sqrMagnitude < .01f) dir = transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 up = Vector3.Cross(dir, right);
            var ignored = new List<Transform> { transform };
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
                if (npc && npc != this && !isBeingMindControlled && !Hostile(npc.transform)) ignored.Add(npc.transform);
            int pellets = Mathf.Max(1, weapon.Pellets);
            float spreadScale = weapon.Kind == WeaponType.Shotgun ? 1.7f : 1f;
            for (int i = 0; i < pellets; i++)
            {
                Vector2 spread = Random.insideUnitCircle * Mathf.Tan(weapon.Spread * .5f * spreadScale * Mathf.Deg2Rad);
                if (config != null && shooting != null)
                    shooting.FireShot(type, start, start + dir + right * spread.x + up * spread.y, transform,
                        damageMultiplier: weapon.Damage / Mathf.Max(.01f, config.damage), ignoreTransforms: ignored);
                ShotsFired++;
            }
            PlayMovingShot(ShotGesture);
            var clip = ShotClip(weapon.Kind);
            if (clip) AudioSource.PlayClipAtPoint(clip, start, .8f);
            if (weapon.Kind == WeaponType.Shotgun) PlaySoundAt("combine_shotgun_cock", start, .55f);
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gunfire, start, 1f, .3f, true);
            if (!IsNetworkReplica) GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "cfire", start, dir);
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            if (effect == "cfire")
            {
                PlayMovingShot(ShotGesture);
                var clip = ShotClip(CurrentWeapon);
                if (clip) AudioSource.PlayClipAtPoint(clip, point, .8f);
                return;
            }
            if (effect == "cmelee")
            {
                PlaySoundAt("combine_bash", point, .85f);
                return;
            }
            if (effect == "creload")
            {
                if (CurrentWeapon == WeaponType.Shotgun) PlaySoundAt("combine_shotgun_reload1", point, .7f);
                else if (CurrentWeapon == WeaponType.Ar2 && AR2.ReloadFirst) AudioSource.PlayClipAtPoint(AR2.ReloadFirst, point, .55f);
                return;
            }
            if (effect == "cchirp")
            {
                string kind = direction.x < .5f ? "alert" : direction.x < 1.5f ? "moveup" : direction.x < 2.5f ? "cover" : direction.x < 3.5f ? "lost" : "copy";
                PlaySoundAt("combine_chirp_" + kind, point, .7f);
                return;
            }
            if (effect == "cgrenade")
            {
                SpawnGrenade(point, direction, false);
                return;
            }
            if (effect == "caltcharge")
            {
                if (AR2.Charge) AudioSource.PlayClipAtPoint(AR2.Charge, point, .7f);
                return;
            }
            if (effect == "caltfire")
            {
                Vector3 dir = direction.sqrMagnitude > .001f ? direction.normalized : transform.forward;
                if (AR2.AltFireSound) AudioSource.PlayClipAtPoint(AR2.AltFireSound, point, .85f);
                var plugin = Plugin.Instance;
                if (plugin != null) plugin.SpawnCombineBall(point, Quaternion.LookRotation(dir), dir * CombineBall.LaunchSpeed, tracked: false, cosmetic: true);
                return;
            }
            base.ReplayNpcEffect(effect, point, direction, extra);
        }

        internal override void ReplayNpcVoice(string token, float value)
        {
            if (token.StartsWith("app-", StringComparison.Ordinal))
            {
                ApplyAppearanceToken(token);
                if (!Actor) BuildBody();
                return;
            }
            if (token.StartsWith("cm-", StringComparison.Ordinal))
            {
                string group = token.Substring(3);
                if (group.StartsWith("COMBINE_", StringComparison.Ordinal) && !isDead)
                {
                    EnsureVoice();
                    SentencesSystem.Instance?.PlayRandomSentence(group, radioVoice);
                }
                return;
            }
            base.ReplayNpcVoice(token, value);
        }

        void UpdateEnemy(float now)
        {
            if (enemy != null && !AGrunt.IsAlive(enemy))
            {
                var killed = enemy;
                enemy = null;
                lastEnemyTime = now;
                hasLastSeen = false;
                inCover = false;
                ReleaseTacticalSlot();
                SetSchedule(ScheduleType.Alert, now);
                AnnounceEnemyKill(killed);
                if (State == NpcState.Combat) SetState(NpcState.Alert);
            }
            if (enemy != null && !Hostile(enemy))
            {
                enemy = null;
                if (State == NpcState.Combat) SetState(NpcState.Alert);
            }
            if (enemy != null && State != NpcState.Combat)
            {
                SetState(NpcState.Combat);
                DrawWeapon();
            }
            if (now < nextSight) return;
            nextSight = now + .2f;
            if (enemy != null)
            {
                if (base.CanSee(enemy))
                {
                    lastContact = now;
                    lastSeen = enemy.position;
                    hasLastSeen = true;
                }
                else if (now - lastContact > EnemyMemory)
                {
                    LostEnemySound();
                    lastEnemyTime = now;
                    enemy = null;
                    inCover = false;
                    ReleaseTacticalSlot();
                    SetSchedule(ScheduleType.Alert, now);
                    if (State == NpcState.Combat) SetState(NpcState.Alert);
                    return;
                }
                else if (now - lastContact > 1.5f)
                {
                    var found = Look();
                    if (found != null && found != enemy)
                    {
                        enemy = found;
                        lastSeen = found.position;
                        hasLastSeen = true;
                        lastContact = now;
                    }
                }
            }
            if (enemy != null) return;
            var seen = Look();
            if (seen == null)
            {
                if (State == NpcState.Combat) SetState(NpcState.Alert);
                SetSchedule(ScheduleType.Alert, now);
                return;
            }
            bool refind = lastEnemyTime > 0f && now - lastEnemyTime < 30f;
            enemy = seen;
            lastSeen = seen.position;
            hasLastSeen = true;
            lastContact = now;
            SetState(NpcState.Combat);
            DrawWeapon();
            if (refind)
            {
                FoundEnemySound();
            }
            else
            {
                AlertSound();
                AnnounceEnemyType(seen);
                if (IsSquadLeader && now >= nextLeaderCall)
                {
                    nextLeaderCall = now + Random.Range(8f, 14f);
                    RadioChirp("alert");
                }
            }
            if (IsSquadLeader) BeginSignalSuppress(now);
            else BeginSuppress(now);
        }

        bool TryGrenade(float now, float dist, bool visible)
        {
            if (isDead || StartModel == ModelType.Elite || Grenades <= 0 || now < nextGrenade || !visible || !enemy) return false;
            if (dist < GrenadeMinRange || dist > GrenadeMaxRange) return false;
            if (Plugin.Instance == null || Plugin.Instance.GrenadePrefab == null) return false;
            Vector3 point = hasLastSeen ? lastSeen : enemy.position;
            var ground = Trace(point + Vector3.up * .2f, Vector3.down, 3.2f);
            if (ground.collider == null) return false;
            point = ground.point + Vector3.up * .18f;
            if (currentSquad != null)
            {
                foreach (var member in currentSquad.SquadMembers)
                {
                    if (member.NPC is CombineSoldier mate && mate && mate != this && !mate.IsDead &&
                        (mate.transform.position - point).sqrMagnitude < 4.5f * 4.5f) return false;
                }
            }
            Vector3 origin = GrenadeHandPosition;
            if (!GrenadeArc(origin, point, out var velocity)) return false;
            grenadeTarget = point;
            grenadeVelocity = velocity;
            grenadePending = true;
            nextGrenade = now + 1f;
            ReleaseTacticalSlot();
            inCover = false;
            SetSchedule(ScheduleType.ThrowGrenade, now);
            float duration = .62f;
            if (PlayAnyActivityOnce("ACT_COMBINE_THROW_GRENADE") && Anim && Anim.SequenceDuration() > .05f)
                duration = Mathf.Clamp(Anim.SequenceDuration() * .6f, .25f, .95f);
            grenadeFireAt = now + duration;
            FaceTowards(enemy.position);
            return true;
        }

        bool GrenadeArc(Vector3 origin, Vector3 target, out Vector3 velocity)
        {
            float travel = Mathf.Clamp(Flat(target - origin).magnitude / GrenadeSpeed, .55f, 1.85f);
            velocity = (target - origin) / travel - .5f * Physics.gravity * travel;
            Vector3 last = origin;
            for (int i = 1; i <= 8; i++)
            {
                float time = travel * i / 8f;
                Vector3 next = origin + velocity * time + .5f * Physics.gravity * time * time;
                Vector3 delta = next - last;
                if (delta.sqrMagnitude < .0001f) continue;
                var hit = Trace(last, delta.normalized, delta.magnitude);
                if (hit.collider != null)
                    return (hit.point - target).sqrMagnitude < 2.25f &&
                        (i == 8 || AGrunt.HitTarget(hit.collider) == enemy || hit.normal.y > .55f);
                last = next;
            }
            return true;
        }

        void ThrowGrenadeNow()
        {
            if (!grenadePending) return;
            grenadePending = false;
            float now = Time.time;
            if (Grenades > 0) Grenades--;
            GrenadeThrows++;
            nextGrenade = now + GrenadeCooldown;
            if (currentSquad != null)
            {
                foreach (var member in currentSquad.SquadMembers)
                {
                    if (member.NPC is CombineSoldier mate && mate && mate != this && !mate.IsDead)
                        mate.nextGrenade = Mathf.Max(mate.nextGrenade, now + GrenadeSquadDefer);
                }
            }
            Vector3 origin = GrenadeHandPosition;
            var explosive = SpawnGrenade(origin, grenadeVelocity, true);
            if (!explosive) return;
            LastGrenade = explosive;
            GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "cgrenade", origin, grenadeVelocity);
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.SmellDanger,
                grenadeTarget, 3f, explosive.explosionDelay, true);
            RadioChirp("moveup");
        }

        ExplosiveObject SpawnGrenade(Vector3 position, Vector3 velocity, bool authoritative)
        {
            var plugin = Plugin.Instance;
            var prefab = plugin != null ? plugin.GrenadePrefab : null;
            if (!prefab) return null;
            var grenade = Instantiate(prefab, position, Quaternion.identity);
            HL2Grenade.Apply(grenade);
            var explosive = grenade.GetComponent<ExplosiveObject>() ?? grenade.AddComponent<ExplosiveObject>();
            explosive.Authoritative = authoritative;
            explosive.ownerNpc = this;
            explosive.effect = grenade.GetComponentInChildren<ParticleSystem>();
            explosive.source = grenade.GetComponentInChildren<AudioSource>();
            explosive.destructOnTouch = false;
            explosive.explosionDelay = GrenadeFuse;
            var defaults = ExplosionLibrary.Instance?.GetExplosionData("Default");
            if (defaults != null)
                explosive.explosionData = new ExplosionLibrary.ExplosionData
                {
                    ParticlePrefab = defaults.ParticlePrefab,
                    BoomSFX = HL2Grenade.ExplosionClips.Length > 0 ? HL2Grenade.ExplosionClips : defaults.BoomSFX,
                    ExplosionForce = defaults.ExplosionForce,
                    ExplosionRadius = 250f * HU,
                    DamageAmount = 75f,
                    IsLethal = false,
                    DamagePlayer = true
                };
            if (grenade.TryGetComponent<Rigidbody>(out var body))
            {
                foreach (var collider in grenade.GetComponentsInChildren<Collider>())
                    foreach (var own in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(collider, own);
                body.linearVelocity = velocity;
                body.angularVelocity = Random.insideUnitSphere * 12f;
            }
            grenade.SetActive(true);
            return explosive;
        }

        bool TryAltFire(float now, float dist, bool visible)
        {
            if (!IsElite || weapon == null || weapon.Kind != WeaponType.Ar2) return false;
            if (Grenades < 1 || now < nextAltFire || !visible || !enemy || dist < 1.5f) return false;
            Vector3 origin = MuzzlePosition;
            Vector3 target = AGrunt.AimPoint(enemy);
            Vector3 delta = target - origin;
            if (delta.sqrMagnitude < 4f) return false;
            if (!ClearLine(origin, target, enemy)) return false;
            altFireTarget = target;
            altFirePending = true;
            altFireFired = false;
            ReleaseTacticalSlot();
            inCover = false;
            SetSchedule(ScheduleType.AltFire, now);
            float duration = AltFireCharge;
            if (PlayAnyActivityOnce("ACT_COMBINE_AR2_ALTFIRE") && Anim && Anim.SequenceDuration() > .05f)
                duration = Mathf.Clamp(Anim.SequenceDuration() * .6f, .3f, 1.2f);
            altFireFireAt = now + duration;
            FaceTowards(enemy.position);
            if (AR2.Charge) AudioSource.PlayClipAtPoint(AR2.Charge, origin, .7f);
            GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "caltcharge", origin, delta.normalized);
            return true;
        }

        void FireAltFire(float now)
        {
            if (!altFirePending || altFireFired) return;
            altFireFired = true;
            AltFires++;
            altFireFireAt = now;
            nextAltFire = now + AltFireCooldown;
            if (currentSquad != null)
            {
                foreach (var member in currentSquad.SquadMembers)
                {
                    if (member.NPC is CombineSoldier mate && mate && mate != this && !mate.IsDead && mate.IsElite)
                        mate.nextAltFire = Mathf.Max(mate.nextAltFire, now + AltFireCooldown);
                }
            }
            Vector3 origin = MuzzlePosition;
            if (isBeingMindControlled) altFireTarget = PossessedTarget();
            Vector3 dir = altFireTarget - origin;
            if (dir.sqrMagnitude < .01f) dir = transform.forward;
            dir.Normalize();
            var plugin = Plugin.Instance;
            if (plugin != null && plugin.SpawnCombineBall(origin, Quaternion.LookRotation(dir), dir * CombineBall.LaunchSpeed) is { } ball && ball)
                ball.SetNpcOwner(this);
            if (AR2.AltFireSound) AudioSource.PlayClipAtPoint(AR2.AltFireSound, origin, .85f);
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gunfire, origin, 1.5f, .5f, true);
            GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "caltfire", origin, dir);
        }

        void CombatThink(float now)
        {
            if (!enemy || !AGrunt.IsAlive(enemy)) return;
            Vector3 aimPoint = AGrunt.AimPoint(enemy);
            float dist = Vector3.Distance(WorldSpaceCenter(), aimPoint);
            bool visible = CanSee(enemy);
            if (visible)
            {
                lastContact = now;
                lastSeen = enemy.position;
                hasLastSeen = true;
            }
            SetAim(aimPoint - MuzzlePosition, true);
            if (reloading)
            {
                if (moving)
                {
                    if (Arrived) StopMoving();
                }
                if (now >= reloadDone)
                {
                    FinishReload();
                    return;
                }
                if (!moving) FaceTowards(enemy.position);
                return;
            }
            if (grenadePending)
            {
                if (moving) StopMoving();
                FaceTowards(grenadeTarget);
                if (now >= grenadeFireAt) ThrowGrenadeNow();
                return;
            }
            if (altFirePending)
            {
                if (moving) StopMoving();
                FaceTowards(enemy.position);
                if (!altFireFired && now >= altFireFireAt) FireAltFire(now);
                if (now >= altFireFireAt + .35f) altFirePending = false;
                return;
            }
            if (bashPending)
            {
                if (moving) StopMoving();
                FaceTowards(enemy.position);
                UpdatePendingMelee(now);
                return;
            }
            if (schedule == ScheduleType.SignalSuppress && now < scheduleUntil)
            {
                if (moving) StopMoving();
                FaceTowards(enemy.position);
                if (now >= signalFireAt && visible && CanShoot(aimPoint))
                {
                    SetAttackActivity();
                    TryFireBurst(now, dist);
                }
                return;
            }
            if (schedule == ScheduleType.Suppress && now < scheduleUntil)
            {
                if (moving) StopMoving();
                FaceTowards(enemy.position);
                if (visible && CanShoot(aimPoint))
                {
                    SetAttackActivity();
                    TryFireBurst(now, dist);
                }
                else if (now >= scheduleUntil)
                {
                    ReleaseAttackSlot();
                }
                return;
            }
            if (weapon == null || weapon.Clip <= 0)
            {
                EmptyWeaponThink(now, visible, dist);
                return;
            }
            if (!inCover && recentDamage >= maxHealth * .45f && now - lastDamageTime < 2f)
            {
                recentDamage = 0f;
                nextCoverCheck = now + 6f;
                if (BeginTakeCover(now)) return;
            }
            if (enemy && now >= nextMeleeAttack && MeleeConditions(aimPoint))
            {
                BeginMelee(now);
                return;
            }
            if (schedule == ScheduleType.TakeCover && inCover)
            {
                if (moving)
                {
                    if (Arrived) StopMoving();
                    return;
                }
                SetSchedule(ScheduleType.WaitInCover, now);
                return;
            }
            if (inCover)
            {
                if (CoverThink(now, aimPoint, dist, visible)) return;
            }
            if (schedule == ScheduleType.Flank)
            {
                if (FlankThink(now, aimPoint, dist, visible)) return;
            }
            if (schedule == ScheduleType.EnterOverwatch || schedule == ScheduleType.Overwatch)
            {
                if (OverwatchThink(now, aimPoint, dist, visible)) return;
            }
            if (schedule == ScheduleType.PressAttack && PressAttackThink(now, aimPoint, dist, visible)) return;
            if (schedule == ScheduleType.Assault && AssaultThink(now, aimPoint, dist, visible)) return;
            if (schedule == ScheduleType.EstablishLineOfFire && EstablishThink(now, aimPoint, dist, visible)) return;
            if (schedule == ScheduleType.MoveToMelee)
            {
                if (MeleeConditions(aimPoint))
                {
                    BeginMelee(now);
                    return;
                }
                if (MoveToEnemyMelee(now))
                {
                    if (visible && CanShoot(aimPoint))
                    {
                        FaceTowards(enemy.position);
                        TryFireBurst(now, dist);
                    }
                    return;
                }
            }
            ChooseAttack(now, aimPoint, dist, visible);
        }

        void ChooseAttack(float now, Vector3 aimPoint, float dist, bool visible)
        {
            if (!enemy || weapon == null) return;
            if (!visible)
            {
                if (hasLastSeen && Flat(lastSeen - transform.position).sqrMagnitude > 4f)
                {
                    BeginEstablishLineOfFire(now);
                    return;
                }
                if (TryClaimOverwatch(now))
                {
                    BeginEnterOverwatch(now);
                    return;
                }
                BeginAssault(now);
                return;
            }
            if (dist > weapon.Range)
            {
                if (TryClaimAttackSlot(now, out _))
                {
                    BeginPressAttack(now);
                    return;
                }
                if (TryClaimOverwatch(now))
                {
                    BeginEnterOverwatch(now);
                    return;
                }
                BeginFlank(now, aimPoint);
                return;
            }
            if (!CanShoot(aimPoint))
            {
                ReleaseAttackSlot();
                if (schedule == ScheduleType.EstablishLineOfFire)
                {
                    if (TryClaimOverwatch(now))
                    {
                        BeginEnterOverwatch(now);
                        return;
                    }
                    BeginFlank(now, aimPoint);
                    return;
                }
                if (TryClaimAttackSlot(now, out _))
                {
                    BeginEstablishLineOfFire(now);
                    return;
                }
                if (TryClaimOverwatch(now))
                {
                    BeginEnterOverwatch(now);
                    return;
                }
                BeginFlank(now, aimPoint);
                return;
            }
            if (TryAltFire(now, dist, visible)) return;
            if (TryGrenade(now, dist, visible)) return;
            if (weapon.Kind == WeaponType.Shotgun && dist > MeleeRange && now < nextBurst)
            {
                if (inCover || TryClaimAttackSlot(now, out _))
                {
                    FaceTowards(enemy.position);
                    SetAttackActivity();
                    if (inCover) return;
                }
            }
            if (!TryClaimAttackSlot(now, out _))
            {
                FaceTowards(enemy.position);
                if (currentSquad == null || TryClaimOverwatch(now))
                {
                    if (currentSquad != null)
                    {
                        BeginEnterOverwatch(now);
                        return;
                    }
                }
                if (weapon.Kind == WeaponType.Shotgun && dist <= ShotgunMeleeFallback)
                {
                    if (MoveToEnemyMelee(now)) return;
                }
                BeginFlank(now, aimPoint);
                return;
            }
            if (moving) StopMoving();
            if (inCover && schedule == ScheduleType.RangeAttack && !visible)
            {
                inCover = false;
            }
            FaceTowards(enemy.position);
            SetSchedule(ScheduleType.RangeAttack, now);
            SetAttackActivity();
            TryFireBurst(now, dist);
        }

        #region possession

        Vector3 possessedAim;

        protected internal override float PossessedAttackInterval => weapon?.FireRate ?? .4f;
        protected internal override bool PossessedMovementLocked => base.PossessedMovementLocked || repelling;

        protected internal override void OnPossessed()
        {
            ReleaseTacticalSlot();
            enemy = null;
            hasLastSeen = inCover = bashPending = grenadePending = altFirePending = altFireFired = false;
            base.OnPossessed();
            SetState(NpcState.Combat);
            DrawWeapon();
        }

        protected internal override void OnPossessionEnded()
        {
            enemy = null;
            hasLastSeen = false;
            FinishReload();
            ResetThinkTimers();
            base.OnPossessionEnded();
        }

        protected override void PossessedTick(float now)
        {
            if (reloading && now >= reloadDone) FinishReload();
            if (grenadePending && now >= grenadeFireAt) ThrowGrenadeNow();
            if (altFirePending)
            {
                if (!altFireFired && now >= altFireFireAt) FireAltFire(now);
                if (now >= altFireFireAt + .35f) altFirePending = false;
            }
            UpdatePendingMelee(now);
            UpdateSpeechQueue(now);
        }

        bool PossessedBusy => repelling || PlayingOnce || reloading || bashPending || grenadePending || altFirePending;

        // hl2 never gave you the soldier's own trigger. little treat
        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            float now = Time.time;
            if (weapon == null || PossessedBusy) return false;
            DrawWeapon();
            if (reload || weapon.Clip <= 0)
            {
                if (weapon.Clip < weapon.MaxClip) StartReload(now);
                return false;
            }
            if (now < nextShot) return false;
            possessedAim = PossessionAimPoint(aim, 100f);
            FireWeapon();
            weapon.Clip--;
            nextShot = now + weapon.FireRate;
            HoldPossessedStance(weapon.Kind switch
            {
                WeaponType.Ar2 => "ACT_RANGE_ATTACK_AR2",
                WeaponType.Shotgun => "ACT_RANGE_ATTACK_SHOTGUN",
                _ => "ACT_RANGE_ATTACK_SMG1",
            }, Mathf.Max(.3f, weapon.FireRate));
            if (weapon.Clip <= 0) StartReload(now);
            return true;
        }

        // boot if they're close. elites get the energy ball, everyone else throws a grenade.
        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            float now = Time.time;
            if (PossessedBusy) return true;
            if (!PossessionAimVictim(aim, MeleeRange + .25f) && (PossessedAltFire(now) || PossessedGrenade(now, aim))) return true;
            if (now >= nextMeleeAttack) BeginMelee(now);
            return true;
        }

        bool PossessedAltFire(float now)
        {
            if (!IsElite || weapon?.Kind != WeaponType.Ar2 || Grenades < 1 || now < nextAltFire) return false;
            Vector3 origin = MuzzlePosition;
            altFireTarget = PossessedTarget();
            altFirePending = true;
            altFireFired = false;
            float duration = AltFireCharge;
            if (PlayAnyActivityOnce("ACT_COMBINE_AR2_ALTFIRE"))
                duration = Mathf.Clamp(Anim.SequenceDuration() * .6f, .3f, 1.2f);
            altFireFireAt = now + duration;
            if (AR2.Charge) AudioSource.PlayClipAtPoint(AR2.Charge, origin, .7f);
            GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "caltcharge", origin, (altFireTarget - origin).normalized);
            return true;
        }

        bool PossessedGrenade(float now, Vector3 aim)
        {
            if (IsElite || Grenades <= 0 || now < nextGrenade || Plugin.Instance == null || Plugin.Instance.GrenadePrefab == null) return false;
            grenadeTarget = PossessionAimPoint(aim, GrenadeMaxRange);
            // a bad arc is the player's own problem.
            GrenadeArc(GrenadeHandPosition, grenadeTarget, out grenadeVelocity);
            grenadePending = true;
            float duration = .62f;
            if (PlayAnyActivityOnce("ACT_COMBINE_THROW_GRENADE"))
                duration = Mathf.Clamp(Anim.SequenceDuration() * .6f, .25f, .95f);
            grenadeFireAt = now + duration;
            return true;
        }

        #endregion possession

        bool MeleeConditions(Vector3 aimPoint)
        {
            if (!enemy || !AGrunt.IsAlive(enemy)) return false;
            Vector3 flat = Flat(enemy.position - transform.position);
            float yDiff = Mathf.Abs(AGrunt.AimPoint(enemy).y - (transform.position.y + HullHeight * .55f));
            if (flat.sqrMagnitude > (MeleeRange + .25f) * (MeleeRange + .25f)) return false;
            if (yDiff > 64f * HU) return false;
            if (flat.sqrMagnitude > .01f && Vector3.Dot(Flat(transform.forward).normalized, flat.normalized) < MeleeMinDot) return false;
            return ClearLine(EyePosition(), aimPoint, enemy);
        }

        void BeginMelee(float now)
        {
            ReleaseTacticalSlot();
            inCover = false;
            if (moving) StopMoving();
            SetSchedule(ScheduleType.MeleeAttack, now);
            float duration = .45f;
            if (PlayAnyActivityOnce("ACT_MELEE_ATTACK1") && Anim && Anim.SequenceDuration() > .05f)
                duration = Mathf.Clamp(Anim.SequenceDuration() * .42f, .18f, .55f);
            bashPending = true;
            bashHitTime = now + duration;
            nextMeleeAttack = now + Mathf.Max(1.15f, duration + .75f);
            FaceTowards(enemy ? enemy.position : transform.position + transform.forward);
            Speak(KickLines[Random.Range(0, KickLines.Length)], 2);
            RadioChirp("copy");
            if (!IsNetworkReplica) GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "cmelee", MuzzlePosition, transform.forward);
        }

        void UpdatePendingMelee(float now)
        {
            if (bashPending && now >= bashHitTime)
            {
                bashPending = false;
                MeleeBashHit();
            }
        }

        void MeleeBashHit()
        {
            if (isDead || !enemy && !isBeingMindControlled) return;
            Vector3 forward = Flat(transform.forward);
            if (forward.sqrMagnitude < .01f) forward = transform.forward;
            forward.Normalize();
            Vector3 center = transform.position + Vector3.up * (HullHeight * .58f) + forward * (MeleeRange * .7f);
            var hits = Physics.OverlapSphere(center, MeleeHitRadius + .35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            Transform victim = null;
            Collider best = null;
            float bestDistance = float.PositiveInfinity;
            foreach (var hit in hits)
            {
                if (!hit || hit.transform.IsChildOf(transform) || !RetroPlayerTargets.IsAttackCollider(hit)) continue;
                var target = AGrunt.HitTarget(hit);
                if (target == null || !Hostile(target) && !PossessedCanHit(target)) continue;
                Vector3 flat = Flat(target.position - transform.position);
                if (flat.magnitude > MeleeRange + .75f) continue;
                float d = (hit.ClosestPoint(center) - center).sqrMagnitude;
                if (d >= bestDistance) continue;
                bestDistance = d;
                victim = target;
                best = hit;
            }
            if (victim == null)
            {
                PlaySoundAt("combine_shotgun_empty", center, .35f);
                return;
            }
            Vector3 point = best ? best.ClosestPoint(center) : AGrunt.AimPoint(victim);
            Vector3 dir = (AGrunt.AimPoint(victim) - WorldSpaceCenter()).normalized;
            if (dir.sqrMagnitude < .01f) dir = transform.forward;
            float damage = KickDamage;
            bool didHit = false;
            if (victim.TryGetComponent<GNPC>(out var npc))
            {
                if (npc && !npc.IsDead)
                {
                    npc.TakeDamage(damage, GTHealth.DamageType.Crush, point, -dir, "CombineSoldier");
                    didHit = true;
                }
            }
            else if (victim == GlobalGorillaTransform)
            {
                if (GTHealth.Instance)
                {
                    GTHealth.Instance.Damage(damage, GTHealth.DamageType.Crush, "CombineSoldier");
                    LaunchPlayer(Flat(dir) + Vector3.up * .15f, 6f);
                    didHit = true;
                }
            }
            else if (RetroPlayerTargets.DamageTarget(victim, damage, GTHealth.DamageType.Crush, "CombineSoldier", this))
            {
                didHit = true;
            }
            if (!didHit) return;
            BashHits++;
            PlaySoundAt("combine_bash", point, .85f);
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gunfire, point, .5f, .25f, true);
            if (!IsNetworkReplica) GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "cmelee", point, dir);
            if (enemy && !AGrunt.IsAlive(enemy)) nextMeleeAttack = Time.time;
        }

        protected override void HandleAnimEvent(StudioAnimLibrary.Event e)
        {
            if (e.id == 7 || e.id == 3007)
            {
                if (grenadePending)
                {
                    ThrowGrenadeNow();
                    return;
                }
            }
            if (string.Equals(e.name, "COMBINE_AE_ALTFIRE", StringComparison.OrdinalIgnoreCase))
            {
                if (altFirePending)
                {
                    FireAltFire(Time.time);
                    return;
                }
            }
            if (string.Equals(e.name, "COMBINE_AE_BEGIN_ALTFIRE", StringComparison.OrdinalIgnoreCase)) return;
            if (e.id == 2 || e.id == 3015)
            {
                if (reloading)
                {
                    FinishReload();
                    return;
                }
            }
            if (e.id == 3 || e.id == 3001)
            {
                if (bashPending)
                {
                    bashPending = false;
                    MeleeBashHit();
                    return;
                }
            }
            base.HandleAnimEvent(e);
        }

        protected override void OnStateChange(NpcState old, NpcState state)
        {
            base.OnStateChange(old, state);
            if (state == NpcState.Combat) DrawWeapon();
            if (state != NpcState.Combat)
            {
                ReleaseTacticalSlot();
                inCover = false;
                bashPending = false;
                reloading = false;
                grenadePending = false;
                altFirePending = false;
                altFireFired = false;
                if (state == NpcState.Idle) SetSchedule(ScheduleType.Idle, Time.time);
                else if (state == NpcState.Alert) SetSchedule(ScheduleType.Alert, Time.time);
            }
        }

        protected override void OnTakeDamage(float damage)
        {
            if (isDead || damage <= .01f) return;
            float now = Time.time;
            if (now - lastDamageTime > 2.5f) recentDamage = 0f;
            recentDamage += damage;
            lastDamageTime = now;
            if (State == NpcState.Idle)
            {
                SetState(NpcState.Alert);
                if (now >= nextAlertSound)
                {
                    nextAlertSound = now + 2f;
                    HeardSomething();
                }
            }
            if (now >= nextPainSound)
            {
                nextPainSound = now + 1f;
                float ratio = maxHealth > 0f ? currentHealth / maxHealth : 0f;
                string group = PainLines[Random.Range(0, PainLines.Length)];
                if (!heavyPainPlayed && ratio < .25f)
                {
                    heavyPainPlayed = true;
                    lightPainPlayed = true;
                }
                else if (!lightPainPlayed && ratio > .8f)
                {
                    lightPainPlayed = true;
                }
                Speak(group, 2);
            }
            if (!heavyCoverSpoken && recentDamage >= maxHealth * .45f)
            {
                heavyCoverSpoken = true;
                Speak("COMBINE_COVER", 1);
                RadioChirp("cover");
            }
        }

        static void PlayDeathVoice(GameObject body)
        {
            if (!body) return;
            var sentences = SentencesSystem.Instance;
            if (sentences == null) return;
            var source = body.AddEmitter();
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.5f;
            source.maxDistance = 30f;
            source.playOnAwake = false;
            sentences.PlayRandomSentence("COMBINE_DIE", source);
        }

        protected override void OnDie()
        {
            SetState(NpcState.Dead);
            var mates = new List<CombineSoldier>();
            var squad = currentSquad;
            if (squad != null)
            {
                foreach (var member in squad.SquadMembers)
                    if (member.NPC is CombineSoldier other && other && other != this && !other.IsDead) mates.Add(other);
            }
            LeaveSquad();
            ReleaseTacticalSlot();
            bashPending = false;
            reloading = false;
            grenadePending = false;
            altFirePending = false;
            altFireFired = false;
            repelling = false;
            CleanupRope();
            if (squad != null && squad.NumMembers == 0) squadSlots.Remove(squad);
            bool alone = mates.Count <= 1;
            foreach (var mate in mates)
                if (mate) mate.NotifySquadmateDeath(alone);
            var body = BecomeRagdoll();
            PlayDeathVoice(body);
            Destroy(gameObject, .05f);
        }
    }
}
