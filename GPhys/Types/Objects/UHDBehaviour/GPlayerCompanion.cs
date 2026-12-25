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
using GPhys.Types.Studio;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;
using DamageType = GPhys.Types.GTHealth.DamageType;

namespace GPhys.Types.Objects
{
    public abstract class GPlayerCompanion : GPlayerAlly
    {
        public enum Readiness { Panic, Stealth, Relaxed, Stimulated, Agitated }
        public enum WeaponKind { None, Pistol, Smg1, Ar2, Rpg, AlyxGun, Annabelle }

        protected sealed class NpcWeapon
        {
            public WeaponKind Kind;
            public GameObject Model;
            public Transform Muzzle;
            public ParticleSystem Flash;
            public int Clip, MaxClip, BurstLeft;
            public float FireRate, Damage, Spread, MinRest, MaxRest;
            public int MinBurst, MaxBurst;
            public string ClassName;
        }

        protected NpcWeapon weapon;
        protected int grenades;
        public Readiness CurrentReadiness { get; protected set; } = Readiness.Relaxed;
        protected Vector3? commandGoal;
        protected bool holdingPosition;
        protected float nextFire, nextPath, nextGrenade, nextMelee, coverUntil, lastShotEvent = -10, readinessAgitatedUntil;
        protected bool inCover, hurtByFire;
        readonly HashSet<ScentManager.Scent> reactedDangers = new();
        static readonly List<GPlayerCompanion> companions = new();

        public bool HasWeapon => weapon != null && weapon.Kind != WeaponKind.None;
        protected override string WeaponClass => HasWeapon ? weapon.ClassName : "none";

        const float FollowRangeMin = 96, FollowRangeMax = 120, FollowPointTolerance = 168, WalkWithin = 190;

        protected override void InitializeGNPC()
        {
            base.InitializeGNPC();
            companions.Add(this);
        }

        protected override void OnDestroy()
        {
            companions.Remove(this);
            if (weapon?.Model) Destroy(weapon.Model);
            base.OnDestroy();
        }

        public Transform Leader
        {
            get
            {
                var leader = currentSquad?.Leader;
                if (leader == null) return null;
                if (leader.Player != null)
                {
                    var suit = HEVSuit.Instance;
                    return suit != null && leader.Player == suit && currentSquad == suit.currentSquad &&
                           GTHealth.Instance != null && GTHealth.Instance.currentHealth > 0f ? leader.Transform : null;
                }
                return leader.NPC && !leader.NPC.IsDeadNPC() && leader.NPC != this ? leader.Transform : null;
            }
        }

        public virtual bool InPlayerSquad => currentSquad != null && currentSquad.Type == Squad.SquadType.HostedByPlayer;

        public override void LeaveSquad()
        {
            base.LeaveSquad();
            commandGoal = null;
            holdingPosition = false;
        }

        protected int SlotIndex()
        {
            if (currentSquad == null) return 0;
            int i = 0;
            foreach (var m in currentSquad.SquadMembers)
            {
                if (m.NPC == this) return i;
                if (m.NPC) i++;
            }
            return i;
        }

        protected virtual void GiveWeapon(WeaponKind kind)
        {
            if (weapon?.Model) Destroy(weapon.Model);
            weapon = null;
            if (kind == WeaponKind.None) return;
            weapon = kind switch
            {
                WeaponKind.Smg1 => new NpcWeapon { Kind = kind, ClassName = "weapon_smg1", MaxClip = 45, FireRate = .075f, Damage = 3, Spread = 5,
                    MinBurst = 2, MaxBurst = 5, MinRest = .3f, MaxRest = .6f },
                WeaponKind.Ar2 => new NpcWeapon { Kind = kind, ClassName = "weapon_ar2", MaxClip = 30, FireRate = .1f, Damage = 3, Spread = 3,
                    MinBurst = 2, MaxBurst = 5, MinRest = .3f, MaxRest = .6f },
                WeaponKind.Rpg => new NpcWeapon { Kind = kind, ClassName = "weapon_rpg", MaxClip = 1, FireRate = 1.5f, Damage = 200, Spread = 0,
                    MinBurst = 1, MaxBurst = 1, MinRest = 2.5f, MaxRest = 3.5f },
                WeaponKind.AlyxGun => new NpcWeapon { Kind = kind, ClassName = "weapon_alyxgun", MaxClip = 30, FireRate = .1f, Damage = 3, Spread = 2,
                    MinBurst = 4, MaxBurst = 7, MinRest = .3f, MaxRest = .6f },
                WeaponKind.Annabelle => new NpcWeapon { Kind = kind, ClassName = "weapon_annabelle", MaxClip = 2, FireRate = 1.5f, Damage = 25, Spread = 0,
                    MinBurst = 1, MaxBurst = 1, MinRest = 0, MaxRest = 0 },
                _ => new NpcWeapon { Kind = kind, ClassName = "weapon_pistol", MaxClip = 18, FireRate = .5f, Damage = 3, Spread = 2,
                    MinBurst = 1, MaxBurst = 3, MinRest = .3f, MaxRest = .6f },
            };
            weapon.Clip = weapon.MaxClip;
            AttachWeaponModel();
        }

        void AttachWeaponModel()
        {
            if (!Actor || weapon == null) return;
            var key = weapon.Kind switch
            {
                WeaponKind.Smg1 => "cit_prop_w_smg1",
                WeaponKind.Ar2 => "cit_prop_w_irifle",
                WeaponKind.Rpg => "cit_prop_w_rocket_launcher",
                WeaponKind.AlyxGun => "cit_prop_w_alyx_gun",
                WeaponKind.Annabelle => "cit_prop_w_annabelle",
                _ => "cit_prop_w_pistol"
            };
            var asset = StudioAssets.Face(key);
            const string joint = "ValveBiped.Bip01_R_Hand";
            var hand = Actor.Rig.Bone(joint);
            int index = asset == null ? -1 : Array.FindIndex(asset.Bones, bone =>
                string.Equals(bone.name, joint, StringComparison.OrdinalIgnoreCase));
            if (!hand || index < 0)
            {
                Log.Warn("Citizen prop or joint unavailable: " + key);
                return;
            }
            var rig = asset.Build(hand);
            var bind = asset.Bones[index].bindPose;
            rig.transform.SetLocalPositionAndRotation(bind.GetColumn(3), bind.rotation);
            foreach (var renderer in rig.Renderers) renderer.localBounds = renderer.sharedMesh.bounds;
            foreach (var child in rig.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = gameObject.layer;
            if (weapon.Kind == WeaponKind.AlyxGun) weapon.Muzzle = rig.Bone("ValveBiped.GunControl_muzzle");
            if (weapon.Kind == WeaponKind.Annabelle)
            {
                var muzzleBone = rig.Bone("ValveBiped.Anim_Attachment_RH");
                var muzzleAttachment = asset.Attachments != null ? Array.Find(asset.Attachments, a => a.name == "1") : null;
                if (muzzleBone && muzzleAttachment != null)
                {
                    var muzzle = new GameObject("Annabelle muzzle").transform;
                    muzzle.SetParent(muzzleBone, false);
                    var m = muzzleAttachment.local;
                    muzzle.localPosition = m.GetColumn(3);
                    Vector3 forward = m.GetColumn(2), up = m.GetColumn(1);
                    if (forward.sqrMagnitude > 1e-6f)
                        muzzle.localRotation = Quaternion.LookRotation(forward, up.sqrMagnitude > 1e-6f ? up : Vector3.up);
                    weapon.Muzzle = muzzle;
                }
                else if (muzzleBone) weapon.Muzzle = muzzleBone;
            }
            weapon.Model = rig.gameObject;
        }

        protected Vector3 MuzzlePosition => weapon?.Muzzle ? weapon.Muzzle.position : EyePosition() + transform.forward * .3f;

        string WeaponSuffix => weapon?.Kind == WeaponKind.Ar2 ? "AR2" : weapon?.Kind is WeaponKind.Pistol or WeaponKind.AlyxGun ? "PISTOL" :
            weapon?.Kind == WeaponKind.Rpg ? "RPG" : "SMG1";
        bool Rifle => weapon != null && weapon.Kind is WeaponKind.Smg1 or WeaponKind.Ar2;
        bool Ar2 => weapon?.Kind == WeaponKind.Ar2;
        bool Rpg => weapon?.Kind == WeaponKind.Rpg;

        protected override string IdleActivity
        {
            get
            {
                if (inCover && Rifle) return "ACT_COVER_LOW";
                if (inCover && Rpg) return "ACT_COVER_LOW_RPG";
                if (Rpg) return CurrentReadiness == Readiness.Relaxed ? "ACT_IDLE_RPG_RELAXED" : "ACT_IDLE_ANGRY_RPG";
                if (!Rifle) return CurrentReadiness == Readiness.Panic ? "ACT_COWER" : "ACT_IDLE";
                return CurrentReadiness switch
                {
                    Readiness.Agitated => Ar2 ? "ACT_IDLE_ANGRY_AR2" : "ACT_IDLE_ANGRY_SMG1",
                    Readiness.Stimulated => Ar2 ? "ACT_IDLE_AR2_STIMULATED" : "ACT_IDLE_SMG1_STIMULATED",
                    _ => Ar2 ? "ACT_IDLE_AR2_RELAXED" : "ACT_IDLE_SMG1_RELAXED",
                };
            }
        }

        protected override string WalkActivity
        {
            get
            {
                if (Rpg) return CurrentReadiness == Readiness.Relaxed ? "ACT_WALK_RPG_RELAXED" : "ACT_WALK_RPG";
                if (!Rifle) return CurrentReadiness == Readiness.Panic ? "ACT_WALK_PANICKED" : "ACT_WALK";
                return CurrentReadiness switch
                {
                    Readiness.Agitated => Ar2 ? "ACT_WALK_AIM_AR2" : "ACT_WALK_AIM_RIFLE",
                    Readiness.Stimulated => Ar2 ? "ACT_WALK_AR2_STIMULATED" : "ACT_WALK_RIFLE_STIMULATED",
                    _ => Ar2 ? "ACT_WALK_AR2_RELAXED" : "ACT_WALK_RIFLE_RELAXED",
                };
            }
        }

        protected override string RunActivity
        {
            get
            {
                if (Rpg) return CurrentReadiness == Readiness.Relaxed ? "ACT_RUN_RPG_RELAXED" : "ACT_RUN_RPG";
                if (!Rifle) return CurrentReadiness == Readiness.Panic ? "ACT_RUN_PROTECTED" : "ACT_RUN";
                return CurrentReadiness switch
                {
                    Readiness.Agitated => Ar2 ? "ACT_RUN_AIM_AR2_STIMULATED" : "ACT_RUN_AIM_RIFLE",
                    Readiness.Stimulated => Ar2 ? "ACT_RUN_AR2_STIMULATED" : "ACT_RUN_RIFLE_STIMULATED",
                    _ => Ar2 ? "ACT_RUN_AR2_RELAXED" : "ACT_RUN_RIFLE_RELAXED",
                };
            }
        }

        protected string ReadinessName => CurrentReadiness switch
        {
            Readiness.Panic => "panic", Readiness.Stealth => "stealth", Readiness.Stimulated => "stimulated",
            Readiness.Agitated => "agitated", _ => "relaxed",
        };

        protected override void ModifyCriteria(CriteriaSet set)
        {
            base.ModifyCriteria(set);
            set.Append("readiness", ReadinessName);
            set.Append("hurt_by_fire", hurtByFire);
        }

        void UpdateReadiness()
        {
            float now = Time.time;
            if (State == NpcState.Combat)
            {
                CurrentReadiness = HasWeapon ? Readiness.Agitated : Readiness.Panic;
                readinessAgitatedUntil = now + 10;
            }
            else if (now < readinessAgitatedUntil || State == NpcState.Alert) CurrentReadiness = Readiness.Stimulated;
            else CurrentReadiness = Readiness.Relaxed;
        }

        protected override void Think()
        {
            SetNextThink(.1f);
            if (isDead || !Actor) return;
            float now = Time.time;
            if (!OnMesh) BindAgent();
            if (currentSquad != null && Leader == null && InPlayerSquad) LeaveSquad();
            UpdateEnemy();
            UpdateReadiness();
            AllyThink();
            if (guidedRocket)
            {
                GuideRocket(now);
                if (Rpg && !guidedRocket.isAuger) return;
            }
            if (PlayingOnce) return;
            if (ReactToDanger(now)) return;
            if (SelectCompanionSchedule(now)) return;
            if (enemy) { CombatThink(now); return; }
            RelaxAim();
            inCover = false;
            if (commandGoal.HasValue)
            {
                if (holdingPosition) { Idle(); return; }
                if (now >= nextPath)
                {
                    nextPath = now + .4f;
                    if (!MoveTo(commandGoal.Value, RunActivity, .3f) && !EnRoute)
                    {
                        if (Flat(commandGoal.Value - transform.position).magnitude > 1f) OnMoveToCommandGoalFailed();
                        holdingPosition = true;
                    }
                }
                if (Arrived) { holdingPosition = true; StopMoving(); }
                return;
            }
            var leader = Leader;
            if (leader)
            {
                FollowThink(leader, now);
                return;
            }
            if (TryMoveAside(GlobalGorillaTransform, now)) return;
            Idle();
        }

        protected virtual bool SelectCompanionSchedule(float now) => false;

        protected void Idle()
        {
            if (moving && !EnRoute) StopMoving();
            if (!moving && !PlayingOnce) SetActivity(IdleActivity);
        }

        void FollowThink(Transform leader, float now)
        {
            Vector3 goal = FormationGoal(leader);
            float dist = Flat(leader.position - transform.position).magnitude / HU;
            float toGoal = Flat(goal - transform.position).magnitude / HU;
            if (toGoal > (moving ? FollowRangeMin * .5f : FollowPointTolerance * .5f) && dist > FollowRangeMin)
            {
                if (now >= nextPath)
                {
                    nextPath = now + .25f;
                    string act = dist > WalkWithin ? RunActivity : WalkActivity;
                    if (!MoveTo(goal, act, FollowRangeMin * .25f * HU) && !EnRoute) Idle();
                }
                return;
            }
            if (moving) StopMoving();
            FaceTowards(leader.position);
            Idle();
        }

        protected virtual Vector3 FormationGoal(Transform leader)
        {
            int slot = SlotIndex();
            float range = Mathf.Lerp(FollowRangeMin, FollowRangeMax, (slot % 2) * .5f) * HU;
            float angle = 180 + (slot - 1.5f) * 40;
            Vector3 back = Quaternion.Euler(0, angle, 0) * Flat(leader.forward).normalized;
            if (back.sqrMagnitude < .01f) back = -Vector3.forward;
            return leader.position + back * range;
        }

        protected virtual void OnMoveToCommandGoalFailed() => SpeakIfAllowed(Concepts.CommandFailed, null, true);

        bool TryMoveAside(Transform player, float now)
        {
            if (!player || moving || now < nextPath || Mathf.Abs(player.position.y - EyePosition().y) > .65f ||
                Flat(player.position - transform.position).sqrMagnitude > .32f) return false;
            SpeakIfAllowed(Concepts.PlayerPush, null, true, player);
            Vector3 side = Flat(player.right).normalized;
            if (!MoveTo(transform.position + side * .95f, WalkActivity, .13f) &&
                !MoveTo(transform.position - side * .95f, WalkActivity, .13f)) return false;
            nextPath = now + 1.5f;
            return true;
        }

        private Vector3 mapDanger;
        private float mapDangerUntil;

        internal void HearMapDanger(Vector3 origin, float duration)
        {
            mapDanger = origin;
            mapDangerUntil = Time.time + duration;
        }

        protected virtual bool ReactToDanger(float now)
        {
            if (now < mapDangerUntil && RunFrom(mapDanger, now, 6f))
            {
                mapDangerUntil = 0;
                SpeakIfAllowed(Concepts.Danger);
                return true;
            }
            reactedDangers.RemoveWhere(s => s == null || s.Duration <= 0);
            ScentManager.Scent danger = null;
            float closest = 6 * 6;
            foreach (var scent in ScentManager.cachedScents)
            {
                if (scent == null || scent.ScentKind != ScentManager.Scents.SmellDanger || scent.Duration <= 0 ||
                    reactedDangers.Contains(scent)) continue;
                float d = (transform.position - scent.transform.position).sqrMagnitude;
                if (d > closest) continue;
                closest = d;
                danger = scent;
            }
            if (danger == null) return false;
            reactedDangers.Add(danger);
            SpeakIfAllowed(Concepts.Danger);
            return RunFrom(danger.transform.position, now, 6f);
        }

        protected bool RunFrom(Vector3 threat, float now, float distance)
        {
            Vector3 away = Flat(transform.position - threat).normalized;
            if (away.sqrMagnitude < .01f) away = -transform.forward;
            for (int i = 0; i < 7; i++)
            {
                var sample = transform.position + Quaternion.Euler(0, (i % 2 == 0 ? 1 : -1) * (i / 2) * 35f, 0) * away * distance;
                if (MoveTo(sample, RunActivity, .3f))
                {
                    coverUntil = now + 3;
                    return true;
                }
            }
            return false;
        }

        protected virtual void CombatThink(float now)
        {
            Vector3 aimPoint = AGrunt.AimPoint(enemy);
            bool visible = now - lastContact < .3f;
            float dist = Vector3.Distance(transform.position, enemy.position);
            SetAim(aimPoint - MuzzlePosition, true);
            if (!HasWeapon)
            {
                if (now >= nextPath && !EnRoute)
                {
                    nextPath = now + 1;
                    if (dist < 15 && !RunFrom(enemy.position, now, 8)) PlayActivityOnce("ACT_COWER");
                }
                if (!moving) FaceTowards(enemy.position);
                return;
            }
            if (weapon.Clip <= 0)
            {
                if (Rpg)
                {
                    if (!moving && !EnRoute && !PlayingOnce) SetActivity(IdleActivity);
                    if (now >= nextFire) weapon.Clip = weapon.MaxClip;
                    return;
                }
                if (visible && !inCover && FindCover(enemy.position, now))
                    SpeakIfAllowed(Concepts.HideAndReload);
                else if (!EnRoute) Reload();
                return;
            }
            if (EnRoute && now < coverUntil) return;
            if (moving && !EnRoute) StopMoving();
            if (Rpg && !enemy.GetComponent<Strider>() && PlayerInBlastZone(enemy.position))
            {
                if (moving) StopMoving();
                FaceTowards(enemy.position);
                return;
            }
            if (Rpg && dist < 480 * HU)
            {
                if (now >= nextPath && !EnRoute)
                {
                    nextPath = now + .8f;
                    Vector3 away = Flat(transform.position - enemy.position).normalized;
                    if (away.sqrMagnitude < .01f) away = -transform.forward;
                    if (!MoveTo(transform.position + away * 4f, RunActivity, .3f) && !EnRoute) Idle();
                }
                if (!moving) FaceTowards(enemy.position);
                return;
            }
            if (dist < 70 * HU && now >= nextMelee && visible)
            {
                nextMelee = now + 2;
                FaceTowards(enemy.position);
                if (PlayActivityOnce("ACT_MELEE_ATTACK_SWING")) return;
            }
            if (grenades > 0 && now >= nextGrenade && visible && dist > 300 * HU && dist < 1000 * HU && Random.value < .05f &&
                !AlliesNear(enemy.position, 300 * HU))
            {
                nextGrenade = now + 10;
                FaceTowards(enemy.position);
                pendingGrenadeTarget = enemy.position;
                if (PlayActivityOnce("ACT_RANGE_ATTACK_THROW")) return;
            }
            if (visible && CanShoot(aimPoint))
            {
                FaceTowards(enemy.position);
                if (moving) StopMoving();
                string attack = (inCover && Rifle ? "ACT_RANGE_ATTACK_" + WeaponSuffix + "_LOW" : "ACT_RANGE_ATTACK_" + WeaponSuffix);
                if (!SetActivity(attack)) SetActivity("ACT_RANGE_ATTACK_" + WeaponSuffix);
                if (Rpg)
                {
                    if (nextFire <= 0f) { nextFire = now + .35f; return; }
                    if (now >= nextFire) { lastShotEvent = now; FireBurstStep(now); }
                    return;
                }
                if (now - lastShotEvent > weapon.FireRate * 3 && now >= nextFire) FireBurstStep(now);
                return;
            }
            if (now >= nextPath)
            {
                nextPath = now + .4f;
                inCover = false;
                if (!MoveTo(lastSeen, RunActivity, 2f) && !EnRoute) Idle();
            }
        }

        Vector3 pendingGrenadeTarget;

        bool AlliesNear(Vector3 point, float radius)
        {
            foreach (var ally in Allies)
                if (ally && ally != this && !ally.IsDead && (ally.transform.position - point).sqrMagnitude < radius * radius) return true;
            var player = GlobalGorillaTransform;
            return !provoked && player && (player.position - point).sqrMagnitude < radius * radius;
        }

        bool CanShoot(Vector3 aim)
        {
            Vector3 origin = MuzzlePosition;
            return InViewCone(aim, .5f) || Vector3.Dot(Flat(transform.forward).normalized, Flat(aim - origin).normalized) > .7f
                ? ClearLine(EyePosition(), aim, enemy) && !AllyInLine(origin, aim)
                : false;
        }

        bool AllyInLine(Vector3 from, Vector3 to)
        {
            var hit = Trace(from, (to - from).normalized, Vector3.Distance(from, to));
            if (!hit.collider) return false;
            var npc = hit.collider.GetComponentInParent<GNPC>();
            if (npc && !Hostile(npc.transform)) return true;
            return !provoked && GlobalGorillaTransform && hit.transform.IsChildOf(GlobalGorillaTransform.root);
        }

        void FireBurstStep(float now)
        {
            if (weapon.BurstLeft <= 0) weapon.BurstLeft = Random.Range(weapon.MinBurst, weapon.MaxBurst + 1);
            FireWeapon();
            weapon.BurstLeft--;
            nextFire = now + (weapon.BurstLeft > 0 ? weapon.FireRate : Random.Range(weapon.MinRest, weapon.MaxRest));
        }

        protected void FireWeapon()
        {
            if (!HasWeapon || weapon.Clip <= 0 || !enemy && !isBeingMindControlled) return;
            if (Rpg) { FireRocket(); return; }
            var shooting = ShootLibrary.Instance;
            var type = Ar2 ? BulletType.AR2 : BulletType.Pistol;
            var config = shooting?.GetBulletConfig(type);
            weapon.Clip--;
            Vector3 start = MuzzlePosition;
            Vector3 dir = ((isBeingMindControlled ? possessedAim : AGrunt.AimPoint(enemy)) - start).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 up = Vector3.Cross(dir, right);
            Vector2 spread = Random.insideUnitCircle * Mathf.Tan(weapon.Spread * .5f * Mathf.Deg2Rad);
            var ignored = new List<Transform> { transform };
            if (!provoked && GorillaTagger.Instance != null) ignored.Add(GorillaTagger.Instance.transform);
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
                if (npc && npc != this && !isBeingMindControlled && !Hostile(npc.transform)) ignored.Add(npc.transform);
            if (config != null)
                shooting.FireShot(type, start, start + dir + right * spread.x + up * spread.y, transform,
                    damageMultiplier: weapon.Damage / Mathf.Max(.01f, config.damage), ignoreTransforms: ignored);
            var clip = ShotClip(weapon.Kind);
            if (clip && Actor) AudioSource.PlayClipAtPoint(clip, start, .8f);
            if (weapon.Flash) weapon.Flash.Play(true);
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gunfire, start, 1f, .3f, true);
            if (IsNetworkReplica) return;
            PhysNetwork.PhysNetworking.PublishNpcEffect(this, "cfire", start, dir);
        }

        const float RocketRadius = 200 * HU, SafeDistance = RocketRadius + 64 * HU;
        static readonly int[] GunshipOffsets = { 512, -512, 128, -128 };
        Rocket guidedRocket;
        Vector3 laserAim;
        float guideUntil;
        bool avoidPlayer;
        RpgLaser laser;
        float nextLaserSync;

        bool PlayerInBlastZone(Vector3 point)
        {
            var player = GlobalGorillaTransform;
            if (provoked || !player) return false;
            var root = GorillaLocomotion.GTPlayer.Instance?.transform;
            return ((root ? root.position : player.position) - point).sqrMagnitude < SafeDistance * SafeDistance;
        }

        Vector3 LaunchAim(Vector3 start)
        {
            if (isBeingMindControlled) return possessedAim;
            Vector3 aim = AGrunt.AimPoint(enemy);
            if (!enemy.GetComponent<FlyingNPCs.GunShip>()) return aim;
            foreach (int offset in GunshipOffsets)
            {
                Vector3 test = aim + Flat(transform.right) * (offset * HU) +
                    Vector3.up * Random.Range(-512 * HU, 512 * HU);
                if (ClearLine(start, test, null)) return test;
            }
            return aim;
        }

        void GuideRocket(float now)
        {
            guidedRocket.StopNpcGuidance();
            if (!Rpg || guidedRocket.isAuger || now >= guideUntil) return;
            if (isBeingMindControlled) laserAim = PossessedTarget();
            else if (!avoidPlayer)
            {
                if (!enemy) { guideUntil = 0; return; }
                if (!CanSee(enemy)) return;
                Vector3 point = AGrunt.AimPoint(enemy);
                if (PlayerInBlastZone(point))
                {
                    avoidPlayer = true;
                    SpeakIfAllowed(Concepts.WatchOut);
                }
                else laserAim = Vector3.MoveTowards(laserAim, point, 90 * HU);
            }
            if (avoidPlayer) laserAim += Vector3.up * (90 * HU);
            if (!isBeingMindControlled) laserAim += new Vector3(-1, 1, 1) * (18 * HU * Mathf.Sin(now));
            Vector3 origin = MuzzlePosition;
            Vector3 direction = (laserAim - origin).normalized;
            const float range = 56756 * HU;
            RaycastHit hit = Trace(origin, direction, range);
            Vector3 dot = hit.collider ? hit.point - hit.normal * (10 * HU) : origin + direction * range;
            var target = hit.collider ? hit.collider.GetComponentInParent<GNPC>() : null;
            guidedRocket.GuideNpcMissile(origin, dot, target || (hit.collider && hit.collider.GetComponentInParent<GTHealth>()), target is Strider);
            Vector3 spot = hit.collider ? hit.point : dot;
            ShowLaser(spot, hit.normal, .3f);
            if (IsNetworkReplica || now < nextLaserSync) return;
            nextLaserSync = now + .2f;
            PhysNetwork.PhysNetworking.PublishNpcEffect(this, "claser", origin, hit.normal, spot);
        }

        void ShowLaser(Vector3 spot, Vector3 normal, float hold)
        {
            if (!laser) laser = RpgLaser.Create(weapon?.Muzzle ? weapon.Muzzle : transform);
            laser.Aim(spot, normal, hold, .06f);
        }

        void FireRocket()
        {
            if (guidedRocket || !isBeingMindControlled && (!enemy.GetComponent<Strider>() && PlayerInBlastZone(enemy.position))) return;
            weapon.Clip--;
            Vector3 start = MuzzlePosition;
            Vector3 aim = LaunchAim(start);
            Vector3 dir = (aim - start).normalized;
            if (dir.sqrMagnitude < .01f) dir = transform.forward;
            var prefab = Plugin.Instance != null ? Plugin.Instance.RocketProjectilePrefab : null;
            GameObject rocket = prefab ? Instantiate(prefab, start, Quaternion.LookRotation(dir)) : new GameObject("NPCRocket");
            if (!prefab) rocket.transform.SetPositionAndRotation(start, Quaternion.LookRotation(dir));
            var body = rocket.GetComponent<Rigidbody>();
            if (!body) body = rocket.AddComponent<Rigidbody>();
            body.useGravity = false;
            var rocketCollider = rocket.GetComponent<Collider>();
            if (!rocketCollider)
            {
                var sphere = rocket.AddComponent<SphereCollider>();
                sphere.radius = .12f;
                rocketCollider = sphere;
            }
            foreach (var own in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(rocketCollider, own);
            var flight = rocket.AddComponent<Rocket>();
            flight.rb = body;
            guidedRocket = flight;
            laserAim = aim;
            guideUntil = Time.time + 15f;
            avoidPlayer = false;
            flight.LaunchNpcMissile(dir, HU);
            var explosive = rocket.AddComponent<ExplosiveObject>();
            explosive.ownerNpc = this;
            explosive.destructOnTouch = true;
            explosive.explosionDelay = 16f;
            var defaults = ExplosionLibrary.Instance?.GetExplosionData("Default");
            explosive.explosionData = new ExplosionLibrary.ExplosionData
            {
                ParticlePrefab = defaults?.ParticlePrefab, BoomSFX = defaults?.BoomSFX, ExplosionForce = defaults?.ExplosionForce ?? 19000f,
                ExplosionRadius = RocketRadius, DamageAmount = 200, IsLethal = false, DamagePlayer = true,
            };
            if (rocket.TryGetComponent<AudioSource>(out var rocketSource)) explosive.source = rocketSource;
            var clip = Plugin.Instance != null && Plugin.Instance.RocketLauncherSounds is { Length: > 0 } sounds
                ? sounds[0] : GSounds.Get("weapon_rpg_single");
            if (clip && Actor) AudioSource.PlayClipAtPoint(clip, start, .9f);
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gunfire, start, 2f, .3f, true);
            if (IsNetworkReplica) return;
            PhysNetwork.PhysNetworking.PublishNpcEffect(this, "crpg", start, dir);
        }

        static AudioClip ShotClip(WeaponKind kind) => kind switch
        {
            WeaponKind.Ar2 => AR2.ShotSound,
            WeaponKind.Smg1 => SMG.ShotSound,
            WeaponKind.AlyxGun => GSounds.Get(Random.value < .5f ? "alyx_gun_fire5" : "alyx_gun_fire6"),
            WeaponKind.Annabelle => GSounds.Get("monk_shotgun_fire"),
            _ => Plugin.Instance?.PistolshootSounds is { Length: > 0 } p ? p[Random.Range(0, p.Length)] : null,
        };

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            if (effect == "cfire")
            {
                var clip = ShotClip(weapon?.Kind ?? WeaponKind.None);
                if (clip) AudioSource.PlayClipAtPoint(clip, point, .8f);
                if (weapon?.Flash) weapon.Flash.Play(true);
                return;
            }
            if (effect == "cgrenade")
            {
                SpawnGrenade(point, direction, false);
                return;
            }
            if (effect == "claser")
            {
                if (Rpg) ShowLaser(extra, direction, .5f);
                return;
            }
            if (effect == "crpg")
            {
                var clip = Plugin.Instance != null && Plugin.Instance.RocketLauncherSounds is { Length: > 0 } sounds
                    ? sounds[0] : GSounds.Get("weapon_rpg_single");
                if (clip) AudioSource.PlayClipAtPoint(clip, point, .9f);
                return;
            }
            base.ReplayNpcEffect(effect, point, direction, extra);
        }

        protected void Reload()
        {
            if (!HasWeapon) return;
            if (Rpg) { weapon.Clip = weapon.MaxClip; return; }
            string act = (inCover && Rifle ? "ACT_RELOAD_" + WeaponSuffix + "_LOW" : "ACT_RELOAD_" + WeaponSuffix);
            if (weapon.Kind is WeaponKind.Pistol or WeaponKind.AlyxGun) act = "ACT_RELOAD_PISTOL";
            if (!PlayActivityOnce(act) && !PlayActivityOnce("ACT_RELOAD_SMG1")) weapon.Clip = weapon.MaxClip;
        }

        bool FindCover(Vector3 threat, float now)
        {
            Vector3 away = Flat(transform.position - threat).normalized;
            if (away.sqrMagnitude < .01f) away = -transform.forward;
            Vector3 best = default;
            float score = float.NegativeInfinity;
            for (int i = 0; i < 10; i++)
            {
                var sample = transform.position + Quaternion.AngleAxis((i % 5 - 2) * 33f, Vector3.up) * away * (i < 5 ? 3f : 6f);
                if (!TryPath(sample, out var goal)) continue;
                bool hidden = !ClearLine(goal + Vector3.up * 36 * HU, threat + Vector3.up, enemy);
                float rating = (goal - threat).magnitude + (hidden ? 10 : 0);
                if (rating <= score) continue;
                score = rating;
                best = goal;
            }
            if (score == float.NegativeInfinity || !MoveTo(best, RunActivity, .25f)) return false;
            coverUntil = now + 4;
            inCover = true;
            return true;
        }

        protected override void HandleAnimEvent(StudioAnimLibrary.Event e)
        {
            switch (e.id)
            {
                case 3002: case 3007: case 3014:
                    lastShotEvent = Time.time;
                    if (enemy) FireWeapon();
                    return;
                case 3015:
                    if (weapon != null) weapon.Clip = weapon.MaxClip;
                    return;
                case 3005:
                    TossGrenade();
                    return;
                case 3001:
                    MeleeHit();
                    return;
            }
            base.HandleAnimEvent(e);
        }

        void MeleeHit()
        {
            Vector3 center = transform.position + transform.forward * .8f + Vector3.up;
            if (isBeingMindControlled)
            {
                PossessedMelee(center, .75f, 10, DamageType.Slash, out _);
                return;
            }
            foreach (var c in Physics.OverlapSphere(center, .6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(transform)) continue;
                var npc = c.GetComponentInParent<GNPC>();
                if (npc && Hostile(npc.transform))
                {
                    npc.TakeDamage(10, DamageType.Slash, c.ClosestPoint(center), -transform.forward, name);
                    return;
                }
                if (provoked && GTHealth.Instance && c.transform.IsChildOf(GorillaTagger.Instance.transform))
                {
                    GTHealth.Instance.Damage(10, DamageType.Slash, name);
                    return;
                }
            }
        }

        void TossGrenade()
        {
            if (IsNetworkReplica || grenades <= 0 || Plugin.Instance?.GrenadePrefab == null) return;
            grenades--;
            Actor.Rig.Attachment("anim_attachment_LH", out var hand, out _);
            Vector3 velocity = BallisticVelocity(hand, pendingGrenadeTarget, 1.1f);
            SpawnGrenade(hand, velocity, true);
            PhysNetwork.PhysNetworking.PublishNpcEffect(this, "cgrenade", hand, velocity);
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.SmellDanger, pendingGrenadeTarget, 3f, 3f, true);
        }

        void SpawnGrenade(Vector3 hand, Vector3 velocity, bool authoritative)
        {
            if (Plugin.Instance?.GrenadePrefab == null) return;
            var grenade = Instantiate(Plugin.Instance.GrenadePrefab, hand, Quaternion.identity);
            HL2Grenade.Apply(grenade);
            var explosive = grenade.GetComponent<ExplosiveObject>() ?? grenade.AddComponent<ExplosiveObject>();
            explosive.Authoritative = authoritative;
            explosive.ownerNpc = this;
            explosive.effect = grenade.GetComponentInChildren<ParticleSystem>();
            explosive.source = grenade.GetComponentInChildren<AudioSource>();
            explosive.destructOnTouch = false;
            explosive.explosionDelay = 3.5f;
            var defaults = ExplosionLibrary.Instance?.GetExplosionData("Default");
            if (defaults != null)
                explosive.explosionData = new ExplosionLibrary.ExplosionData
                {
                    ParticlePrefab = defaults.ParticlePrefab,
                    BoomSFX = HL2Grenade.ExplosionClips.Length > 0 ? HL2Grenade.ExplosionClips : defaults.BoomSFX,
                    ExplosionForce = defaults.ExplosionForce, ExplosionRadius = 250 * HU, DamageAmount = 150, IsLethal = false,
                };
            if (grenade.TryGetComponent<Rigidbody>(out var body))
            {
                body.linearVelocity = velocity;
                foreach (var c in grenade.GetComponentsInChildren<Collider>())
                    foreach (var own in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(c, own);
            }
            grenade.SetActive(true);
        }

        #region possession

        protected Vector3 possessedAim;
        bool possessedReloading;
        float nextPossessedGuide;

        protected internal override float PossessedAttackInterval => HasWeapon ? weapon.FireRate : .4f;
        protected internal override bool PossessedCanMelee => true;

        protected internal override void OnPossessed()
        {
            base.OnPossessed();
            enemy = null;
            inCover = false;
            lastContact = -100f;
            possessedReloading = false;
            CurrentReadiness = HasWeapon ? Readiness.Agitated : Readiness.Relaxed;
            SetState(HasWeapon ? NpcState.Combat : NpcState.Alert);
        }

        protected internal override void OnPossessionEnded()
        {
            enemy = null;
            nextPath = nextSight = 0f;
            FinishPossessedReload();
            base.OnPossessionEnded();
        }

        protected override void PossessedTick(float now)
        {
            CurrentReadiness = HasWeapon ? Readiness.Agitated : Readiness.Relaxed;
            if (possessedReloading && !PlayingOnce) FinishPossessedReload();
            if (guidedRocket && now >= nextPossessedGuide)
            {
                nextPossessedGuide = now + .1f;
                GuideRocket(now);
            }
            if (Rpg && weapon.Clip <= 0 && !guidedRocket && now >= nextFire) weapon.Clip = weapon.MaxClip;
        }

        void FinishPossessedReload()
        {
            if (possessedReloading && weapon != null) weapon.Clip = weapon.MaxClip;
            possessedReloading = false;
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            float now = Time.time;
            if (PlayingOnce) return false;
            if (reload)
            {
                if (!HasWeapon) return SpeakIfAllowed(Concepts.Idle, null, true);
                if (Rpg || weapon.Clip >= weapon.MaxClip) return false;
                PossessedReload();
                return true;
            }
            if (!HasWeapon) return PossessedSwing(now);
            if (now < nextFire) return false;
            if (weapon.Clip <= 0)
            {
                if (!Rpg) PossessedReload();
                return false;
            }
            int before = weapon.Clip;
            possessedAim = PossessionAimPoint(aim, 100f);
            FireWeapon();
            if (weapon.Clip == before) return false;
            lastShotEvent = now;
            nextFire = now + (Rpg ? weapon.MinRest : weapon.FireRate);
            HoldPossessedStance("ACT_RANGE_ATTACK_" + WeaponSuffix, Mathf.Max(.3f, weapon.FireRate * 1.5f));
            PlayMovingShot("ACT_GESTURE_RANGE_ATTACK_" + WeaponSuffix);
            return true;
        }

        void PossessedReload()
        {
            Reload();
            possessedReloading = PlayingOnce;
        }

        protected bool PossessedSwing(float now)
        {
            if (now < nextMelee || !PlayActivityOnce("ACT_MELEE_ATTACK_SWING")) return false;
            nextMelee = now + 2;
            return true;
        }

        // close enough to touch, hit it. otherwise lob something.
        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            float now = Time.time;
            if (PlayingOnce) return true;
            if (grenades > 0 && now >= nextGrenade && !PossessionAimVictim(aim, 80 * HU))
            {
                nextGrenade = now + 10;
                pendingGrenadeTarget = PossessionAimPoint(aim, 14f);
                if (!PlayActivityOnce("ACT_RANGE_ATTACK_THROW")) TossGrenade();
                return true;
            }
            return PossessedSwing(now);
        }

        #endregion possession

        static Vector3 BallisticVelocity(Vector3 from, Vector3 to, float time)
        {
            Vector3 d = to - from;
            return new Vector3(d.x / time, d.y / time - .5f * Physics.gravity.y * time, d.z / time);
        }

        public override void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal)
        {
            hurtByFire |= type == DamageType.Burn;
            lastHitPoint = point;
            base.TakeDamage(damage, type, point, normal);
        }

        protected Vector3 lastHitPoint;

        protected override Dictionary<string, string> ShotModifiers()
        {
            float h = transform.InverseTransformPoint(lastHitPoint).y / HU;
            string loc = h < 34 ? "leg" : h > 60 ? null : Mathf.Abs(transform.InverseTransformPoint(lastHitPoint).x / HU) > 8 ? "arm" : "gut";
            var mods = new Dictionary<string, string> { ["damageammo"] = "bullet" };
            if (loc != null) mods["shotloc"] = loc;
            return mods;
        }

        protected void DropWeapon()
        {
            if (weapon?.Model) Destroy(weapon.Model);
            weapon = null;
        }
    }
}
