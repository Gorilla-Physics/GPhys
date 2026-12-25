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
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public static class VortigauntManager
    {
        public static readonly Dictionary<string, List<Vortigaunt>> squadsByName = new Dictionary<string, List<Vortigaunt>>();
        public static readonly List<Vortigaunt> allVortigaunts = new List<Vortigaunt>();
        public static readonly List<Vortigaunt> deadVortigaunts = new List<Vortigaunt>();

        public static void RegisterVortigaunt(Vortigaunt vortigaunt)
        {
            if (vortigaunt == null || allVortigaunts.Contains(vortigaunt)) return;
            allVortigaunts.Add(vortigaunt);
            if (!squadsByName.TryGetValue(vortigaunt.squadName, out var squad))
                squadsByName[vortigaunt.squadName] = squad = new List<Vortigaunt>();
            if (!squad.Contains(vortigaunt)) squad.Add(vortigaunt);
        }

        public static void UnregisterVortigaunt(Vortigaunt vortigaunt)
        {
            if (vortigaunt == null) return;
            allVortigaunts.Remove(vortigaunt);
            deadVortigaunts.Remove(vortigaunt);
            if (squadsByName.TryGetValue(vortigaunt.squadName, out var squad))
            {
                squad.Remove(vortigaunt);
                if (squad.Count == 0) squadsByName.Remove(vortigaunt.squadName);
            }
        }

        public static void MarkAsDead(Vortigaunt vortigaunt)
        {
            if (vortigaunt != null && !deadVortigaunts.Contains(vortigaunt)) deadVortigaunts.Add(vortigaunt);
        }

        public static List<Vortigaunt> GetSquadMembers(string squadName, Vector3 position, float range)
        {
            var result = new List<Vortigaunt>();
            if (!squadsByName.TryGetValue(squadName, out var squad)) return result;
            float rangeSqr = range * range;
            foreach (var member in squad)
                if (member != null && !member.IsDead && (member.transform.position - position).sqrMagnitude <= rangeSqr)
                    result.Add(member);
            return result;
        }

        public static Vortigaunt FindDeadVortigauntForResurrection(string squadName, Vector3 position, float range)
        {
            float rangeSqr = range * range;
            foreach (var dead in deadVortigaunts)
                if (dead != null && dead.squadName == squadName && (dead.transform.position - position).sqrMagnitude <= rangeSqr)
                    return dead;
            return null;
        }
    }

    public sealed class Vortigaunt : GPlayerCompanion
    {
        public enum State
        {
            Idle,
            Patrol,
            Alert,
            Hunt,
            Chase,
            MeleeAttack,
            RangedAttack,
            TakeCover,
            Resurrect,
            Dead,
        }

        public State currentState = State.Idle;
        public State previousState;

        public float walkSpeed = 2.5f;
        public float runSpeed = 4.5f;
        public float turnSpeed = 120f;
        public float detectionRange = 15f;
        public float loseTargetRange = 25f;
        public float meleeRange = 1.8f;
        public float zapRange = 20f;
        public float meleeDamage = 10f;
        public float zapDamage = 25f;
        public float attackCooldown = 3f;
        public float meleeAttackCooldown = 1.5f;
        public string squadName = "vortigaunt_squad";
        public float squadRange = 15f;
        public float resurrectRange = 10f;
        public bool canResurrect = true;
        public Transform currentTarget;
        public Vector3 lastKnownTargetPosition;
        public Vector3 patrolTarget;
        public float lastAttackTime = -100f;
        public float lastMeleeTime = -100f;
        public float lastSoundTime = -100f;
        public float lastSquadCheckTime = -100f;
        public float nextIdleSoundTime = -100f;
        public float armorChargeTarget = 15f;
        public float armorChargePerToken = 5f;
        public float armorRechargeStartFraction = 0.66f;
        public float allyRechargeFraction = 0.75f;
        public float allyHealPerToken = 10f;
        public float healRange = 480f;
        public float healStopRange = 120f;
        public float healWarmupTime = 0.45f;
        public float healTokenIntervalMin = 0.5f;
        public float healTokenIntervalMax = 1f;
        public float healCheckCooldown = 2f;
        public float healCooldown = 30f;
        public float healInterruptCooldown = 2f;
        public bool canRechargeSuit = true;
        public bool healthRegenerateEnabled;
        public float healAvailableAt = -100f;
        public float nextHealCheck = -100f;
        public float nextHealToken = -100f;
        public bool isHealing;
        public Transform healTarget;
        public float dispelRadius = 400f;
        public float dispelGibRange = 128f;
        public float dispelDamage = 100f;
        public float dispelSplashDamage = 25f;
        public float dispelPush = 8f;
        public float dispelCooldown = 15f;
        public float nextDispel = -100f;
        public int antlionDispelThreshold = 3;
        public float avoidRadius = 0.75f;
        public float companionSpacingScale = 1.35f;
        public bool isAttacking;
        public bool isZapping;
        public bool waitUntilProvoked;
        public int voicePitch = 100;
        public List<Vortigaunt> squadMembers = new List<Vortigaunt>();
        public Transform resurrectTarget;
        public string currentAnimation = string.Empty;
        public bool isProvoked
        {
            get => provoked;
            set => provoked = value;
        }

        public override string ClassName => "npc_vortigaunt";
        public override string FaceName => "VortigauntFace";
        public override string LibraryName => "VortigauntAnims";
        public override string NpcClass => "Xen-Social";

        const float VortHealth = 100f;
        const float MeleeRangeHU = 70f;
        const float ZapRangeHU = 100f * 12f;
        static readonly string[] ChargeClips = { "vortfx_attack_charge" };
        static readonly string[] ShootLoopClips = { "vortfx_shoot1", "vortfx_shoot2" };
        static readonly string[] ShootClips = { "vortfx_attack_shoot", "vortfx_shoot3", "vortfx_shoot4" };
        static readonly string[] SwingClips = { "vortfx_swing1", "vortfx_swing2" };
        static readonly string[] ClawClips = { "vortfx_claw_hit" };
        static readonly string[] ExplodeClips = { "vortfx_explode1", "vortfx_explode2" };
        static readonly string[] FootLeft = { "vortfx_foot1", "vortfx_foot3" };
        static readonly string[] FootRight = { "vortfx_foot2", "vortfx_foot4" };

        HL2FXLibrary.VortigauntFX vortFX;
        AudioSource fxSource;
        Transform leftHand, rightHand;
        bool glowStarted;
        bool healWarmupStarted;
        bool healBeamStarted;
        bool avoidingCrowd;
        bool dispelGlow;
        float healWarmupUntil;
        float nextAvoid;
        float nextZap;

        protected override void InitializeGNPC()
        {
            maxHealth = VortHealth;
            isDangerous = false;
            base.InitializeGNPC();
            currentHealth = maxHealth;
            VortigauntManager.RegisterVortigaunt(this);
            HandleFindSquad();
        }

        protected override Response FallbackResponse(string concept, IDictionary<string, string> modifiers)
        {
            string line = concept switch
            {
                Concepts.Hello => "greetingsfm",
                Concepts.Idle => Random.value < .5f ? "allinoneinall" : "morethanmeets",
                Concepts.Stare or Concepts.Use => "beofservice",
                Concepts.StartFollow or Concepts.JoinPlayer => "accompany",
                Concepts.StopFollow or Concepts.Stop => "herewestay",
                Concepts.Answer or Concepts.AnswerHello => "affirmed",
                Concepts.Heal => "allowrecharge",
                Concepts.WatchOut => "cautionfm",
                _ => null
            };
            return line == null ? null : new Response { Type = ResponseType.Speak,
                Value = "npc_vortigaunt." + line, Rule = "VortigauntFallback" };
        }

        protected override void OnBodyBuilt()
        {
            base.OnBodyBuilt();
            fxSource = gameObject.AddEmitter();
            fxSource.spatialBlend = 1f;
            fxSource.rolloffMode = AudioRolloffMode.Linear;
            fxSource.maxDistance = 30f;
            fxSource.playOnAwake = false;
            leftHand = MakeAttachment("leftclaw");
            rightHand = MakeAttachment("rightclaw");
            vortFX = HL2FXLibrary.Instance.CreateVortigauntFX();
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
            Bind("npc_vortigaunt");
            Bind("Vortigaunt");
            Bind("vortigaunt");
            Actor.Bindings.actors = bindings.ToArray();
            Actor.IdleExpression = "scenes/Expressions/CitizenIdle.vcd";
            Actor.AlertExpression = "scenes/Expressions/CitizenAlert_loop.vcd";
            Actor.CombatExpression = "scenes/Expressions/CitizenCombat_loop.vcd";
            Actor.PlayExpression(ExpressionForState(base.State));
        }

        Transform MakeAttachment(string attachmentName)
        {
            if (!Actor || !Actor.Rig) return null;
            var rig = Actor.Rig;
            StudioAnimLibrary.Attachment attachment = null;
            foreach (var a in rig.Face.Attachments)
                if (string.Equals(a.name, attachmentName, StringComparison.OrdinalIgnoreCase)) { attachment = a; break; }
            if (attachment == null) return null;
            var go = new GameObject("VortFX " + attachmentName);
            go.transform.SetParent(rig.Bones[attachment.bone], false);
            var local = attachment.local;
            go.transform.localPosition = local.GetColumn(3);
            go.transform.localRotation = Quaternion.LookRotation(local.GetColumn(2), local.GetColumn(1));
            return go.transform;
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
                if (Time.time - lastAttackTime < 4f || base.State == NpcState.Combat) return "ACT_IDLE_ANGRY";
                return "ACT_IDLE";
            }
        }

        protected override string WalkActivity => base.State == NpcState.Combat ? "ACT_WALK_AIM" : "ACT_WALK";
        protected override string RunActivity => base.State == NpcState.Combat ? "ACT_RUN_AIM" : "ACT_RUN";

        protected override Vector3 FormationGoal(Transform leader)
        {
            Vector3 goal = base.FormationGoal(leader);
            Vector3 offset = Flat(goal - leader.position);
            return leader.position + offset * companionSpacingScale;
        }

        public override void HandleFindSquad()
        {
            var suit = HEVSuit.Instance;
            var player = GlobalGorillaTransform;
            if (isDead || provoked || suit == null || player == null) return;
            var squad = suit.currentSquad;
            if (squad == null || squad.Leader == null)
                suit.currentSquad = squad = Squad.CreateSquad(Squad.SquadType.HostedByPlayer, new Squad.Member(player, suit));
            if (squad.Leader == null || squad.Leader.Player != suit) return;
            squad.Leader.Transform = player;
            squad.MaxMembers = Citizen.MaxPlayerSquad;
            if (currentSquad == squad) return;
            if (squad.NumMembers >= Citizen.MaxPlayerSquad) return;
            LeaveSquad();
            JoinSquad(squad);
            commandGoal = null;
            holdingPosition = false;
        }

        public void CommanderUse()
        {
            if (isDead || provoked) return;
            if (!InPlayerSquad)
            {
                var existing = HEVSuit.Instance != null ? HEVSuit.Instance.currentSquad : null;
                if (existing != null && existing.Type == Squad.SquadType.HostedByPlayer && existing.NumMembers >= Citizen.MaxPlayerSquad) return;
                HandleFindSquad();
                if (!InPlayerSquad) return;
                commandGoal = null;
                holdingPosition = false;
            }
            else if (commandGoal.HasValue)
            {
                commandGoal = null;
                holdingPosition = false;
            }
            else
            {
                LeaveSquad();
            }
        }

        public override void FollowCommand(string action, string[] param)
        {
            if (isDead) return;
            switch (action)
            {
                case "follow":
                    CommanderUse();
                    break;
                case "stay":
                    if (!InPlayerSquad) return;
                    commandGoal = transform.position;
                    holdingPosition = true;
                    nextPath = 0f;
                    break;
                case "goto":
                    if (!InPlayerSquad || param == null || param.Length < 3 ||
                        !float.TryParse(param[0], out float x) || !float.TryParse(param[1], out float y) || !float.TryParse(param[2], out float z))
                        return;
                    var dest = new Vector3(x, y, z);
                    if (float.IsNaN(dest.sqrMagnitude) || float.IsInfinity(dest.sqrMagnitude)) return;
                    int slot = SlotIndex();
                    Vector3 offset = Quaternion.Euler(0, slot * 90f, 0) * Vector3.forward * 48f * HU;
                    commandGoal = dest + offset;
                    holdingPosition = false;
                    nextPath = 0f;
                    break;
            }
        }

        protected override void OnStateChange(NpcState old, NpcState state)
        {
            base.OnStateChange(old, state);
            currentState = state switch
            {
                NpcState.Idle => State.Idle,
                NpcState.Alert => State.Alert,
                NpcState.Combat => State.Hunt,
                NpcState.Dead => State.Dead,
                _ => currentState,
            };
        }

        protected override void Think()
        {
            if (currentTarget && enemy == null)
            {
                enemy = currentTarget;
                lastSeen = lastKnownTargetPosition;
                lastContact = Time.time;
            }
            base.Think();
            if (enemy)
            {
                currentTarget = enemy;
                lastKnownTargetPosition = lastSeen;
            }
            else if (currentTarget && !Hostile(currentTarget))
            {
                currentTarget = null;
            }
        }

        protected override bool SelectCompanionSchedule(float now)
        {
            if (TrySuitRecharge(now)) return true;
            return TryAvoidCrowd(now);
        }

        bool TrySuitRecharge(float now)
        {
            if (!canRechargeSuit || isDead || provoked) return false;
            if (healTarget != null)
            {
                if (enemy)
                {
                    StopHealing(true);
                    return false;
                }
                return MaintainSuitRecharge(now);
            }
            if (enemy || now < healAvailableAt || now < nextHealCheck) return false;
            nextHealCheck = now + healCheckCooldown;
            Transform target = FindRechargeTarget();
            if (!target) return false;
            healTarget = target;
            isHealing = true;
            healWarmupStarted = false;
            healBeamStarted = false;
            avoidingCrowd = false;
            nextPath = 0f;
            return MaintainSuitRecharge(now);
        }

        bool MaintainSuitRecharge(float now)
        {
            if (!healTarget || isDead || provoked || enemy)
            {
                StopHealing(true);
                return false;
            }
            if (!NeedsSuitRecharge(healTarget, false))
            {
                StopHealing(false);
                return true;
            }
            Vector3 offset = AGrunt.AimPoint(healTarget) - transform.position;
            float dist = offset.magnitude;
            float stop = healStopRange * HU;
            if (dist > stop)
            {
                if (healBeamStarted) StopHealBeam();
                if (now >= nextPath)
                {
                    nextPath = now + .3f;
                    string act = dist > stop * 2.5f ? RunActivity : WalkActivity;
                    float reach = Mathf.Sqrt(Mathf.Max(0f, stop * stop - offset.y * offset.y));
                    if (!MoveTo(healTarget.position, act, Mathf.Max(0f, reach - .05f)) && !EnRoute)
                    {
                        StopHealing(true);
                        return false;
                    }
                }
                return true;
            }
            if (moving && !EnRoute) StopMoving();
            FaceTowards(healTarget.position);
            if (!healWarmupStarted)
            {
                healWarmupStarted = true;
                healWarmupUntil = now + healWarmupTime;
                StartHandGlow(1);
                SetActivity("ACT_VORTIGAUNT_HEAL");
            }
            if (!healBeamStarted)
            {
                if (now < healWarmupUntil) return true;
                BeginHealBeam(now);
            }
            if (now >= nextHealToken)
            {
                if (!ApplyRechargeToken(healTarget))
                {
                    StopHealing(false);
                    return true;
                }
                if (!NeedsSuitRecharge(healTarget, false))
                {
                    StopHealing(false);
                    return true;
                }
                nextHealToken = now + Random.Range(healTokenIntervalMin, healTokenIntervalMax);
            }
            return true;
        }

        Transform FindRechargeTarget()
        {
            var player = GlobalGorillaTransform;
            if (player && NeedsSuitRecharge(player, true) &&
                Vector3.Distance(player.position, transform.position) <= healRange * HU)
                return player;
            Transform best = null;
            float score = float.MaxValue;
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
            {
                if (!npc || npc == this || npc.IsDead) continue;
                var ally = npc as GPlayerAlly;
                if (!ally || ally.Provoked || !NeedsSuitRecharge(ally.transform, true)) continue;
                float dist = Vector3.Distance(ally.transform.position, transform.position);
                if (dist > healRange * HU) continue;
                if (currentSquad != null && ally.currentSquad == currentSquad) dist *= .5f;
                if (dist < score)
                {
                    score = dist;
                    best = ally.transform;
                }
            }
            return best;
        }

        bool NeedsSuitRecharge(Transform target, bool starting)
        {
            if (!target) return false;
            if (target == GlobalGorillaTransform)
            {
                var suit = HEVSuit.Instance;
                var health = GTHealth.Instance;
                if (suit == null || !suit.hevEquiped || health == null || health.currentHealth <= 0f) return false;
                float threshold = starting ? armorChargeTarget * armorRechargeStartFraction : armorChargeTarget;
                return health.currentShield < threshold;
            }
            var allyTarget = target.GetComponentInParent<GPlayerAlly>();
            if (!allyTarget || allyTarget == this || allyTarget.IsDead || allyTarget.Provoked || allyTarget.MaxHealth <= 0f) return false;
            float limit = starting ? allyTarget.MaxHealth * allyRechargeFraction : allyTarget.MaxHealth;
            return allyTarget.Health < limit;
        }

        bool ApplyRechargeToken(Transform target)
        {
            if (!target) return false;
            if (target == GlobalGorillaTransform)
            {
                var health = GTHealth.Instance;
                if (!health || health.currentShield >= armorChargeTarget) return false;
                float amount = Mathf.Min(armorChargePerToken + Random.Range(-1, 2), armorChargeTarget - health.currentShield);
                if (amount <= 0f) return false;
                health.PowerUpShield(amount);
                PlayOne(GSounds.Get("vortfx_suit_on"), .75f, 1f);
                return true;
            }
            var ally = target.GetComponentInParent<GPlayerAlly>();
            if (!ally || ally.IsDead || ally.Health >= ally.MaxHealth) return false;
            float heal = Mathf.Min(allyHealPerToken, ally.MaxHealth - ally.Health);
            if (heal <= 0f) return false;
            ally.Heal(heal);
            PlayOne(GSounds.Get("vortfx_suit_on"), .75f, 1.2f);
            return true;
        }

        void BeginHealBeam(float now)
        {
            if (!healTarget) return;
            healBeamStarted = true;
            nextHealToken = now;
            if (vortFX != null) vortFX.StartHeal(rightHand, healTarget);
            SpeakIfAllowed(Concepts.Heal, target: healTarget);
            PlayOne(GSounds.Get("vortfx_heal_loop"), .85f, 1.5f);
            if (!IsNetworkReplica)
                PhysNetwork.PhysNetworking.PublishNpcEffect(this, "vheal", AGrunt.AimPoint(healTarget), transform.forward);
        }

        void StopHealBeam()
        {
            if (vortFX != null) vortFX.StopHeal();
            healBeamStarted = false;
        }

        void StopHealing(bool interrupted)
        {
            StopHealBeam();
            healTarget = null;
            isHealing = false;
            healWarmupStarted = false;
            EndHandGlow();
            healAvailableAt = Time.time + (interrupted ? healInterruptCooldown : healCooldown);
        }

        bool TryAvoidCrowd(float now)
        {
            if (enemy || healTarget != null)
            {
                avoidingCrowd = false;
                return false;
            }
            if (avoidingCrowd)
            {
                if (moving && !Arrived) return true;
                if (moving) StopMoving();
                avoidingCrowd = false;
            }
            if (moving || now < nextAvoid) return false;
            Transform nearest = null;
            float best = avoidRadius * avoidRadius;
            void Check(Transform other)
            {
                if (!other || other == transform) return;
                if (Mathf.Abs(other.position.y - transform.position.y) > 2.5f) return;
                float d = Flat(other.position - transform.position).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = other;
                }
            }
            Check(GlobalGorillaTransform);
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
                if (npc && npc != this && !npc.IsDead && !Hostile(npc.transform) && npc is GPlayerAlly)
                    Check(npc.transform);
            if (!nearest) return false;
            Vector3 away = Flat(transform.position - nearest.position);
            if (away.sqrMagnitude < .0001f) away = -Flat(transform.forward);
            away.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, away);
            if (side.sqrMagnitude < .001f) side = transform.right;
            side.Normalize();
            float step = Mathf.Max(avoidRadius, .9f);
            for (int i = 0; i < 4; i++)
            {
                float sign = i % 2 == 0 ? 1f : -1f;
                float spread = i < 2 ? .8f : 1.4f;
                Vector3 dir = (away + side * sign * spread).normalized;
                if (MoveTo(transform.position + dir * step, WalkActivity, .13f))
                {
                    avoidingCrowd = true;
                    nextAvoid = now + 1.1f;
                    return true;
                }
            }
            return false;
        }

        protected override void CombatThink(float now)
        {
            if (!enemy) return;
            Vector3 aimPoint = AGrunt.AimPoint(enemy);
            bool visible = now - lastContact < .3f;
            float dist = Vector3.Distance(transform.position, enemy.position);
            SetAim(aimPoint - EyePosition(), true);
            if (IsAntlion(enemy) && now >= nextDispel && CountAntlionsNear(transform.position, dispelGibRange * HU) > antlionDispelThreshold)
            {
                FaceTowards(enemy.position);
                if (PlayActivityOnce("ACT_VORTIGAUNT_DISPEL"))
                {
                    nextDispel = now + dispelCooldown;
                    return;
                }
            }
            if (!visible)
            {
                if (now >= nextPath)
                {
                    nextPath = now + .4f;
                    if (!MoveTo(lastSeen, RunActivity, 1f) && !EnRoute) Idle();
                }
                return;
            }
            if (moving && !EnRoute) StopMoving();
            if (dist < MeleeRangeHU * HU && now >= nextMelee)
            {
                nextMelee = now + meleeAttackCooldown;
                FaceTowards(enemy.position);
                if (PlayActivityOnce(Random.value < 0.5f ? "ACT_MELEE_ATTACK1" : "ACT_MELEE_ATTACK2")) return;
            }
            if (dist <= ZapRangeHU * HU && now >= nextZap)
            {
                nextZap = now + Random.Range(2.6f, 3.4f);
                FaceTowards(enemy.position);
                if (PlayActivityOnce("ACT_RANGE_ATTACK1")) return;
            }
            if (dist > 180f * HU)
            {
                if (now >= nextPath)
                {
                    nextPath = now + .35f;
                    if (!MoveTo(enemy.position, dist > 260f * HU ? RunActivity : WalkActivity, 170f * HU) && !EnRoute) Idle();
                }
                return;
            }
            FaceTowards(enemy.position);
            if (!moving) Idle();
        }

        protected override void HandleAnimEvent(StudioAnimLibrary.Event e)
        {
            string eventName = e.name ?? "";
            if (eventName.StartsWith("AE_VORTIGAUNT_ZAP_POWERUP", StringComparison.OrdinalIgnoreCase))
            {
                int hand = HandFromOptions(e.options);
                ArmBeam(hand);
                StartHandGlow(hand);
                return;
            }
            if (string.Equals(eventName, "AE_VORTIGAUNT_SHOOT_SOUNDSTART", StringComparison.OrdinalIgnoreCase))
            {
                PlayRandom(ShootLoopClips, 0.9f, 1.5f);
                return;
            }
            if (eventName.StartsWith("AE_VORTIGAUNT_ZAP_SHOOT", StringComparison.OrdinalIgnoreCase))
            {
                ZapBeam(HandFromOptions(e.options));
                EndHandGlow();
                return;
            }
            if (eventName.StartsWith("AE_VORTIGAUNT_ZAP_DONE", StringComparison.OrdinalIgnoreCase))
            {
                StopBeams();
                EndHandGlow();
                return;
            }
            if (string.Equals(eventName, "AE_VORTIGAUNT_SWING_SOUND", StringComparison.OrdinalIgnoreCase))
            {
                PlayRandom(SwingClips, 0.85f, 1f);
                return;
            }
            if (string.Equals(eventName, "AE_VORTIGAUNT_CLAW_LEFT", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(eventName, "AE_VORTIGAUNT_CLAW_RIGHT", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(eventName, "AE_VORTIGAUNT_KICK", StringComparison.OrdinalIgnoreCase))
            {
                ClawHit();
                return;
            }
            if (string.Equals(eventName, "AE_NPC_LEFTFOOT", StringComparison.OrdinalIgnoreCase))
            {
                PlayFootstep(0, false);
                return;
            }
            if (string.Equals(eventName, "AE_NPC_RIGHTFOOT", StringComparison.OrdinalIgnoreCase))
            {
                PlayFootstep(1, false);
                return;
            }
            if (eventName.StartsWith("AE_VORTIGAUNT_HEAL_STARTGLOW", StringComparison.OrdinalIgnoreCase) ||
                eventName.StartsWith("AE_VORTIGAUNT_START_HEAL_GLOW", StringComparison.OrdinalIgnoreCase))
            {
                StartHandGlow(1);
                return;
            }
            if (eventName.StartsWith("AE_VORTIGAUNT_HEAL_STARTSOUND", StringComparison.OrdinalIgnoreCase))
            {
                PlayOne(GSounds.Get("vortfx_heal_loop"), .85f, 1.5f);
                return;
            }
            if (eventName.StartsWith("AE_VORTIGAUNT_HEAL_STARTBEAMS", StringComparison.OrdinalIgnoreCase) ||
                eventName.StartsWith("AE_VORTIGAUNT_HEAL_PAUSE", StringComparison.OrdinalIgnoreCase))
            {
                if (healTarget) BeginHealBeam(Time.time);
                return;
            }
            if (eventName.StartsWith("AE_VORTIGAUNT_STOP_HEAL_GLOW", StringComparison.OrdinalIgnoreCase))
            {
                if (!healBeamStarted) EndHandGlow();
                return;
            }
            if (eventName.StartsWith("AE_VORTIGAUNT_START_DISPEL", StringComparison.OrdinalIgnoreCase) ||
                eventName.StartsWith("AE_VORTIGAUNT_START_HURT_GLOW", StringComparison.OrdinalIgnoreCase))
            {
                StartDispelGlow();
                return;
            }
            if (eventName.StartsWith("AE_VORTIGAUNT_ACCEL_DISPEL", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            if (eventName.StartsWith("AE_VORTIGAUNT_DISPEL", StringComparison.OrdinalIgnoreCase))
            {
                DispelAntlions(transform.position, dispelRadius, true);
                return;
            }
            if (eventName.StartsWith("AE_VORTIGAUNT_STOP_HURT_GLOW", StringComparison.OrdinalIgnoreCase))
            {
                if (!dispelGlow) return;
                dispelGlow = false;
                EndHandGlow();
                return;
            }
            base.HandleAnimEvent(e);
        }

        static int HandFromOptions(string options)
        {
            if (string.IsNullOrEmpty(options)) return 2;
            return int.TryParse(options, out int hand) ? Mathf.Clamp(hand, 0, 2) : 2;
        }

        protected override void PlayFootstep(int side, bool run)
        {
            var names = side == 0 ? FootLeft : FootRight;
            PlayOne(GSounds.Get(names[Random.Range(0, names.Length)]), run ? 0.75f : 0.55f, Random.Range(0.95f, 1.05f));
        }

        void PlayOne(AudioClip clip, float volume, float pitch)
        {
            if (!clip || !fxSource) return;
            fxSource.pitch = pitch;
            fxSource.PlayOneShot(clip, volume);
        }

        void PlayRandom(string[] keys, float volume, float pitch = 1f)
        {
            if (keys == null || keys.Length == 0) return;
            PlayOne(GSounds.Get(keys[Random.Range(0, keys.Length)]), volume, pitch);
        }

        void ArmBeam(int nHand)
        {
            if (vortFX == null) return;
            if (nHand == 0 || nHand == 2) ArmBeamSide(0);
            if (nHand == 1 || nHand == 2) ArmBeamSide(1);
        }

        void ArmBeamSide(int sideIndex)
        {
            Transform hand = sideIndex == 0 ? leftHand : rightHand;
            if (hand == null) return;
            float side = sideIndex == 0 ? -1f : 1f;
            Vector3 forward = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = transform.up;
            Vector3 src = EyePosition() + up * (36f * HU) + right * (side * 16f * HU) + forward * (32f * HU);
            float bestDist = 10f * 12f * HU;
            bool found = false;
            RaycastHit best = default;
            for (int i = 0; i < 3; i++)
            {
                Vector3 aim = forward * Random.Range(-1f, 1f) + right * (side * Random.Range(0f, 1f)) + up * Random.Range(-1f, 1f);
                if (aim.sqrMagnitude < 0.001f) continue;
                aim.Normalize();
                var hit = Trace(src, aim, 10f * 12f * HU);
                if (hit.collider != null && hit.distance < bestDist)
                {
                    bestDist = hit.distance;
                    best = hit;
                    found = true;
                }
            }
            if (found) vortFX.AddArc(hand, best.point);
        }

        void StartHandGlow(int nHand)
        {
            if (vortFX == null) return;
            if (!glowStarted)
            {
                glowStarted = true;
                PlayRandom(ChargeClips, 0.9f, 1.5f);
            }
            Transform left = nHand == 0 || nHand == 2 ? leftHand : null;
            Transform right = nHand == 1 || nHand == 2 ? rightHand : null;
            vortFX.StartGlow(left, right);
        }

        void EndHandGlow()
        {
            glowStarted = false;
            if (vortFX == null) return;
            vortFX.StopGlow();
            vortFX.ClearArcs();
        }

        void StopBeams()
        {
            if (vortFX == null) return;
            vortFX.StopBeam();
            vortFX.ClearArcs();
        }

        void ZapBeam(int nHand)
        {
            Vector3 src = EyePosition();
            Vector3 forward = transform.forward;
            Vector3 aim = enemy ? (AGrunt.AimPoint(enemy) - src).normalized : forward;
            if (isBeingMindControlled) aim = (PossessedTarget(ZapRangeHU * HU) - src).normalized;
            if (aim.sqrMagnitude < 0.001f) aim = forward;
            if (Vector3.Dot(aim, forward) < 0.5f) aim = forward;
            var hit = Trace(src, aim, ZapRangeHU * HU);
            Vector3 end = hit.collider != null ? hit.point : src + aim * (ZapRangeHU * HU);
            var struck = isBeingMindControlled ? PossessionAimVictim(PossessionAimDirection, ZapRangeHU * HU) : null;
            if (struck) end = AGrunt.AimPoint(struck);
            Transform left = nHand == 0 || nHand == 2 ? leftHand : null;
            Transform right = nHand == 1 || nHand == 2 ? rightHand : null;
            if (vortFX != null)
            {
                vortFX.StartBeam(left, right, end);
                vortFX.Blast(end);
            }
            PlayRandom(ShootClips, 1f, 1f);
            lastAttackTime = Time.time;
            if (isBeingMindControlled)
            {
                if (PossessedDamage(struck, zapDamage, GTHealth.DamageType.Shock, end, aim) && IsAntlion(struck))
                    DispelAntlions(end, 200f, false);
            }
            else if (hit.collider != null)
            {
                var npc = hit.collider.GetComponentInParent<GNPC>();
                if (npc && Hostile(npc.transform))
                    npc.TakeDamage(zapDamage, GTHealth.DamageType.Shock, hit.point, -aim, name);
                else if (provoked && GTHealth.Instance && GorillaTagger.Instance &&
                    hit.collider.transform.IsChildOf(GorillaTagger.Instance.transform))
                    GTHealth.Instance.Damage(zapDamage, GTHealth.DamageType.Shock, name);
                if (npc && IsAntlion(npc.transform))
                    DispelAntlions(hit.point, 200f, false);
            }
            if (!IsNetworkReplica)
                PhysNetwork.PhysNetworking.PublishNpcEffect(this, "vzap", end, aim);
        }

        void ClawHit()
        {
            Vector3 center = transform.position + transform.forward * 0.75f + Vector3.up * 0.9f;
            if (isBeingMindControlled)
            {
                if (!PossessedMelee(center, .75f, meleeDamage, GTHealth.DamageType.Slash, out _)) return;
                PlayRandom(ClawClips, 0.85f, 1f);
                lastMeleeTime = Time.time;
                return;
            }
            foreach (var c in Physics.OverlapSphere(center, 0.7f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(transform)) continue;
                var npc = c.GetComponentInParent<GNPC>();
                if (npc && Hostile(npc.transform))
                {
                    npc.TakeDamage(meleeDamage, GTHealth.DamageType.Slash, c.ClosestPoint(center), -transform.forward, name);
                    PlayRandom(ClawClips, 0.85f, 1f);
                    lastMeleeTime = Time.time;
                    return;
                }
                if (provoked && GTHealth.Instance && GorillaTagger.Instance &&
                    c.transform.IsChildOf(GorillaTagger.Instance.transform))
                {
                    GTHealth.Instance.Damage(meleeDamage, GTHealth.DamageType.Slash, name);
                    PlayRandom(ClawClips, 0.85f, 1f);
                    lastMeleeTime = Time.time;
                    return;
                }
            }
        }

        protected internal override void OnPossessed()
        {
            if (healTarget) StopHealing(true);
            currentTarget = null;
            avoidingCrowd = false;
            base.OnPossessed();
            SetState(NpcState.Combat);
        }

        protected internal override void OnPossessionEnded()
        {
            if (healTarget) StopHealing(true);
            currentTarget = null;
            base.OnPossessionEnded();
        }

        protected override void PossessedTick(float now)
        {
            if (!healTarget || PlayingOnce) return;
            // wandering out of reach ends it, MaintainSuitRecharge can't walk after them right now.
            MaintainSuitRecharge(now);
            if (healTarget) HoldPossessedStance("ACT_VORTIGAUNT_HEAL", .2f);
        }

        // valve kept the vortessence to themselves. have some, as a treat
        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            float now = Time.time;
            if (PlayingOnce || now < (reload ? nextDispel : nextZap)) return false;
            if (healTarget) StopHealing(true);
            if (!PlayActivityOnce(reload ? "ACT_VORTIGAUNT_DISPEL" : "ACT_RANGE_ATTACK1")) return false;
            if (reload) nextDispel = now + dispelCooldown;
            else nextZap = now + Random.Range(2.6f, 3.4f);
            return true;
        }

        // hurt friends get healed, everyone else gets the claws.
        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            float now = Time.time;
            if (PlayingOnce) return true;
            if (healTarget)
            {
                StopHealing(true);
                return true;
            }
            if (now >= healAvailableAt && PossessionAimVictim(aim, healStopRange * HU) is { } friend &&
                !friend.TryGetComponent<Vortigaunt>(out _) && NeedsSuitRecharge(friend, false))
            {
                healTarget = friend;
                isHealing = true;
                healWarmupStarted = healBeamStarted = false;
                return true;
            }
            if (now < nextMelee) return true;
            if (!PlayActivityOnce(Random.value < .5f ? "ACT_MELEE_ATTACK1" : "ACT_MELEE_ATTACK2")) return false;
            nextMelee = now + meleeAttackCooldown;
            return true;
        }

        void StartDispelGlow()
        {
            dispelGlow = true;
            glowStarted = false;
            StartHandGlow(2);
        }

        bool IsAntlion(Transform target)
        {
            return target && target.TryGetComponent<GNPC>(out var npc) &&
                   string.Equals(npc.NpcClass, "Xen-AntlionSpecies", StringComparison.OrdinalIgnoreCase);
        }

        int CountAntlionsNear(Vector3 center, float radius)
        {
            int count = 0;
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
            {
                if (!npc || npc == this || npc.IsDead) continue;
                if (!IsAntlion(npc.transform)) continue;
                if (Vector3.Distance(npc.transform.position, center) <= radius) count++;
            }
            return count;
        }

        void KnockbackNpc(GNPC npc, Vector3 dir, float force)
        {
            var body = npc.GetComponent<Rigidbody>();
            if (!body) body = npc.GetComponentInChildren<Rigidbody>();
            if (body && !body.isKinematic)
                body.AddForce((dir + Vector3.up * .45f).normalized * force, ForceMode.VelocityChange);
        }

        public void Dispel()
        {
            if (isDead || (PlayingOnce && Activity == "ACT_VORTIGAUNT_DISPEL")) return;
            PlayActivityOnce("ACT_VORTIGAUNT_DISPEL");
        }

        public void DispelAntlions(Vector3 origin, float radius, bool shockwave = true)
        {
            if (shockwave)
            {
                if (vortFX != null) vortFX.Dispel(origin, radius);
                PlayRandom(ExplodeClips, 1f, .9f);
                lastAttackTime = Time.time;
                if (!IsNetworkReplica)
                    PhysNetwork.PhysNetworking.PublishNpcEffect(this, "vdispel", origin, transform.forward, new Vector3(radius, 0f, 0f));
            }
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
            {
                if (!npc || npc == this || npc.IsDead) continue;
                bool antlion = IsAntlion(npc.transform);
                if (!antlion && !Hostile(npc.transform) && !(PossessedCanHit(npc.transform) && npc is not GPlayerAlly)) continue;
                if (antlion && currentSquad != null && npc.currentSquad == currentSquad) continue;
                Vector3 delta = npc.transform.position - origin;
                float dist = delta.magnitude;
                if (dist > radius * HU) continue;
                Vector3 dir = Flat(delta).normalized;
                if (dir.sqrMagnitude < .001f) dir = transform.forward;
                if (shockwave && antlion && dist <= dispelGibRange * HU)
                    npc.TakeDamage(dispelDamage, GTHealth.DamageType.Shock, npc.WorldSpaceCenter(), dir, name);
                else if (antlion)
                {
                    if (shockwave)
                        npc.TakeDamage(dispelSplashDamage, GTHealth.DamageType.Shock, npc.WorldSpaceCenter(), dir, name);
                    KnockbackNpc(npc, dir, shockwave ? dispelPush : dispelPush * .5f);
                }
                else if (shockwave && dist <= radius * HU * .5f)
                {
                    npc.TakeDamage(dispelSplashDamage, GTHealth.DamageType.Shock, npc.WorldSpaceCenter(), dir, name);
                    KnockbackNpc(npc, dir, dispelPush);
                }
            }
            if (shockwave && isBeingMindControlled)
                foreach (var head in RetroPlayerTargets.RemoteHeads())
                    if ((head.position - origin).sqrMagnitude <= radius * HU * .5f * (radius * HU * .5f))
                        PossessedDamage(head, dispelSplashDamage, GTHealth.DamageType.Shock, head.position, (head.position - origin).normalized);
            if (shockwave)
            {
                dispelGlow = false;
                EndHandGlow();
            }
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            if (effect == "vzap")
            {
                vortFX?.Blast(point);
                PlayRandom(ExplodeClips, 0.9f, 1f);
                return;
            }
            if (effect == "vdispel")
            {
                float radius = extra.x > 0f ? extra.x : dispelRadius;
                vortFX?.Dispel(point, radius);
                PlayRandom(ExplodeClips, .9f, .9f);
                return;
            }
            if (effect == "vheal")
            {
                vortFX?.Blast(point);
                PlayOne(GSounds.Get("vortfx_heal_loop"), .6f, 1.5f);
                return;
            }
            base.ReplayNpcEffect(effect, point, direction, extra);
        }

        public void ChangeState(State newState)
        {
            if (currentState == newState) return;
            previousState = currentState;
            currentState = newState;
            switch (newState)
            {
                case State.Idle:
                case State.Patrol:
                    SetState(NpcState.Idle);
                    break;
                case State.Alert:
                    if (currentTarget)
                    {
                        enemy = currentTarget;
                        lastSeen = lastKnownTargetPosition;
                        lastContact = Time.time;
                    }
                    SetState(NpcState.Alert);
                    break;
                case State.Hunt:
                case State.Chase:
                case State.MeleeAttack:
                case State.RangedAttack:
                case State.TakeCover:
                    if (currentTarget)
                    {
                        enemy = currentTarget;
                        lastSeen = lastKnownTargetPosition;
                        lastContact = Time.time;
                    }
                    SetState(NpcState.Combat);
                    break;
                case State.Dead:
                    SetState(NpcState.Dead);
                    break;
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, true, out var parsed))
            {
                ChangeState(parsed);
                return;
            }
            base.HandleForceChangeState(newState);
        }

        public override string GetCurrentState() => currentState.ToString();

        protected override void OnDie()
        {
            base.OnDie();
            LeaveSquad();
            isProvoked = false;
            glowStarted = false;
            isHealing = false;
            healTarget = null;
            dispelGlow = false;
            if (vortFX != null)
            {
                vortFX.Clear();
                if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.ReleaseVortigauntFX(vortFX);
                vortFX = null;
            }
            VortigauntManager.UnregisterVortigaunt(this);
            VortigauntManager.MarkAsDead(this);
            BecomeRagdoll();
            Destroy(gameObject, 0.05f);
        }

        protected override void OnDestroy()
        {
            VortigauntManager.UnregisterVortigaunt(this);
            if (vortFX != null)
            {
                vortFX.Clear();
                if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.ReleaseVortigauntFX(vortFX);
                vortFX = null;
            }
            base.OnDestroy();
        }
    }
}
