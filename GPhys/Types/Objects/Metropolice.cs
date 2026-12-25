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
    public sealed class Metropolice : GActor
    {
        public enum WeaponType { Pistol, Smg1, Stunstick }

        sealed class WeaponState
        {
            public WeaponType Kind;
            public string ClassName;
            public int Clip, MaxClip, ReserveClips;
            public float FireRate, Damage, Spread;
            public int MinBurst, MaxBurst;
            public GameObject Model;
            public Transform Muzzle;
            public SkinnedMeshRenderer[] Renderers;
        }

        sealed class AttackSlots
        {
            public Metropolice First, Second;
            public float FirstUntil, SecondUntil;
        }

        const float NormalHealth = 40f;
        const float SimpleHealth = 26f;
        const float SquadRange = 18f;
        const int MaxSquadMembers = 4;
        const float EnemyMemory = 6f;
        const float PistolMaxRange = 1500f * HU;
        const float SmgMaxRange = 1400f * HU;
        const float PistolModifyMin = 15f * 12f * HU;
        const float PistolModifyMax = 150f * 12f * HU;
        const float CloseAwareness = 3f;
        const float MeleeRange = 48f * HU;
        const float MeleeHitRadius = 24f * HU + .25f;
        const float ShoveRange = 48f * HU + .25f;
        const float WarningNoticeRange = 128f * HU;
        const float RepelSpeed = 4f;
        const int MaxWarnings = 3;

        static readonly List<Metropolice> officers = new();
        static readonly Dictionary<Squad, AttackSlots> squadSlots = new();
        static readonly Dictionary<string, AudioClip> optionalSounds = new();
        static readonly string[] WalkLeft = { "metropolice_tile1", "metropolice_tile2" };
        static readonly string[] WalkRight = { "metropolice_tile3", "metropolice_tile4" };
        static readonly string[] RunLeft = { "metropolice_gear1", "metropolice_gear3", "metropolice_gear5" };
        static readonly string[] RunRight = { "metropolice_gear2", "metropolice_gear4", "metropolice_gear6" };
        static readonly string[] HarrassLines = { "METROPOLICE_BACK_UP_A", "METROPOLICE_BACK_UP_B", "METROPOLICE_BACK_UP_C" };

        public WeaponType StartWeapon = WeaponType.Pistol;
        public bool WeaponDrawn;
        public bool Simple;
        public bool MidRangeAttack;
        public bool AllowChatter = true;
        public bool LookEnabled = true;
        public bool Patrolling;
        public bool ManhackTossEnabled = true;
        public string PoliceGoal = string.Empty;
        public int PistolClips = 5;
        public int SmgClips = 5;
        public int Manhacks = 1;
        public bool PlayerCriminal = true;
        public bool StartPrecriminal;

        protected Transform enemy;
        protected Vector3 lastSeen;
        protected float lastContact = -100f;
        protected float lastEnemyTime = -100f;
        protected bool hasLastSeen;

        WeaponState weapon;
        AudioSource radioVoice;
        AudioSource stepSource;
        float nextSight, nextSquadSearch, nextPath, nextIdleChatter, nextPainSound, nextLostSound, nextLeaderCall, nextAlertSound;
        float radioReady, nextGlobalRadio, queuedUntil;
        float reloadDone, coverUntil, nextCoverCheck, lastDamageTime = -100f;
        float recentDamage;
        int burstLeft;
        float nextShot, nextBurst;
        float nextLookAdd;
        bool reloading, inCover, outOfAmmoSpoken, heavyPainPlayed, lightPainPlayed, heavyCoverSpoken, playerHarassed;
        string queuedRadio;
        int queuedPriority;
        ManHack deployedManhack;
        LineRenderer rope;
        Material ropeMaterial;
        Vector3 repelStart, repelLanding;
        bool repelling, manhackActive, meleeSwingPending, shovePending, playerNoticed;
        float nextManhack, nextMeleeSwing, meleeHitTime, nextShoveTime, shoveHitTime, nextBatonSparkAt, lastPlayerHit = -100f;

        public bool HasWeapon => weapon != null;
        public bool HasBaton => weapon != null && weapon.Kind == WeaponType.Stunstick;
        public bool BatonActive { get; private set; }
        public int PlayerWarnings { get; private set; }
        public int PlayerHits { get; private set; }
        public bool IsRepelling => repelling;
        public bool CanDeployManhack => !isDead && Manhacks > 0 && (!deployedManhack || deployedManhack.IsDead) && Time.time >= nextManhack;
        public ManHack DeployedManhack => deployedManhack;
        public WeaponType CurrentWeapon => weapon != null ? weapon.Kind : StartWeapon;
        public int CurrentClip => weapon != null ? weapon.Clip : 0;
        public int ReserveClips => weapon != null ? weapon.ReserveClips : 0;
        public bool IsReloading => reloading;
        public bool InCover => inCover;
        public bool HasAttackSlot { get; private set; }
        public override string NpcClass => "Combine";
        public override string FaceName => "MetropoliceFace";
        public override string LibraryName => "MetropoliceAnims";

        protected override void InitializeGNPC()
        {
            maxHealth = Simple ? SimpleHealth : NormalHealth;
            isCombine = true;
            isDangerous = true;
            if (StartPrecriminal) PlayerCriminal = false;
            nextShoveTime = Time.time + 1f;
            base.InitializeGNPC();
            currentHealth = maxHealth;
            officers.Add(this);
            nextIdleChatter = Time.time + Random.Range(4f, 9f);
            ResetThinkTimers();
        }

        void ResetThinkTimers()
        {
            nextSight = Time.time;
            nextSquadSearch = Time.time;
            nextPath = Time.time;
        }

        protected override void OnBodyBuilt()
        {
            base.OnBodyBuilt();
            EnsureVoice();
            EnsureStepSource();
            if (!IsNetworkReplica && StartWeapon != WeaponType.Pistol) WeaponDrawn = true;
            BuildWeapon(StartWeapon);
            ApplyWeaponVisibility();
            if (StartWeapon == WeaponType.Stunstick && WeaponDrawn) SetBatonState(true);
        }

        protected override void OnDestroy()
        {
            officers.Remove(this);
            ReleaseAttackSlot();
            CleanupRope();
            deployedManhack = null;
            if (weapon?.Model) Destroy(weapon.Model);
            base.OnDestroy();
        }

        public void EquipWeapon(WeaponType kind, bool drawn = true)
        {
            StartWeapon = kind;
            WeaponDrawn = drawn;
            if (kind != WeaponType.Stunstick) BatonActive = false;
            BuildWeapon(kind);
            ApplyWeaponVisibility();
            if (kind == WeaponType.Stunstick && drawn) SetBatonState(true);
            PublishAppearance();
        }

        public void SetWeaponDrawn(bool drawn)
        {
            if (WeaponDrawn == drawn) return;
            WeaponDrawn = drawn;
            ApplyWeaponVisibility();
            if (weapon?.Kind == WeaponType.Stunstick) SetBatonState(drawn);
            PublishAppearance();
        }

        public void SetBatonState(bool active)
        {
            if (weapon?.Kind != WeaponType.Stunstick)
            {
                BatonActive = false;
                return;
            }
            if (BatonActive == active) return;
            BatonActive = active;
            if (IsNetworkReplica) return;
            PlaySoundAt(active ? "stunstick_activate" : "stunstick_deactivate", MuzzlePosition, .7f);
            if (active)
            {
                EmitStunstickSpark(MuzzlePosition, transform.forward);
                PlayAnyActivityOnce("ACT_ACTIVATE_BATON");
            }
            else
            {
                PlayAnyActivityOnce("ACT_DEACTIVATE_BATON");
            }
            GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, active ? "mpbatonon" : "mpbatonoff", MuzzlePosition, transform.forward);
        }

        void DrawWeapon()
        {
            if (!WeaponDrawn) SetWeaponDrawn(true);
        }

        void BuildWeapon(WeaponType kind)
        {
            if (weapon?.Model) Destroy(weapon.Model);
            weapon = kind switch
            {
                WeaponType.Smg1 => new WeaponState
                {
                    Kind = kind, ClassName = "weapon_smg1", MaxClip = 45, FireRate = .075f, Damage = 3f, Spread = 5f,
                    MinBurst = 2, MaxBurst = 5,
                },
                WeaponType.Stunstick => new WeaponState
                {
                    Kind = kind, ClassName = "weapon_stunstick", MaxClip = 1, FireRate = .3f, Damage = 40f, Spread = 0f,
                    MinBurst = 1, MaxBurst = 1,
                },
                _ => new WeaponState
                {
                    Kind = kind, ClassName = "weapon_pistol", MaxClip = 18, FireRate = .5f, Damage = 3f, Spread = 5f,
                    MinBurst = 2, MaxBurst = 8,
                },
            };
            weapon.ReserveClips = kind == WeaponType.Smg1 ? SmgClips : kind == WeaponType.Pistol ? PistolClips : 0;
            weapon.Clip = weapon.MaxClip;
            burstLeft = 0;
            nextShot = Time.time;
            nextBurst = Time.time;
            reloading = false;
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
                WeaponType.Smg1 => "cit_prop_w_smg1",
                WeaponType.Stunstick => "cit_prop_w_stunstick",
                _ => "cit_prop_w_pistol",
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
                Log.Warn("Metropolice prop or joint unavailable: " + key);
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
            if (weapon?.Kind != WeaponType.Stunstick && BatonActive) BatonActive = false;
            if (weapon?.Kind == WeaponType.Stunstick && !WeaponDrawn && BatonActive) BatonActive = false;
        }

        void PublishAppearance()
        {
            if (IsNetworkReplica || isDead) return;
            GPhys.PhysNetwork.PhysNetworking.PublishNpcVoice(this, AppearanceToken, 0);
        }

        protected override string AppearanceToken => "app-" + (int)StartWeapon + "-" + (WeaponDrawn ? 1 : 0);

        protected override void ApplyAppearanceToken(string token)
        {
            var p = token.Split('-');
            if (p.Length < 3 || !int.TryParse(p[1], out int kind) || !int.TryParse(p[2], out int drawn)) return;
            StartWeapon = kind == (int)WeaponType.Smg1 ? WeaponType.Smg1 : kind == (int)WeaponType.Stunstick ? WeaponType.Stunstick : WeaponType.Pistol;
            WeaponDrawn = drawn != 0;
            if (!Actor) return;
            if (weapon == null || weapon.Kind != StartWeapon) BuildWeapon(StartWeapon);
            ApplyWeaponVisibility();
            if (StartWeapon == WeaponType.Stunstick && WeaponDrawn) SetBatonState(true);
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

        protected override string IdleActivity
        {
            get
            {
                if (weapon == null || !WeaponDrawn) return "ACT_IDLE";
                if (weapon.Kind == WeaponType.Stunstick)
                    return State == NpcState.Combat || State == NpcState.Alert || BatonActive ? "ACT_IDLE_ANGRY_MELEE" : "ACT_IDLE";
                if (weapon.Kind == WeaponType.Smg1)
                    return State == NpcState.Combat ? "ACT_IDLE_ANGRY_SMG1" : "ACT_IDLE_SMG1";
                return State == NpcState.Combat || State == NpcState.Alert ? "ACT_IDLE_ANGRY_PISTOL" : "ACT_IDLE_PISTOL";
            }
        }

        protected override string WalkActivity
        {
            get
            {
                if (weapon?.Kind == WeaponType.Stunstick)
                    return State == NpcState.Combat ? "ACT_WALK_ANGRY" : "ACT_WALK";
                if (weapon?.Kind == WeaponType.Smg1)
                    return State == NpcState.Combat ? "ACT_WALK_AIM_RIFLE" : "ACT_WALK_RIFLE";
                return State == NpcState.Combat ? "ACT_WALK_AIM_PISTOL" : "ACT_WALK";
            }
        }

        protected override string RunActivity
        {
            get
            {
                if (weapon?.Kind == WeaponType.Stunstick)
                    return State == NpcState.Combat ? "ACT_RUN_AIM_PISTOL" : "ACT_RUN";
                if (weapon?.Kind == WeaponType.Smg1)
                    return State == NpcState.Combat ? "ACT_RUN_AIM_RIFLE" : "ACT_RUN_RIFLE";
                return State == NpcState.Combat ? "ACT_RUN_AIM_PISTOL" : "ACT_RUN";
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

        void EmitStunstickSpark(Vector3 position, Vector3 direction)
        {
            if (!HL2FXLibrary.Ready) return;
            Vector3 dir = direction.sqrMagnitude > .001f ? direction.normalized : transform.forward;
            HL2FXLibrary.Instance.Sparks(position, 1, 1, dir);
        }

        static void LaunchPlayer(Vector3 direction, float strength)
        {
            if (!GTHealth.Instance || direction.sqrMagnitude < .0001f) return;
            float scale = ModdingLockedMeasures.isInModdedLobby ? strength : Mathf.Min(strength, .95f);
            GTHealth.Instance.DoLaunch(direction.normalized * scale);
        }

        static void DropPlayerObjects()
        {
            if (HEVSuit.Instance != null) HEVSuit.Instance.ForceDropCarriedObjects();
            var player = GorillaLocomotion.GTPlayer.Instance;
            if (!player) return;
            foreach (var gun in player.GetComponentsInChildren<GravGun>(true)) gun.ForceRelease();
        }

        void EnsureVoice()
        {
            if (radioVoice) return;
            radioVoice = gameObject.AddEmitter();
            radioVoice.spatialBlend = 1f;
            radioVoice.rolloffMode = AudioRolloffMode.Linear;
            radioVoice.minDistance = 1.5f;
            radioVoice.maxDistance = 28f;
            radioVoice.playOnAwake = false;
            radioVoice.dopplerLevel = 0f;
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
            if (!radioVoice || sentences == null) return false;
            if (!sentences.PlayRandomSentence(group, radioVoice)) return false;
            float now = Time.time;
            radioReady = now + 1.1f;
            nextGlobalRadio = now + .25f;
            if (!IsNetworkReplica && group.Length <= 77)
                GPhys.PhysNetwork.PhysNetworking.PublishNpcVoice(this, "mp-" + group, 0);
            return true;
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

        internal override void ReplayNpcVoice(string token, float value)
        {
            if (token.StartsWith("app-", StringComparison.Ordinal))
            {
                ApplyAppearanceToken(token);
                if (!Actor) BuildBody();
                return;
            }
            if (token.StartsWith("mp-", StringComparison.Ordinal))
            {
                string group = token.Substring(3);
                if (group.StartsWith("METROPOLICE_", StringComparison.Ordinal) && !isDead)
                {
                    EnsureVoice();
                    SentencesSystem.Instance?.PlayRandomSentence(group, radioVoice);
                }
                return;
            }
            base.ReplayNpcVoice(token, value);
        }

        public void AlertSound()
        {
            Speak("METROPOLICE_GO_ALERT", 1);
        }

        public void FoundEnemySound()
        {
            Speak("METROPOLICE_REFIND_ENEMY", 2);
        }

        public void LostEnemySound()
        {
            float now = Time.time;
            if (now < nextLostSound) return;
            bool longLost = enemy == null || now - lastContact > 10f;
            string group = longLost ? "METROPOLICE_LOST_LONG" : "METROPOLICE_LOST_SHORT";
            if (Speak(group, 0)) nextLostSound = now + Random.Range(5f, 15f);
        }

        public void HeardSomething()
        {
            Speak("METROPOLICE_HEARD_SOMETHING", 1);
        }

        public void AnnounceOutOfAmmo()
        {
            Speak("METROPOLICE_COVER_NO_AMMO", 1);
        }

        public void AnnounceLowAmmo()
        {
            Speak("METROPOLICE_COVER_LOW_AMMO", 0);
        }

        public void AnnounceTakeCoverFromDanger()
        {
            Speak("METROPOLICE_DANGER", 2);
        }

        public void DeathSound()
        {
            Speak("METROPOLICE_DIE", 3, true);
        }

        static string TargetSuffix(Transform target)
        {
            if (!target) return null;
            if (target == GlobalGorillaTransform) return "PLAYER";
            if (target.GetComponentInParent<BaseZombie>() || target.GetComponentInParent<RetroZombie>()) return "ZOMBIES";
            if (target.GetComponentInParent<Antlion>() || target.GetComponentInParent<AntlionGuard>() ||
                target.GetComponentInParent<ClassicAntlion>() || target.GetComponentInParent<ClassicAntlionGuard>()) return "BUGS";
            if (target.GetComponentInParent<Headcrab>() || target.GetComponentInParent<Barnacle>() ||
                target.GetComponentInParent<RetroBarnacle>() || target.GetComponentInParent<BigMama>() ||
                target.GetComponentInParent<Gonarch>()) return "PARASITES";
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
            if (leader is Metropolice officer) return officer.enemy != target;
            return true;
        }

        public void AnnounceEnemyType(Transform target)
        {
            if (!target || !ShouldAnnounceToSquad(target)) return;
            string suffix = TargetSuffix(target);
            Speak(suffix == null ? "METROPOLICE_MONST" : "METROPOLICE_MONST_" + suffix, 2);
        }

        public void AnnounceEnemyKill(Transform target)
        {
            if (!target) return;
            string suffix = TargetSuffix(target);
            Speak("METROPOLICE_KILL_" + (suffix ?? "MONST"), 2);
        }

        internal void NotifySquadmateDeath(bool lastOfSquad)
        {
            if (isDead) return;
            if (!string.IsNullOrEmpty(queuedRadio)) queuedRadio = null;
            Speak(lastOfSquad ? "METROPOLICE_LAST_OF_SQUAD" : "METROPOLICE_MAN_DOWN", 1);
        }

        void IdleSpeech(float now)
        {
            if (!AllowChatter || isDead || IsNetworkReplica || moving || queuedRadio != null) return;
            nextIdleChatter = now + Random.Range(5f, 12f);
            var player = GlobalGorillaTransform;
            float nearDistance = 128f * HU;
            if (player && !playerHarassed && (player.position - transform.position).sqrMagnitude < nearDistance * nearDistance)
            {
                if (Speak("METROPOLICE_IDLE_HARASS_PLAYER", 0))
                {
                    playerHarassed = true;
                    return;
                }
            }
            Metropolice mate = null;
            if (currentSquad != null)
            {
                foreach (var member in currentSquad.SquadMembers)
                {
                    if (member.NPC is Metropolice other && other && other != this && !other.IsDead && other.enemy == null)
                    {
                        mate = other;
                        if (Random.value < .5f) break;
                    }
                }
            }
            if (mate != null)
            {
                string question = Random.value < .5f ? "METROPOLICE_IDLE_CHECK" : "METROPOLICE_IDLE_QUEST";
                if (Speak(question, 0))
                {
                    string answer = question.EndsWith("CHECK", StringComparison.Ordinal) ? "METROPOLICE_IDLE_CLEAR" : "METROPOLICE_IDLE_ANSWER";
                    mate.ScheduleTask(() =>
                    {
                        if (mate && !mate.isDead && mate.enemy == null) mate.SpeakGroup(answer, 0);
                    }, Random.Range(2.5f, 3.6f));
                    return;
                }
            }
            Speak("METROPOLICE_IDLE", 0);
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
            foreach (var other in officers)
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
            Metropolice source = null;
            Transform shared = null;
            Vector3 seen = default;
            float newest = -100f;
            foreach (var member in currentSquad.SquadMembers)
            {
                if (member.NPC is not Metropolice other || !other || other == this || other.IsDead || !other.enemy) continue;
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
                if (member.NPC is not Metropolice other || !other || other.IsDead) continue;
                if (other == this) return index;
                index++;
            }
            return index;
        }

        bool Hostile(Transform target)
        {
            if (!target || target == transform || !AGrunt.IsAlive(target)) return false;
            if (SourceMapCanTarget?.Invoke(target) is bool hostile) return hostile;
            if (target == GlobalGorillaTransform) return PlayerCriminal && noTarget.GetInt() == 0;
            if (!target.TryGetComponent<GNPC>(out var npc)) return false;
            if (npc is Metropolice || npc.NpcClass.Equals("Combine", StringComparison.OrdinalIgnoreCase)) return false;
            if (currentSquad != null && npc.currentSquad == currentSquad) return false;
            if (npc is GPlayerAlly || npc is Citizen || npc is Scientist || npc is Vortigaunt) return true;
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
            float range = (MidRangeAttack ? 3500f * HU : 2048f * HU);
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

        protected override void Think()
        {
            if (isDead || IsNetworkReplica || repelling) return;
            float now = Time.time;
            UpdatePendingMelee(now);
            UpdateManhack(now);
            UpdateSpeechQueue(now);
            if (now >= nextSquadSearch)
            {
                nextSquadSearch = now + 2f;
                FindSquad();
                ShareSquadEnemy(now);
            }
            UpdateEnemy(now);
            if (!PlayerCriminal && enemy == null)
            {
                PolicingThink(now);
                if (Actor)
                {
                    Actor.Enemy = null;
                    Actor.EnemyVisible = false;
                }
                return;
            }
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

        public void SetPlayerCriminal(bool criminal)
        {
            if (PlayerCriminal == criminal) return;
            PlayerCriminal = criminal;
            if (criminal) return;
            PlayerWarnings = 0;
            PlayerHits = 0;
            playerNoticed = false;
            shovePending = false;
            meleeSwingPending = false;
            if (enemy == GlobalGorillaTransform)
            {
                enemy = null;
                hasLastSeen = false;
                lastEnemyTime = Time.time;
                if (State == NpcState.Combat) SetState(NpcState.Alert);
            }
        }

        public void IncrementPlayerCriminalStatus()
        {
            if (isDead) return;
            var player = GlobalGorillaTransform;
            if (player && Actor) Actor.AddLookTarget(player, .8f, 5f);
            if (PlayerWarnings < MaxWarnings) PlayerWarnings++;
            if (PlayerWarnings >= MaxWarnings - 1 && weapon?.Kind == WeaponType.Stunstick)
            {
                DrawWeapon();
                SetBatonState(true);
            }
            AnnounceHarrassment();
        }

        public void AnnounceHarrassment()
        {
            string line = HarrassLines[Random.Range(0, HarrassLines.Length)];
            Speak(line, 2);
        }

        public void ShovePlayer()
        {
            if (isDead || shovePending) return;
            BeginShove(Time.time);
        }

        public void AdministerJustice()
        {
            if (isDead) return;
            if (PlayerWarnings < MaxWarnings) PlayerWarnings = MaxWarnings;
            PlayerCriminal = true;
            var player = GlobalGorillaTransform;
            if (!player || !AGrunt.IsAlive(player) || noTarget.GetInt() > 0) return;
            enemy = player;
            lastSeen = player.position;
            hasLastSeen = true;
            lastContact = Time.time;
            nextMeleeSwing = Time.time + .25f;
            SetState(NpcState.Combat);
            DrawWeapon();
            if (weapon?.Kind == WeaponType.Stunstick) SetBatonState(true);
            Speak("METROPOLICE_ARREST_IN_POS", 2);
        }

        void PolicingThink(float now)
        {
            RelaxAim();
            var player = GlobalGorillaTransform;
            if (!player || !AGrunt.IsAlive(player) || noTarget.GetInt() > 0)
            {
                playerNoticed = false;
                if (moving) StopMoving();
                if (State == NpcState.Combat) SetState(NpcState.Alert);
                if (now >= nextIdleChatter) IdleSpeech(now);
                return;
            }
            if (moving) StopMoving();
            if (State == NpcState.Combat) SetState(NpcState.Alert);
            if (State == NpcState.Idle) SetState(NpcState.Alert);
            float dist = Flat(player.position - transform.position).magnitude;
            if (dist > WarningNoticeRange)
            {
                playerNoticed = false;
                if (now >= nextIdleChatter) IdleSpeech(now);
                return;
            }
            FaceTowards(player.position);
            if (Actor && now >= nextLookAdd)
            {
                nextLookAdd = now + .5f;
                Actor.AddLookTarget(player, .8f, 5f);
            }
            if (!playerNoticed)
            {
                playerNoticed = true;
                Speak("METROPOLICE_FREEZE", 1);
            }
            SetAim(AGrunt.AimPoint(player) - MuzzlePosition, true);
            if (now - lastPlayerHit > 3f) PlayerHits = 0;
            if (dist > ShoveRange || now < nextShoveTime || shovePending || PlayerHits >= 3) return;
            BeginShove(now);
        }

        void BeginShove(float now)
        {
            if (shovePending) return;
            IncrementPlayerCriminalStatus();
            shovePending = true;
            nextShoveTime = now + 1.2f;
            float duration = .25f;
            string anim = PlayerWarnings >= MaxWarnings ? "ACT_MELEE_ATTACK_SWING" : "ACT_PUSH_PLAYER";
            if (PlayAnyActivityOnce(anim, "ACT_PUSH_PLAYER", "ACT_MELEE_ATTACK_SWING"))
            {
                if (Anim && Anim.SequenceDuration() > .05f)
                    duration = Mathf.Clamp(Anim.SequenceDuration() * .45f, .15f, .45f);
            }
            shoveHitTime = now + duration;
        }

        void UpdatePendingMelee(float now)
        {
            if (shovePending && now >= shoveHitTime)
            {
                shovePending = false;
                ShovePlayerHit();
            }
            if (meleeSwingPending && now >= meleeHitTime)
            {
                meleeSwingPending = false;
                StunstickHit();
            }
        }

        void ShovePlayerHit()
        {
            if (isDead) return;
            if (isBeingMindControlled)
            {
                Vector3 reach = transform.position + Vector3.up * 1.05f + transform.forward * (ShoveRange * .6f);
                if (PossessedMelee(reach, MeleeHitRadius, 5f, GTHealth.DamageType.Crush, out _)) PlaySoundAt("metropolice_shove", WorldSpaceCenter(), .85f);
                return;
            }
            var player = GlobalGorillaTransform;
            if (!player || !AGrunt.IsAlive(player)) return;
            Vector3 to = player.position - transform.position;
            if (Flat(player.position - transform.position).magnitude > ShoveRange + .7f) return;
            PlayerHits++;
            lastPlayerHit = Time.time;
            Vector3 push = Flat(to).normalized;
            if (push.sqrMagnitude < .01f) push = Flat(transform.forward).normalized;
            if (push.sqrMagnitude < .01f) push = transform.forward;
            FaceTowards(player.position);
            LaunchPlayer(push, 6.5f);
            DropPlayerObjects();
            PlaySoundAt("metropolice_shove", WorldSpaceCenter(), .85f);
            if (PlayerWarnings >= MaxWarnings) AdministerJustice();
        }

        void UpdateManhack(float now)
        {
            if (!manhackActive && !deployedManhack) return;
            if (deployedManhack && !deployedManhack.IsDead) return;
            manhackActive = false;
            deployedManhack = null;
            if (!isDead) Speak("METROPOLICE_MANHACK_KILLED", 1);
            nextManhack = now + Random.Range(1.5f, 3f);
        }

        public bool DeployManhack()
        {
            UpdateManhack(Time.time);
            if (!ManhackTossEnabled || isDead || Manhacks <= 0) return false;
            if (deployedManhack && !deployedManhack.IsDead) return false;
            if (Time.time < nextManhack) return false;
            var plugin = Plugin.Instance;
            if (plugin == null)
            {
                nextManhack = Time.time + 2f;
                return false;
            }
            Vector3 forward = Flat(transform.forward);
            if (forward.sqrMagnitude < .01f) forward = transform.forward;
            forward.Normalize();
            Vector3 spawn = ManhackSpawnPosition();
            Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);
            var spawned = plugin.SpawnManHack(spawn, rotation);
            if (spawned == null)
            {
                nextManhack = Time.time + 2f;
                return false;
            }
            if (spawned is not ManHack hack)
            {
                Destroy(spawned.gameObject);
                nextManhack = Time.time + 2f;
                return false;
            }
            Manhacks = Mathf.Max(0, Manhacks - 1);
            deployedManhack = hack;
            manhackActive = true;
            nextManhack = Time.time + 1.5f;
            Transform target = isBeingMindControlled ? PossessionAimVictim(PossessionAimDirection, 40f) :
                enemy && AGrunt.IsAlive(enemy) ? enemy : Look();
            if (target)
            {
                hack.currentTarget = target;
                hack.m_bDoSwarmBehavior = true;
            }
            hack.m_bHeld = false;
            var body = hack.rb ? hack.rb : hack.TryGetComponent<Rigidbody>(out var found) ? found : null;
            if (body)
            {
                Vector3 right = transform.right * Random.Range(-1f, 1f) * 16f * HU;
                body.linearVelocity = forward * (250f * HU) + right + Vector3.up * (250f * HU);
            }
            PlaySoundAt("metropolice_manhack_deploy", spawn, .8f);
            Speak("METROPOLICE_DEPLOY_MANHACK", 2, true);
            if (!IsNetworkReplica) GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "mpmanhack", spawn, rotation.eulerAngles);
            PlayAnyActivityOnce("ACT_METROPOLICE_DEPLOY_MANHACK", "ACT_MELEE_ATTACK_SWING");
            return true;
        }

        Vector3 ManhackSpawnPosition()
        {
            if (Actor?.Rig != null)
            {
                var hand = Actor.Rig.Bone("LHand") ?? Actor.Rig.Bone("ValveBiped.Bip01_L_Hand");
                if (hand) return hand.position + transform.forward * .15f;
            }
            return transform.position + transform.forward * .45f - transform.right * .28f + Vector3.up * 1.2f;
        }

        void StunstickCombatThink(float now, bool visible, float dist)
        {
            if (!enemy || !AGrunt.IsAlive(enemy)) return;
            ReleaseAttackSlot();
            if (!BatonActive) SetBatonState(true);
            if (now >= nextBatonSparkAt)
            {
                nextBatonSparkAt = now + Random.Range(.35f, .85f);
                EmitStunstickSpark(MuzzlePosition, transform.forward);
            }
            Vector3 targetPos = hasLastSeen ? lastSeen : enemy.position;
            if (!visible || Flat(enemy.position - transform.position).magnitude > MeleeRange)
            {
                FaceTowards(targetPos);
                if (now >= nextPath)
                {
                    nextPath = now + .35f;
                    if (!MoveTo(targetPos, RunActivity, Mathf.Max(.4f, MeleeRange * .8f)) && moving) StopMoving();
                }
                if (Arrived) StopMoving();
                return;
            }
            if (moving) StopMoving();
            FaceTowards(enemy.position);
            if (meleeSwingPending || now < nextMeleeSwing) return;
            SwingStunstick(now);
        }

        void SwingStunstick(float now)
        {
            float duration = .24f;
            if (PlayAnyActivityOnce("ACT_MELEE_ATTACK_SWING", "ACT_MELEE_ATTACK_THRUST"))
            {
                if (Anim && Anim.SequenceDuration() > .05f)
                    duration = Mathf.Clamp(Anim.SequenceDuration() * .42f, .12f, .35f);
            }
            meleeSwingPending = true;
            meleeHitTime = now + duration;
            nextMeleeSwing = now + Random.Range(1.0f, 1.75f);
            PlaySoundAt("stunstick_swing", MuzzlePosition, .7f);
            if (!IsNetworkReplica) GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "mpbatonswing", MuzzlePosition, transform.forward);
        }

        void StunstickHit()
        {
            if (isDead || weapon == null || weapon.Kind != WeaponType.Stunstick) return;
            Vector3 center = transform.position + Vector3.up * 1.05f + transform.forward * (MeleeRange * .65f);
            var hits = Physics.OverlapSphere(center, MeleeHitRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            Transform victim = null;
            Collider best = null;
            float bestDistance = float.PositiveInfinity;
            foreach (var hit in hits)
            {
                if (!hit || hit.transform.IsChildOf(transform) || !RetroPlayerTargets.IsAttackCollider(hit)) continue;
                var target = AGrunt.HitTarget(hit);
                if (target == null || !Hostile(target) && !PossessedCanHit(target)) continue;
                float d = (hit.ClosestPoint(center) - center).sqrMagnitude;
                if (d >= bestDistance) continue;
                bestDistance = d;
                victim = target;
                best = hit;
            }
            if (victim == null)
            {
                PlaySoundAt("stunstick_swing", MuzzlePosition, .45f);
                return;
            }
            Vector3 point = best ? best.ClosestPoint(center) : AGrunt.AimPoint(victim);
            Vector3 dir = (AGrunt.AimPoint(victim) - WorldSpaceCenter()).normalized;
            if (dir.sqrMagnitude < .01f) dir = transform.forward;
            bool playerTarget = RetroPlayerTargets.IsPlayer(victim);
            float damage = playerTarget ? 10f : weapon.Damage;
            bool didHit = false;
            if (victim.TryGetComponent<GNPC>(out var npc))
            {
                if (npc && !npc.IsDead)
                {
                    npc.TakeDamage(damage, GTHealth.DamageType.Shock, point, -dir, "Metropolice");
                    didHit = true;
                }
            }
            else if (victim == GlobalGorillaTransform)
            {
                if (GTHealth.Instance)
                {
                    GTHealth.Instance.Damage(damage, GTHealth.DamageType.Shock, "Metropolice");
                    LaunchPlayer(Flat(dir) + Vector3.up * .08f, 12.5f);
                    DropPlayerObjects();
                    didHit = true;
                }
            }
            else if (RetroPlayerTargets.DamageTarget(victim, damage, GTHealth.DamageType.Shock, "Metropolice", this))
            {
                didHit = true;
            }
            if (!didHit) return;
            PlaySoundAt("stunstick_hit", point, .9f);
            EmitStunstickSpark(point, -dir);
            if (!IsNetworkReplica) GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "mpbaton", point, dir);
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gunfire, point, .5f, .25f, true);
        }

        void UpdateEnemy(float now)
        {
            if (enemy != null && !AGrunt.IsAlive(enemy))
            {
                var killed = enemy;
                enemy = null;
                lastEnemyTime = now;
                hasLastSeen = false;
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
                    Speak("METROPOLICE_OVER_HERE", 0);
                }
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

        float PistolDistanceFactor(float dist) => Mathf.Clamp01(Mathf.InverseLerp(PistolModifyMin, PistolModifyMax, dist));

        int BurstMin(float dist)
        {
            if (weapon?.Kind == WeaponType.Smg1) return weapon.MinBurst;
            return Mathf.Max(1, (int)Mathf.Lerp(4f, 2f, PistolDistanceFactor(dist)));
        }

        int BurstMax(float dist)
        {
            if (weapon?.Kind == WeaponType.Smg1) return weapon.MaxBurst;
            int min = BurstMin(dist);
            return Mathf.Max(min, (int)Mathf.Lerp(8f, 5f, PistolDistanceFactor(dist)));
        }

        float BurstInterval() => weapon?.Kind == WeaponType.Smg1 ? weapon.FireRate : Random.Range(.2f, .5f);

        float RestMin(float dist)
        {
            if (weapon?.Kind == WeaponType.Smg1) return .3f;
            return Mathf.Lerp(.6f, 1.2f, PistolDistanceFactor(dist));
        }

        float RestMax(float dist)
        {
            if (weapon?.Kind == WeaponType.Smg1) return .6f;
            return Mathf.Lerp(1.2f, 2.0f, PistolDistanceFactor(dist));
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
            float duration = .8f;
            string[] acts = weapon.Kind == WeaponType.Smg1
                ? new[] { inCover ? "ACT_RELOAD_SMG1_LOW" : "ACT_RELOAD_SMG1", "ACT_RELOAD_SMG1" }
                : new[] { inCover ? "ACT_RELOAD_PISTOL_LOW" : "ACT_RELOAD_PISTOL", "ACT_RELOAD_PISTOL" };
            foreach (var act in acts)
            {
                if (!PlayActivityOnce(act)) continue;
                if (Anim) duration = Mathf.Max(.6f, Anim.SequenceDuration());
                break;
            }
            reloading = true;
            reloadDone = now + duration;
            burstLeft = 0;
            FaceTowards(enemy ? enemy.position : transform.position + transform.forward * 2f);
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
            nextShot = Time.time + .15f;
            nextBurst = Time.time + .15f;
            if (weapon != null && weapon.Clip <= 0 && !outOfAmmoSpoken)
            {
                outOfAmmoSpoken = true;
                AnnounceOutOfAmmo();
            }
        }

        void SetAttackActivity()
        {
            if (NeedsStride) return;
            string attack = weapon?.Kind == WeaponType.Smg1
                ? (inCover ? "ACT_RANGE_ATTACK_SMG1_LOW" : "ACT_RANGE_ATTACK_SMG1")
                : (inCover ? "ACT_RANGE_ATTACK_PISTOL_LOW" : "ACT_RANGE_ATTACK_PISTOL");
            SetAnyActivity(attack,
                weapon?.Kind == WeaponType.Smg1 ? "ACT_RANGE_ATTACK_SMG1" : "ACT_RANGE_ATTACK_PISTOL", IdleActivity);
        }

        void SetCoverActivity()
        {
            string cover = weapon?.Kind == WeaponType.Smg1 ? "ACT_COVER_SMG1_LOW" : "ACT_COVER_PISTOL_LOW";
            SetAnyActivity(cover, IdleActivity);
        }

        bool CanShoot(Vector3 aim)
        {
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
            var npc = hit.collider.GetComponentInParent<GNPC>();
            return npc && !Hostile(npc.transform);
        }

        bool FindCover(float now)
        {
            if (!enemy) return false;
            Vector3 threat = enemy.position;
            Vector3 away = Flat(transform.position - threat).normalized;
            if (away.sqrMagnitude < .01f) away = -transform.forward;
            Vector3 best = default;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < 10; i++)
            {
                Vector3 sample = transform.position +
                    Quaternion.AngleAxis((i % 5 - 2) * 33f, Vector3.up) * away * (i < 5 ? 4f : 8f);
                if (!TryPath(sample, out var goal)) continue;
                bool hidden = !ClearLine(goal + Vector3.up * 36f * HU, threat + Vector3.up, enemy);
                float score = (goal - threat).magnitude + (hidden ? 10f : 0f);
                if (score <= bestScore) continue;
                bestScore = score;
                best = goal;
            }
            if (bestScore == float.NegativeInfinity || !MoveTo(best, RunActivity, .35f)) return false;
            inCover = true;
            coverUntil = now + Random.Range(3.5f, 5.5f);
            return true;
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
                state = new AttackSlots();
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
                state.FirstUntil = now + Random.Range(2f, 6f);
                slot = 0;
                HasAttackSlot = true;
                return true;
            }
            if (state.Second == null)
            {
                state.Second = this;
                state.SecondUntil = now + Random.Range(2f, 6f);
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

        void SquadAdvanceThink(float now, bool visible)
        {
            if (!enemy) return;
            if (!visible)
            {
                if (now >= nextPath)
                {
                    nextPath = now + .6f;
                    if (!MoveTo(lastSeen, RunActivity, 1.5f) && !EnRoute) StopMoving();
                }
                if (Arrived) StopMoving();
                return;
            }
            if (now < nextPath && EnRoute) return;
            if (Arrived) StopMoving();
            if (now < nextPath) return;
            nextPath = now + Random.Range(2f, 3.5f);
            Vector3 toEnemy = Flat(enemy.position - transform.position);
            float dist = toEnemy.magnitude;
            if (dist < .01f) return;
            float side = SquadIndex() % 2 == 0 ? 1f : -1f;
            Vector3 direction = Quaternion.Euler(0f, side * Random.Range(35f, 70f), 0f) * (toEnemy / dist);
            float stand = Mathf.Clamp(dist * .55f, 5f, 12f);
            Vector3 goal = enemy.position - direction * stand;
            if (MoveTo(goal, dist > 8f ? RunActivity : WalkActivity, .8f) && IsSquadLeader && now >= nextLeaderCall)
            {
                nextLeaderCall = now + Random.Range(8f, 14f);
                Speak(Random.value < .5f ? "METROPOLICE_HES_RUNNING" : "METROPOLICE_TAKE_HIM_DOWN", 1);
            }
        }

        string ShotGesture => CurrentWeapon == WeaponType.Smg1 ? "ACT_GESTURE_RANGE_ATTACK_SMG1" : "ACT_GESTURE_RANGE_ATTACK_PISTOL";

        void FireWeapon()
        {
            if (weapon == null || weapon.Clip <= 0 || !enemy && !isBeingMindControlled) return;
            var shooting = ShootLibrary.Instance;
            var type = BulletType.Pistol;
            var config = shooting?.GetBulletConfig(type);
            Vector3 start = MuzzlePosition;
            Vector3 dir = ((isBeingMindControlled ? possessedAim : AGrunt.AimPoint(enemy)) - start).normalized;
            if (dir.sqrMagnitude < .01f) dir = transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 up = Vector3.Cross(dir, right);
            Vector2 spread = Random.insideUnitCircle * Mathf.Tan(weapon.Spread * .5f * Mathf.Deg2Rad);
            var ignored = new List<Transform> { transform };
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
                if (npc && npc != this && !isBeingMindControlled && !Hostile(npc.transform)) ignored.Add(npc.transform);
            if (config != null && shooting != null)
                shooting.FireShot(type, start, start + dir + right * spread.x + up * spread.y, transform,
                    damageMultiplier: weapon.Damage / Mathf.Max(.01f, config.damage), ignoreTransforms: ignored);
            PlayMovingShot(ShotGesture);
            var clip = ShotClip(weapon.Kind);
            if (clip && Actor) AudioSource.PlayClipAtPoint(clip, start, .8f);
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gunfire, start, 1f, .3f, true);
            if (!IsNetworkReplica) GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "cfire", start, dir);
        }

        static AudioClip ShotClip(WeaponType kind) => kind == WeaponType.Smg1
            ? SMG.ShotSound
            : Plugin.Instance?.PistolshootSounds is { Length: > 0 } clips ? clips[Random.Range(0, clips.Length)] : null;

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            if (effect == "cfire")
            {
                PlayMovingShot(ShotGesture);
                var clip = ShotClip(CurrentWeapon);
                if (clip) AudioSource.PlayClipAtPoint(clip, point, .8f);
                return;
            }
            if (effect == "mpbaton")
            {
                PlaySoundAt("stunstick_hit", point, .9f);
                EmitStunstickSpark(point, -direction);
                return;
            }
            if (effect == "mpbatonswing")
            {
                PlaySoundAt("stunstick_swing", point, .7f);
                return;
            }
            if (effect == "mpbatonon")
            {
                PlaySoundAt("stunstick_activate", point, .7f);
                EmitStunstickSpark(point, direction);
                return;
            }
            if (effect == "mpbatonoff")
            {
                PlaySoundAt("stunstick_deactivate", point, .7f);
                return;
            }
            if (effect == "mpmanhack")
            {
                PlaySoundAt("metropolice_manhack_deploy", point, .8f);
                PlayAnyActivityOnce("ACT_METROPOLICE_DEPLOY_MANHACK", "ACT_MELEE_ATTACK_SWING");
                return;
            }
            base.ReplayNpcEffect(effect, point, direction, extra);
        }

        void TryFireBurst(float now, float dist)
        {
            if (weapon == null || weapon.Clip <= 0) return;
            if (burstLeft <= 0)
            {
                if (now < nextBurst) return;
                int min = BurstMin(dist);
                int max = Mathf.Max(min, BurstMax(dist));
                burstLeft = Mathf.Min(Random.Range(min, max + 1), weapon.Clip);
            }
            if (now < nextShot) return;
            FireWeapon();
            weapon.Clip--;
            burstLeft--;
            if (weapon.Clip <= 0)
            {
                burstLeft = 0;
                if (weapon.ReserveClips > 0)
                {
                    StartReload(now);
                }
                else
                {
                    outOfAmmoSpoken = true;
                    AnnounceOutOfAmmo();
                }
                return;
            }
            if (burstLeft > 0)
            {
                nextShot = now + BurstInterval();
            }
            else
            {
                nextBurst = now + Random.Range(RestMin(dist), RestMax(dist));
            }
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
                if (now >= reloadDone) FinishReload();
                if (reloading)
                {
                    if (inCover && !moving) SetCoverActivity();
                    else if (!moving) FaceTowards(enemy.position);
                    return;
                }
            }
            if (weapon?.Kind == WeaponType.Stunstick)
            {
                StunstickCombatThink(now, visible, dist);
                return;
            }
            if ((!visible || dist > 4f) && !inCover && CanDeployManhack && DeployManhack()) return;
            if (weapon == null || weapon.Clip <= 0)
            {
                if (weapon == null || weapon.ReserveClips <= 0)
                {
                    if (!outOfAmmoSpoken)
                    {
                        outOfAmmoSpoken = true;
                        AnnounceOutOfAmmo();
                    }
                    if (inCover && !moving)
                    {
                        SetCoverActivity();
                        FaceTowards(enemy.position);
                    }
                    else
                    {
                        ReleaseAttackSlot();
                        SquadAdvanceThink(now, visible);
                    }
                    return;
                }
                if (inCover)
                {
                    if (moving)
                    {
                        if (Arrived) StopMoving();
                        return;
                    }
                    StartReload(now);
                    return;
                }
                if (moving && now < coverUntil) return;
                if (visible && now >= nextCoverCheck && FindCover(now))
                {
                    nextCoverCheck = now + 8f;
                    AnnounceTakeCoverFromDanger();
                    return;
                }
                StartReload(now);
                return;
            }
            if (!inCover && now >= nextCoverCheck && recentDamage >= maxHealth * .45f && now - lastDamageTime < 2f)
            {
                recentDamage = 0f;
                nextCoverCheck = now + 6f;
                AnnounceTakeCoverFromDanger();
                if (FindCover(now)) return;
            }
            if (inCover)
            {
                if (moving)
                {
                    if (Arrived) StopMoving();
                    return;
                }
                if (now >= coverUntil)
                {
                    inCover = false;
                    nextCoverCheck = now + 2f;
                }
                else
                {
                    if (!visible)
                    {
                        FaceTowards(lastSeen);
                        SetCoverActivity();
                        ReleaseAttackSlot();
                        return;
                    }
                    if (CanShoot(aimPoint) && TryClaimAttackSlot(now, out _))
                    {
                        FaceTowards(enemy.position);
                        SetAttackActivity();
                        TryFireBurst(now, dist);
                    }
                    else
                    {
                        ReleaseAttackSlot();
                        FaceTowards(enemy.position);
                        SetCoverActivity();
                    }
                    return;
                }
            }
            float maxRange = weapon.Kind == WeaponType.Smg1 ? SmgMaxRange : PistolMaxRange;
            if (!visible || dist > maxRange)
            {
                ReleaseAttackSlot();
                SquadAdvanceThink(now, visible && dist <= maxRange);
                return;
            }
            if (!CanShoot(aimPoint))
            {
                ReleaseAttackSlot();
                FaceTowards(enemy.position);
                SquadAdvanceThink(now, true);
                return;
            }
            if (!TryClaimAttackSlot(now, out _))
            {
                FaceTowards(enemy.position);
                SquadAdvanceThink(now, true);
                return;
            }
            if (moving) StopMoving();
            FaceTowards(enemy.position);
            SetAttackActivity();
            TryFireBurst(now, dist);
        }

        #region possession

        Vector3 possessedAim;

        protected internal override float PossessedAttackInterval => HasBaton || weapon == null ? .1f : weapon.Kind == WeaponType.Smg1 ? weapon.FireRate : .25f;
        protected internal override bool PossessedMovementLocked => base.PossessedMovementLocked || repelling;

        protected internal override void OnPossessed()
        {
            ReleaseAttackSlot();
            enemy = null;
            hasLastSeen = inCover = shovePending = meleeSwingPending = false;
            base.OnPossessed();
            SetState(NpcState.Combat);
            DrawWeapon();
        }

        protected internal override void OnPossessionEnded()
        {
            enemy = null;
            hasLastSeen = shovePending = meleeSwingPending = false;
            FinishReload();
            ResetThinkTimers();
            base.OnPossessionEnded();
        }

        protected override void PossessedTick(float now)
        {
            if (reloading && now >= reloadDone) FinishReload();
            UpdatePendingMelee(now);
            UpdateManhack(now);
            UpdateSpeechQueue(now);
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            float now = Time.time;
            if (repelling || PlayingOnce || reloading || meleeSwingPending || shovePending) return false;
            if (weapon == null) return !reload && PossessedShove(now);
            DrawWeapon();
            if (HasBaton)
            {
                if (reload) return DeployManhack();
                if (!BatonActive) SetBatonState(true);
                if (now < nextMeleeSwing) return false;
                SwingStunstick(now);
                return true;
            }
            if (reload || weapon.Clip <= 0)
            {
                if (weapon.Clip < weapon.MaxClip) StartReload(now);
                return false;
            }
            if (now < nextShot) return false;
            possessedAim = PossessionAimPoint(aim, 100f);
            FireWeapon();
            weapon.Clip--;
            nextShot = now + PossessedAttackInterval;
            HoldPossessedStance(weapon.Kind == WeaponType.Smg1 ? "ACT_RANGE_ATTACK_SMG1" : "ACT_RANGE_ATTACK_PISTOL", .4f);
            if (weapon.Clip <= 0) StartReload(now);
            return true;
        }

        bool PossessedShove(float now)
        {
            if (now < nextShoveTime || !PlayAnyActivityOnce("ACT_PUSH_PLAYER", "ACT_MELEE_ATTACK_SWING")) return false;
            shovePending = true;
            nextShoveTime = now + 1.2f;
            shoveHitTime = now + Mathf.Clamp(Anim.SequenceDuration() * .45f, .15f, .45f);
            return true;
        }

        // shove whoever's in your face, otherwise send the manhack.
        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (repelling || PlayingOnce || reloading || meleeSwingPending || shovePending) return true;
            if (!PossessionAimVictim(aim, ShoveRange) && DeployManhack()) return true;
            PossessedShove(Time.time);
            return true;
        }

        #endregion possession

        protected override void HandleAnimEvent(StudioAnimLibrary.Event e)
        {
            if (e.id == 3001)
            {
                if (shovePending)
                {
                    shovePending = false;
                    ShovePlayerHit();
                    return;
                }
                if (meleeSwingPending)
                {
                    meleeSwingPending = false;
                    StunstickHit();
                    return;
                }
            }
            if (e.id == 3015 && reloading)
            {
                FinishReload();
                return;
            }
            base.HandleAnimEvent(e);
        }

        protected override void OnStateChange(NpcState old, NpcState state)
        {
            base.OnStateChange(old, state);
            if (state == NpcState.Combat) DrawWeapon();
            if (state == NpcState.Combat && weapon?.Kind == WeaponType.Stunstick) SetBatonState(true);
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

        public void InputSetPoliceGoal(string goal)
        {
            PoliceGoal = goal;
            StartPrecriminal = false;
            SetPlayerCriminal(false);
        }

        public void InputActivateBaton()
        {
            if (HasBaton)
            {
                SetWeaponDrawn(true);
                SetBatonState(true);
            }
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
            shovePending = false;
            meleeSwingPending = false;
            if (moving) StopMoving();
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
                string group = "METROPOLICE_PAIN";
                if (!heavyPainPlayed && ratio < .25f)
                {
                    heavyPainPlayed = true;
                    lightPainPlayed = true;
                    group = "METROPOLICE_PAIN_HEAVY";
                }
                else if (!lightPainPlayed && ratio > .8f)
                {
                    lightPainPlayed = true;
                    group = "METROPOLICE_PAIN_LIGHT";
                }
                Speak(group, 2);
            }
            if (!heavyCoverSpoken && recentDamage >= maxHealth * .45f)
            {
                heavyCoverSpoken = true;
                Speak("METROPOLICE_COVER_HEAVY_DAMAGE", 1);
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
            source.maxDistance = 28f;
            source.playOnAwake = false;
            sentences.PlayRandomSentence("METROPOLICE_DIE", source);
        }

        protected override void OnDie()
        {
            SetState(NpcState.Dead);
            var mates = new List<Metropolice>();
            var squad = currentSquad;
            if (squad != null)
            {
                foreach (var member in squad.SquadMembers)
                    if (member.NPC is Metropolice other && other && other != this && !other.IsDead) mates.Add(other);
            }
            LeaveSquad();
            ReleaseAttackSlot();
            CleanupRope();
            repelling = false;
            shovePending = false;
            meleeSwingPending = false;
            manhackActive = false;
            deployedManhack = null;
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
