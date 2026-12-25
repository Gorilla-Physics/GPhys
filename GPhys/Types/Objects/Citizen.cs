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
using System.Globalization;
using GPhys.Abstracts;
using GPhys.Types.Studio;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class Citizen : GPlayerCompanion
    {
        public enum CitizenType { Default, Downtrodden, Refugee, Rebel, Unique }
        public enum ExpressionType { Unassigned, Scared, Normal, Angry }

        public const int MaxPlayerSquad = 4;

        public static readonly string[] RandomHeads =
        {
            "male_01", "male_02", "female_01", "male_03", "female_02", "male_04", "female_03", "male_05", "female_04",
            "male_06", "female_06", "male_07", "female_07", "male_08", "male_09",
        };
        static readonly string[] ModelLocs = { "group01", "group01", "group02", "group03{0}" };

        static readonly string[][] Expressions =
        {
            null,
            new[] { "scenes/Expressions/citizen_scared_idle_01.vcd", "scenes/Expressions/citizen_scared_alert_01.vcd", "scenes/Expressions/citizen_scared_combat_01.vcd" },
            new[] { "scenes/Expressions/citizen_normal_idle_01.vcd", "scenes/Expressions/citizen_normal_alert_01.vcd", "scenes/Expressions/citizen_normal_combat_01.vcd" },
            new[] { "scenes/Expressions/citizen_angry_idle_01.vcd", "scenes/Expressions/citizen_angry_alert_01.vcd", "scenes/Expressions/citizen_angry_combat_01.vcd" },
        };

        const float SkHealth = 40, HealPlayer = 25, HealPlayerDelay = 25, GiveAmmoDelay = 10, HealPlayerMinPct = .6f,
            HealPlayerMinForced = 10, HealAlly = 30, HealAllyDelay = 20, StareHealTime = 5, PlayerStareDist = 72, PlayerStareTime = 1;
        const float HealMoveRange = 30 * 12, HealTargetRange = 120;

        public CitizenType Type = CitizenType.Default;
        public ExpressionType Expression;
        public bool Medic, AmmoResupplier, Bloody;
        public int HeadIndex = -1;
        public string UniqueModel;
        public WeaponKind StartWeapon = WeaponKind.None;
        public int StartGrenades;
        bool appearanceChosen;

        float playerHealTime, allyHealTime, playerGiveAmmoTime, timePlayerStare = float.MaxValue, timeNextHealStare;
        Transform healTarget;
        static int useFrame = -1;
        static bool useHeld;

        public string Head => HeadIndex >= 0 && HeadIndex < RandomHeads.Length ? RandomHeads[HeadIndex] : "male_01";
        public bool Female => Type == CitizenType.Unique ? UniqueModel?.Contains("female") == true : Head.StartsWith("female", StringComparison.Ordinal);
        public string ModelGroup => Type == CitizenType.Unique && UniqueModel != null ? UniqueModel.Split('/')[0] :
            string.Format(ModelLocs[(int)Type], Medic ? "m" : "");
        public string ModelName => Type == CitizenType.Unique && UniqueModel != null ? UniqueModel : ModelGroup + "/" + Head + (Bloody ? "_bloody" : "");
        public override string ClassName => "npc_citizen";
        public override string FaceName => "cit_" + ModelName.Replace('/', '_');
        public override string LibraryName => Female ? "CitizenAnims_female" : "CitizenAnims_male";

        static readonly List<Citizen> citizens = new();

        protected override void InitializeGNPC()
        {
            maxHealth = SkHealth;
            isDangerous = false;
            ChooseAppearance();
            citizens.Add(this);
            base.InitializeGNPC();
            currentHealth = maxHealth;
        }

        protected override void OnDestroy()
        {
            citizens.Remove(this);
            LeaveSquad();
            base.OnDestroy();
        }

        void ChooseAppearance()
        {
            if (appearanceChosen) return;
            appearanceChosen = true;
            if (Type == CitizenType.Default) Type = TypeForMap(Maps.Source.SourceMapSpeech.Map ?? SceneManager.GetActiveScene().name);
            if (HeadIndex < 0 && Type != CitizenType.Unique) HeadIndex = SelectHead(Type, Medic, '\0', this);
            if (Expression == ExpressionType.Unassigned)
                Expression = Type switch
                {
                    CitizenType.Downtrodden or CitizenType.Refugee => (ExpressionType)Random.Range((int)ExpressionType.Scared, (int)ExpressionType.Normal + 1),
                    CitizenType.Rebel => (ExpressionType)Random.Range((int)ExpressionType.Scared, (int)ExpressionType.Angry + 1),
                    _ => ExpressionType.Normal,
                };
        }

        public static CitizenType TypeForMap(string map)
        {
            map = (map ?? "").ToLowerInvariant();
            (string tag, CitizenType type)[] mappings =
            {
                ("trainstation", CitizenType.Downtrodden), ("canals", CitizenType.Refugee), ("town", CitizenType.Refugee),
                ("coast", CitizenType.Refugee), ("prison", CitizenType.Downtrodden), ("c17", CitizenType.Rebel),
                ("citadel", CitizenType.Downtrodden),
            };
            foreach (var m in mappings)
                if (map.Contains(m.tag)) return m.type;
            return CitizenType.Downtrodden;
        }

        static bool IsExcludedHead(CitizenType type, bool medic, int head) => false;

        public static int SelectHead(CitizenType type, bool medic, char gender, Citizen self = null, IEnumerable<int> inUse = null)
        {
            var counts = new int[RandomHeads.Length];
            if (inUse != null)
            {
                foreach (int h in inUse)
                    if (h >= 0 && h < counts.Length) counts[h]++;
            }
            else
                foreach (var c in citizens)
                    if (c && c != self && !c.IsDead && c.HeadIndex >= 0 && c.HeadIndex < counts.Length) counts[c.HeadIndex]++;
            var candidates = new List<int>();
            int smallest = int.MaxValue;
            for (int i = 0; i < RandomHeads.Length; i++)
            {
                if (gender != '\0' && RandomHeads[i][0] != gender) continue;
                if (IsExcludedHead(type, medic, i)) continue;
                if (counts[i] < smallest)
                {
                    smallest = counts[i];
                    candidates.Clear();
                }
                if (counts[i] == smallest) candidates.Add(i);
            }
            return candidates.Count > 0 ? candidates[Random.Range(0, candidates.Count)] : 0;
        }

        protected override string AppearanceToken =>
            string.Format(CultureInfo.InvariantCulture, "app-{0}-{1}-{2}-{3}-{4}", (int)Type, HeadIndex,
                (Medic ? 1 : 0) | (AmmoResupplier ? 2 : 0) | (Bloody ? 4 : 0), (int)(weapon?.Kind ?? WeaponKind.None), (int)Expression);

        protected override void ApplyAppearanceToken(string token)
        {
            var p = token.Split('-');
            if (p.Length < 6 || !int.TryParse(p[1], out int type) || !int.TryParse(p[2], out int head) ||
                !int.TryParse(p[3], out int flags) || !int.TryParse(p[4], out int gun) || !int.TryParse(p[5], out int expr)) return;
            Type = (CitizenType)Mathf.Clamp(type, 0, 3);
            HeadIndex = Mathf.Clamp(head, 0, RandomHeads.Length - 1);
            Medic = (flags & 1) != 0;
            AmmoResupplier = (flags & 2) != 0;
            Bloody = (flags & 4) != 0 && Type == CitizenType.Rebel;
            StartWeapon = (WeaponKind)Mathf.Clamp(gun, 0, 4);
            if (Actor && (weapon?.Kind ?? WeaponKind.None) != StartWeapon) GiveWeapon(StartWeapon);
            Expression = (ExpressionType)Mathf.Clamp(expr, 1, 3);
            appearanceChosen = true;
        }

        protected override void OnBodyBuilt()
        {
            base.OnBodyBuilt();
            if (StartWeapon != WeaponKind.None) GiveWeapon(StartWeapon);
            grenades = StartGrenades;
            Actor.SelectRandomExpression = SelectRandomExpressionForState;
            Actor.IdleExpression = "scenes/Expressions/CitizenIdle.vcd";
            Actor.AlertExpression = "scenes/Expressions/CitizenAlert_loop.vcd";
            Actor.CombatExpression = "scenes/Expressions/CitizenCombat_loop.vcd";
            Actor.PlayExpression(ExpressionForState(State));
        }

        string SelectRandomExpressionForState()
        {
            int state = State switch { NpcState.Idle => 0, NpcState.Alert => 1, NpcState.Combat => 2, _ => -1 };
            if (state < 0 || Expression == ExpressionType.Unassigned) return null;
            return Expressions[(int)Expression][state];
        }

        protected override string ExpressionForState(NpcState state) => state switch
        {
            NpcState.Idle => Actor?.IdleExpression,
            NpcState.Alert => Actor?.AlertExpression,
            NpcState.Combat => Actor?.CombatExpression,
            _ => null,
        };

        bool CanHeal() => (Medic || AmmoResupplier) && (!Medic || HasWeapon) && State != NpcState.Script;

        float PlayerHealth => GTHealth.Instance ? GTHealth.Instance.currentHealth : 0;
        float PlayerMaxHealth => GTHealth.Instance ? GTHealth.Instance.maxHealth : 100;

        bool ShouldHealTarget(Transform target, bool activeUse)
        {
            if (!target || expresser != null && expresser.IsSpeaking) return false;
            bool player = target == GlobalGorillaTransform;
            if (!player && (!target.TryGetComponent<GPlayerAlly>(out var ally) || ally.IsDead || ally.Provoked || Hostile(target)))
                return false;
            if (player && provoked) return false;
            float now = Time.time;
            if (Medic && (activeUse || !commandGoal.HasValue || Vector3.Distance(target.position, transform.position) < HealTargetRange * HU))
            {
                float health = player ? PlayerHealth : target.GetComponent<GPlayerAlly>().Health;
                float max = player ? PlayerMaxHealth : target.GetComponent<GPlayerAlly>().MaxHealth;
                if (health > 0)
                {
                    if (activeUse)
                    {
                        float amount = HealPlayer * (1 - (playerHealTime - now) / HealPlayerDelay);
                        amount = Mathf.Min(amount, max - health);
                        if (amount < HealPlayerMinForced) return false;
                        return max > health;
                    }
                    bool ready = player ? playerHealTime <= now : allyHealTime <= now;
                    if (ready)
                    {
                        float required = player ? max - HealPlayer : max * HealPlayerMinPct;
                        if (health <= required) return true;
                    }
                }
            }
            return AmmoResupplier && player && playerGiveAmmoTime <= now;
        }

        void Heal()
        {
            var target = healTarget;
            if (!CanHeal() || !target || Vector3.Distance(target.position, transform.position) > HealTargetRange * 2 * HU) return;
            float now = Time.time;
            timeNextHealStare = now + StareHealTime;
            bool player = target == GlobalGorillaTransform;
            if (Medic)
            {
                float full, recharge, maximum;
                if (player) { full = playerHealTime; recharge = HealPlayerDelay; maximum = HealPlayer; playerHealTime = now + recharge; }
                else { full = allyHealTime; recharge = HealAllyDelay; maximum = HealAlly; allyHealTime = now + recharge; }
                float amount = maximum * (1 - (full - now) / recharge);
                amount = amount > maximum ? maximum : Mathf.Round(amount);
                if (amount > 0)
                {
                    if (player && GTHealth.Instance)
                    {
                        GTHealth.Instance.Heal(amount);
                        var touch = GSounds.Get("smallmedkit1");
                        if (touch) AudioSource.PlayClipAtPoint(touch, target.position);
                    }
                    else if (target.TryGetComponent<GNPC>(out var npc)) npc.Heal(amount);
                }
            }
            if (AmmoResupplier && player)
            {
                playerGiveAmmoTime = now + GiveAmmoDelay;
                foreach (var c in citizens)
                    if (c && c != this && c.HasWeapon && (c.transform.position - transform.position).sqrMagnitude < 9)
                        c.weapon.Clip = c.weapon.MaxClip;
            }
            healTarget = null;
        }

        Transform PickHealTarget(float now)
        {
            if (!CanHeal()) return null;
            var player = GlobalGorillaTransform;
            if (player && ShouldHealTarget(player, false) && Vector3.Distance(player.position, transform.position) < HealMoveRange * HU &&
                CanSee(player))
                return player;
            if (!Medic || allyHealTime > now) return null;
            Transform best = null;
            float worst = float.MaxValue;
            foreach (var c in citizens)
            {
                if (!c || c == this || c.IsDead || c.Provoked) continue;
                bool squadmate = currentSquad != null && c.currentSquad == currentSquad;
                float d = Vector3.Distance(c.transform.position, transform.position);
                if (!squadmate && d > HealMoveRange * HU) continue;
                float frac = c.Health / Mathf.Max(1, c.MaxHealth);
                if (frac < worst && ShouldHealTarget(c.transform, false)) { worst = frac; best = c.transform; }
            }
            return best;
        }

        void UpdatePlayerStare(float now)
        {
            if (!CanHeal()) return;
            var player = GlobalGorillaTransform;
            if (!player) { timePlayerStare = float.MaxValue; return; }
            float dist = Flat(player.position - transform.position).magnitude;
            bool damaged = PlayerMaxHealth - PlayerHealth > 0;
            if (damaged && dist <= PlayerStareDist * HU && PlayerFacing(player, .7f) && CanSee(player))
            {
                if (timePlayerStare == float.MaxValue) timePlayerStare = now;
                if (now - timePlayerStare >= PlayerStareTime && now > timeNextHealStare && !healTarget)
                {
                    if (ShouldHealTarget(player, true)) healTarget = player;
                    else timeNextHealStare = now + StareHealTime * .5f;
                }
            }
            else timePlayerStare = float.MaxValue;
        }

        protected override bool SelectCompanionSchedule(float now)
        {
            UpdatePlayerStare(now);
            if (enemy && now - lastContact < 2) return false;
            if (!healTarget) healTarget = PickHealTarget(now);
            if (!healTarget) return false;
            float dist = Flat(healTarget.position - transform.position).magnitude;
            if (dist > HealTargetRange * .8f * HU)
            {
                if (dist > HealMoveRange * 1.5f * HU || now >= nextPath && !MoveTo(healTarget.position, RunActivity, HealTargetRange * .5f * HU) && !EnRoute)
                {
                    healTarget = null;
                    return false;
                }
                nextPath = now + .3f;
                return true;
            }
            StopMoving();
            FaceTowards(healTarget.position);
            bool player = healTarget == GlobalGorillaTransform;
            SpeakIfAllowed(Medic && (!player || PlayerHealth < PlayerMaxHealth) ? Concepts.Heal : Concepts.GiveAmmo, null, true, healTarget);
            if (!PlayActivityOnce("ACT_CIT_HEAL")) Heal();
            PublishActivity("ACT_CIT_HEAL");
            return true;
        }

        void PublishActivity(string activity)
        {
            if (!IsNetworkReplica) PhysNetwork.PhysNetworking.PublishNpcVoice(this, "act-" + activity, 0);
        }

        protected internal override void OnPossessed()
        {
            base.OnPossessed();
            healTarget = null;
            timePlayerStare = float.MaxValue;
        }

        // medics patch up whoever you point at.
        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (!PlayingOnce && Medic && CanHeal() && Time.time >= allyHealTime && PossessionAimVictim(aim, HealTargetRange * HU) is { } patient &&
                patient.TryGetComponent<GPlayerAlly>(out var ally) && !ally.IsDead && !ally.Provoked && ally.Health < ally.MaxHealth)
            {
                healTarget = patient;
                SpeakIfAllowed(Concepts.Heal, null, true, patient);
                if (!PlayActivityOnce("ACT_CIT_HEAL")) Heal();
                PublishActivity("ACT_CIT_HEAL");
                return true;
            }
            return base.UsePossessedSecondary(aim);
        }

        protected override void HandleAnimEvent(StudioAnimLibrary.Event e)
        {
            if (string.Equals(e.name, "AE_CITIZEN_HEAL", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(e.options, "AE_CITIZEN_HEAL", StringComparison.OrdinalIgnoreCase))
            {
                if (!IsNetworkReplica) Heal();
                return;
            }
            base.HandleAnimEvent(e);
        }

        protected override void PlayFootstep(int side, bool run)
        {
            var bank = Choreo.ChoreoAssets.Bank;
            string name = "NPC_Citizen." + (run ? "Run" : "") + "Footstep" + (side == 0 ? "Left" : "Right");
            if (bank != null && bank.Resolve(name, Female, out var clip, out _) && clip)
                AudioSource.PlayClipAtPoint(clip, transform.position, run ? .55f : .4f);
        }

        public override void HandleFindSquad()
        {
            var suit = HEVSuit.Instance;
            var player = GlobalGorillaTransform;
            if (isDead || provoked || suit == null || player == null) return;
            var squad = suit.currentSquad;
            if (squad == null || squad.Leader == null)
                suit.currentSquad = squad = Squad.CreateSquad(Squad.SquadType.HostedByPlayer, new Squad.Member(player, suit));
            if (squad.Leader.Player != suit) return;
            squad.Leader.Transform = player;
            squad.MaxMembers = MaxPlayerSquad;
            if (currentSquad == squad) return;

            if (squad.NumMembers >= MaxPlayerSquad) return;
            LeaveSquad();
            JoinSquad(squad);
            FixupPlayerSquad();
        }

        void FixupPlayerSquad()
        {
            var squad = currentSquad;
            if (squad == null) return;
            while (squad.NumMembers > MaxPlayerSquad)
            {
                var extra = squad.SquadMembers.FindLast(m => m.NPC && m.NPC != this);
                if (extra == null) break;
                var npc = extra.NPC;
                squad.RemoveMember(npc);
                if (npc) npc.LeaveSquad();
            }
            commandGoal = null;
            holdingPosition = false;
            foreach (var m in squad.SquadMembers)
            {
                if (m.NPC is Citizen leader && leader != this)
                {
                    if (leader.commandGoal.HasValue)
                    {
                        commandGoal = leader.commandGoal;
                        holdingPosition = false;
                    }
                    break;
                }
            }
        }

        void SpeakCommandResponse(string concept, Dictionary<string, string> modifiers = null)
        {
            modifiers ??= new Dictionary<string, string>();
            modifiers["numselected"] = (currentSquad?.NumMembers ?? 1).ToString(CultureInfo.InvariantCulture);
            var player = GlobalGorillaTransform;
            bool radio = player && (player.position - transform.position).sqrMagnitude > 384 * HU * 384 * HU;
            modifiers["useradio"] = radio ? "1" : "0";
            SpeakIfAllowed(concept, modifiers, true, player);
        }

        public virtual void CommanderUse()
        {
            if (isDead || provoked) { if (provoked) SpeakIfAllowed(Concepts.DenyCommand, null, true); return; }
            if (!InPlayerSquad)
            {
                var existing = HEVSuit.Instance != null ? HEVSuit.Instance.currentSquad : null;
                if (existing != null && existing.Type == Squad.SquadType.HostedByPlayer && existing.NumMembers >= MaxPlayerSquad)
                {
                    SpeakCommandResponse(Concepts.DenyCommand);
                    return;
                }
                HandleFindSquad();
                if (!InPlayerSquad) return;
                SpeakCommandResponse(commandGoal.HasValue ? Concepts.Commanded : Concepts.StartFollow);
            }
            else if (commandGoal.HasValue)
            {
                commandGoal = null;
                holdingPosition = false;
                SpeakCommandResponse(Concepts.StartFollow);
            }
            else
            {
                SpeakCommandResponse(Concepts.StopFollow);
                LeaveSquad();
            }
        }

        void MoveOrder(Vector3 dest)
        {
            var player = GlobalGorillaTransform;
            if (!player || currentSquad == null) return;
            Citizen closest = null;
            float best = float.MaxValue;
            foreach (var m in currentSquad.SquadMembers)
            {
                if (m.NPC is not Citizen c || c.IsDead) continue;
                float d = (player.position - c.transform.position).sqrMagnitude;
                if (d < best) { best = d; closest = c; }
            }
            int slot = SlotIndex();
            Vector3 offset = Quaternion.Euler(0, slot * 90f, 0) * Vector3.forward * 48 * HU;
            commandGoal = dest + offset;
            holdingPosition = false;
            nextPath = 0;
            if (closest == this)
            {
                var mods = new Dictionary<string, string>
                {
                    ["commandpoint_dist_to_player"] = ((dest - player.position).magnitude / HU).ToString("0", CultureInfo.InvariantCulture),
                    ["commandpoint_dist_to_npc"] = ((dest - transform.position).magnitude / HU).ToString("0", CultureInfo.InvariantCulture),
                };
                SpeakCommandResponse(Concepts.Commanded, mods);
            }
        }

        public override void FollowCommand(string action, string[] param)
        {
            switch (action)
            {
                case "follow":
                    CommanderUse();
                    break;
                case "stay":
                    if (!InPlayerSquad) return;
                    commandGoal = transform.position;
                    holdingPosition = true;
                    SpeakCommandResponse(Concepts.Commanded);
                    break;
                case "goto":
                    if (!InPlayerSquad || param == null || param.Length < 3 ||
                        !float.TryParse(param[0], out float x) || !float.TryParse(param[1], out float y) || !float.TryParse(param[2], out float z))
                        return;
                    var dest = new Vector3(x, y, z);
                    if (float.IsNaN(dest.sqrMagnitude) || float.IsInfinity(dest.sqrMagnitude)) return;
                    MoveOrder(dest);
                    break;
            }
        }

        void FindNpcSquad()
        {
            if (currentSquad != null || provoked || Type != CitizenType.Rebel) return;
            foreach (var c in citizens)
            {
                if (!c || c == this || c.IsDead || c.Type != Type || c.InPlayerSquad) continue;
                if ((c.transform.position - transform.position).sqrMagnitude > 10 * 10) continue;
                if (c.currentSquad != null && c.currentSquad.Type == Squad.SquadType.HostedByNPC && !c.currentSquad.IsFull)
                {
                    JoinSquad(c.currentSquad);
                    return;
                }
                if (c.currentSquad == null)
                {
                    var squad = new Squad(Squad.SquadType.HostedByNPC, new Squad.Member(Squad.Member.MemberType.Leader, c.transform, c));
                    Squad.AllSquads.Add(squad);
                    squad.MaxMembers = 6;
                    JoinSquad(squad);
                    return;
                }
            }
        }

        float nextSquadSearch;

        protected override void Think()
        {
            float now = Time.time;
            if (now >= nextSquadSearch)
            {
                nextSquadSearch = now + 2;
                FindNpcSquad();
                ShareSquadEnemy();
            }
            base.Think();
        }

        void ShareSquadEnemy()
        {
            if (enemy || currentSquad == null) return;
            foreach (var m in currentSquad.SquadMembers)
                if (m.NPC is GPlayerAlly ally && ally != this && ally.Enemy && Hostile(ally.Enemy))
                {
                    enemy = ally.Enemy;
                    lastSeen = enemy.position;
                    lastContact = Time.time - .5f;
                    return;
                }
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
                hit.collider.GetComponentInParent<Citizen>()?.CommanderUse();
        }

        protected virtual bool PlayCitizenDeathLine => true;

        protected override void OnDie()
        {
            base.OnDie();
            LeaveSquad();
            DropWeapon();
            var body = BecomeRagdoll();
            var bank = Choreo.ChoreoAssets.Bank;
            if (PlayCitizenDeathLine && body && bank != null && bank.Resolve("NPC_Citizen.Die", Female, out var clip, out _) && clip)
            {
                var source = body.AddEmitter();
                source.spatialBlend = 1;
                source.maxDistance = 22;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.PlayOneShot(clip);
            }
            Destroy(gameObject, .05f);
        }
    }
}
