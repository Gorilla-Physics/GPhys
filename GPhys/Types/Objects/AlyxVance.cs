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
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public sealed class AlyxVance : GPlayerCompanion
    {
        // npc_alyx_episodic.cpp:1553-1585 checks light before ordinary sight.
        public override bool CanSee(Transform target) =>
            Maps.Source.SourceDarknessSight.Visible?.Invoke(this, target) != false && base.CanSee(target);

        const float AlyxHealth = 80;

        static readonly string[] WalkLeft = { "alyx_tile1", "alyx_tile2" };
        static readonly string[] WalkRight = { "alyx_tile3", "alyx_tile4" };
        static readonly string[] DieSounds = { "alyx_no01", "alyx_no02", "alyx_no03", "alyx_uggh02", "alyx_gordon_dist01", "alyx_ohgod01" };
        const string LineRoot = "assets/bundledassets/gphys/npcs/alyxvance/audio/";

        static readonly string[] Greetings = { "npc_alyx.excuseme01", "npc_alyx.excuseme02", "npc_alyx.excuseme03", "npc_alyx.gordon_dist01" };
        static readonly string[] IdleChatter = { "npc_alyx.youreload01", "npc_alyx.youreload02", "npc_alyx.excuseme01", "npc_alyx.excuseme02", "npc_alyx.lookout01", "npc_alyx.lookout03" };
        static readonly string[] Questions = { "npc_alyx.excuseme01", "npc_alyx.excuseme02", "npc_alyx.watchout01", "npc_alyx.watchout02" };
        static readonly string[] Answers = { "npc_alyx.youreload01", "npc_alyx.youreload02", "npc_alyx.gordon_dist01" };
        static readonly string[] FollowLines = { "npc_alyx.getback01", "npc_alyx.getback02", "npc_alyx.coverme01", "npc_alyx.coverme02", "npc_alyx.gordon_dist01" };
        static readonly string[] WaitLines = { "npc_alyx.youreload01", "npc_alyx.youreload02", "npc_alyx.coverme03" };
        static readonly string[] RefusalLines = { "npc_alyx.no01", "npc_alyx.no02", "npc_alyx.no03" };
        static readonly string[] MadLines = { "npc_alyx.no01", "npc_alyx.no02", "npc_alyx.brutal02" };
        static readonly string[] InjuryLines = { "npc_alyx.gasp02", "npc_alyx.gasp03", "npc_alyx.ohno_startle01", "npc_alyx.ohno_startle03", "npc_alyx.hurt04", "npc_alyx.hurt05" };
        static readonly string[] SmellLines = { "npc_alyx.gasp02", "npc_alyx.uggh01", "npc_alyx.uggh02", "npc_alyx.ohno_startle01" };
        static readonly string[] CombatLines = { "npc_alyx.brutal02", "npc_alyx.coverme01", "npc_alyx.coverme02", "npc_alyx.watchout01", "npc_alyx.watchout02", "npc_alyx.lookout01" };
        static readonly string[] DangerLines = { "npc_alyx.watchout01", "npc_alyx.watchout02", "npc_alyx.lookout01", "npc_alyx.lookout03", "npc_alyx.getback01", "npc_alyx.getback02" };
        static readonly string[] EnemyDeadLines = { "npc_alyx.brutal02", "npc_alyx.youreload01", "npc_alyx.youreload02" };
        static readonly string[] WoundLines = { "npc_alyx.hurt04", "npc_alyx.hurt05", "npc_alyx.hurt06", "npc_alyx.hurt08", "npc_alyx.uggh01", "npc_alyx.uggh02", "npc_alyx.gasp02", "npc_alyx.gasp03" };
        static readonly string[] MortalLines = { "npc_alyx.ohno_startle01", "npc_alyx.ohno_startle03", "npc_alyx.gasp02", "npc_alyx.gasp03", "npc_alyx.uggh01", "npc_alyx.uggh02", "npc_alyx.no01", "npc_alyx.no02", "npc_alyx.no03" };
        static readonly string[] CoverLines = { "npc_alyx.coverme01", "npc_alyx.coverme02", "npc_alyx.coverme03", "npc_alyx.youreload01", "npc_alyx.youreload02" };
        static readonly string[] PlayerDeadLines = { "npc_alyx.ohno_startle01", "npc_alyx.ohno_startle03", "npc_alyx.gasp02", "npc_alyx.gasp03", "npc_alyx.no01", "npc_alyx.no02", "npc_alyx.no03" };

        static readonly Dictionary<string, string[]> FallbackLines = new(StringComparer.OrdinalIgnoreCase)
        {
            { Concepts.Hello, Greetings }, { Concepts.HelloNpc, Greetings }, { Concepts.FoundPlayer, Greetings }, { "TLK_PHELLO", Greetings },
            { Concepts.Idle, IdleChatter }, { Concepts.Stare, IdleChatter }, { Concepts.Look, IdleChatter }, { "TLK_PIDLE", IdleChatter },
            { Concepts.Question, Questions }, { "TLK_PQUESTION", Questions },
            { Concepts.Answer, Answers }, { Concepts.AnswerHello, Answers }, { Concepts.Selected, Answers }, { Concepts.Commanded, Answers },
            { Concepts.Use, FollowLines }, { Concepts.StartFollow, FollowLines }, { Concepts.JoinPlayer, FollowLines },
            { "TLK_LEAD_START", FollowLines }, { "TLK_LEAD_COMINGBACK", FollowLines }, { "TLK_LEAD_CATCHUP", FollowLines },
            { Concepts.StopFollow, WaitLines }, { Concepts.Stop, WaitLines }, { "TLK_LEAD_ARRIVAL", Answers }, { "TLK_LEAD_SUCCESS", Answers },
            { "TLK_LEAD_FAILURE", RefusalLines }, { "TLK_LEAD_RETRIEVE", Answers },
            { Concepts.DenyCommand, RefusalLines }, { Concepts.CommandFailed, RefusalLines }, { Concepts.NoShoot, RefusalLines },
            { Concepts.PlayerPush, MadLines }, { Concepts.Betrayed, MadLines }, { Concepts.PlayerPhysAttack, MadLines },
            { Concepts.PlayerHurt, InjuryLines }, { Concepts.PlayerHurt1, InjuryLines }, { Concepts.PlayerHurt2, InjuryLines },
            { Concepts.PlayerHurt3, InjuryLines }, { Concepts.Heal, InjuryLines }, { "TLK_SMELL", SmellLines },
            { Concepts.Attacking, CombatLines }, { Concepts.StartCombat, CombatLines }, { Concepts.SeeCombine, CombatLines },
            { Concepts.Mobbed, CombatLines }, { Concepts.ManyEnemies, CombatLines }, { Concepts.GiveAmmo, Answers },
            { Concepts.NewWeapon, Answers }, { Concepts.PlayerKilledNpc, MadLines }, { Concepts.AllyKilled, MortalLines },
            { Concepts.Danger, DangerLines }, { Concepts.WatchOut, DangerLines }, { Concepts.EnemyBurning, DangerLines },
            { Concepts.EnemyDead, EnemyDeadLines }, { Concepts.Wound, WoundLines }, { Concepts.Mortal, MortalLines },
            { Concepts.HideAndReload, CoverLines }, { Concepts.PlayerReload, CoverLines }, { Concepts.PlayerDead, PlayerDeadLines },
        };

        static int useFrame = -1;
        static bool useHeld;
        AudioSource footstepSource;
        GameObject empTool;
        bool shouldHaveEmp = true;
        StudioAnimator empAnimator;
        string empAttachment = "Emp_Holster";
        bool spokePlayerDead;

        public override string ClassName => "npc_alyx";
        public override string FaceName => "AlyxFace";
        public override string LibraryName => "AlyxAnims";

        protected override void InitializeGNPC()
        {
            maxHealth = AlyxHealth;
            isDangerous = false;
            base.InitializeGNPC();
            currentHealth = maxHealth;
        }

        protected override void OnBodyBuilt()
        {
            base.OnBodyBuilt();
            GiveWeapon(WeaponKind.AlyxGun);
            footstepSource = gameObject.AddEmitter();
            footstepSource.spatialBlend = 1;
            footstepSource.rolloffMode = AudioRolloffMode.Linear;
            footstepSource.maxDistance = 22;
            footstepSource.playOnAwake = false;

            var actor = new ActorBinding
            {
                name = "Actor1", target = transform, lip = Actor.Lip, animationDriver = Actor.Driver, boneDriver = Actor.Driver,
            };
            var speaker = new ActorBinding
            {
                name = "Alyx", target = transform, lip = Actor.Lip, animationDriver = Actor.Driver, boneDriver = Actor.Driver,
            };
            var speakerClass = new ActorBinding
            {
                name = "npc_alyx", target = transform, lip = Actor.Lip, animationDriver = Actor.Driver, boneDriver = Actor.Driver,
            };
            actor.Bind();
            speaker.Bind();
            speakerClass.Bind();
            Actor.Bindings.actors = new[] { actor, speaker, speakerClass };

            Actor.FallbackSound = ResolveLine;
            Actor.IdleExpression = "scenes/Expressions/CitizenIdle.vcd";
            Actor.AlertExpression = "scenes/Expressions/CitizenAlert_loop.vcd";
            Actor.CombatExpression = "scenes/Expressions/CitizenCombat_loop.vcd";
            Actor.PlayExpression(ExpressionForState(State));
            CreateEmpTool();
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
                string idle = base.IdleActivity;
                if (idle == "ACT_IDLE" && (State == NpcState.Combat || State == NpcState.Alert) &&
                    (Time.time - lastShotEvent < 3f || lastEnemyTime > 0 && Time.time - lastEnemyTime < 8f))
                    return "ACT_IDLE_ANGRY";
                return idle;
            }
        }

        protected override void Think()
        {
            base.Think();
            if (isDead || !Actor) return;
            var health = GTHealth.Instance;
            bool dead = health != null && health.currentHealth <= 0f;
            if (!dead) { spokePlayerDead = false; return; }
            if (!spokePlayerDead && IsAllowedToSpeak(Concepts.PlayerDead) && SpeakIfAllowed(Concepts.PlayerDead))
                spokePlayerDead = true;
        }

        const float InteractSearch = 1f, InteractRange = 360f * HU, InteractReach = 80f * HU, InteractEnemyRange = 240f * HU;
        internal bool InteractionAllowed = true;
        internal event Action<GPhys.Abstracts.GNPC> Interacted;
        RollerMine hackTarget;
        float nextInteractSearch, interactWait;
        bool zapping;
        bool EmpHolstered => empAttachment.Equals("Emp_Holster", StringComparison.OrdinalIgnoreCase);

        // IsValidInteractTarget. rollermines are the only thing in the game that lets her do this.
        bool CanHack(RollerMine mine) => mine && !mine.IsDead && !mine.m_bHackedByAlyx && mine.m_bHeld &&
            (mine.WorldSpaceCenter() - transform.position).sqrMagnitude <= InteractRange * InteractRange;

        // hold a rollermine up to her and she'll zap it over to our side.
        protected override bool SelectCompanionSchedule(float now)
        {
            if (zapping)
            {
                zapping = false;
                if (CanHack(hackTarget)) FinishHack();
                hackTarget = null;
            }
            var player = GlobalGorillaTransform;
            bool sees = player && CanSee(player);
            if (!CanHack(hackTarget))
            {
                hackTarget = null;
                if (now >= nextInteractSearch)
                {
                    nextInteractSearch = now + InteractSearch;
                    if (sees && empTool)
                        foreach (var npc in GPhys.Abstracts.GNPC.TargetableNPCs)
                            if (npc is RollerMine mine && CanHack(mine)) { hackTarget = mine; break; }
                }
            }
            bool allowed = InteractionAllowed && !SourceMapBlocksThinking &&
                (!enemy || (enemy.position - transform.position).sqrMagnitude > InteractEnemyRange * InteractEnemyRange);
            if (!hackTarget)
            {
                if (EmpHolstered || !empTool) return false;
                if (PlayActivityOnce("ACT_ALYX_HOLSTER_TOOL")) return true;
                AttachEmpTool("Emp_Holster");
                return false;
            }
            if (!allowed || !sees) return false;
            StopMoving();
            FaceTowards(player.position);
            if (EmpHolstered)
            {
                if (PlayActivityOnce("ACT_ALYX_DRAW_TOOL")) return true;
                AttachEmpTool("emp");
            }
            if ((WorldSpaceCenter() - hackTarget.WorldSpaceCenter()).sqrMagnitude <= InteractReach * InteractReach)
            {
                EmpZap(hackTarget.WorldSpaceCenter());
                var mine = hackTarget;
                mine.Hack();
                Interacted?.Invoke(mine);
                zapping = PlayActivityOnce("ACT_ALYX_ZAP_TOOL");
                if (!zapping) FinishHack();
                return true;
            }
            if (now >= interactWait)
            {
                interactWait = now + 2f;
                SpeakIfAllowed("TLK_ALYX_REQUEST_ITEM");
            }
            SetActivity("ACT_ALYX_IDLE_TOOL");
            return true;
        }

        void FinishHack()
        {
            if (hackTarget)
                for (int i = 0; i < 3; i++) CombineTurrets.DoSpark(hackTarget.WorldSpaceCenter(), Random.onUnitSphere);
            SpeakIfAllowed("TLK_ALYX_INTERACTION_DONE");
            hackTarget = null;
        }

        // she only does this to mines you hold up for her. nobody's holding anything now, so reach is enough.
        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (!PlayingOnce && empTool && PossessionAimTarget(aim, InteractReach * 1.5f) is RollerMine mine && !mine.IsDead && !mine.m_bHackedByAlyx)
            {
                AttachEmpTool("emp");
                EmpZap(mine.WorldSpaceCenter());
                mine.Hack();
                Interacted?.Invoke(mine);
                PlayActivityOnce("ACT_ALYX_ZAP_TOOL");
                return true;
            }
            return base.UsePossessedSecondary(aim);
        }

        protected override void PossessedTick(float now)
        {
            base.PossessedTick(now);
            if (empTool && !EmpHolstered && !PlayingOnce && !PlayActivityOnce("ACT_ALYX_HOLSTER_TOOL")) AttachEmpTool("Emp_Holster");
        }

        protected internal override void OnPossessed()
        {
            base.OnPossessed();
            hackTarget = null;
            zapping = false;
        }

        // EmpZapTarget. charge, zap and stop all happen within about two frames, so it's really just the bang.
        void EmpZap(Vector3 at)
        {
            CombineTurrets.DoSpark(at, Random.onUnitSphere);
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.GaussExplosion(at + (EyePosition() - at).normalized * (4f * HU), Random.onUnitSphere);
        }

        // InputGiveEMP. maps take her toy away and then hand it back later.
        internal void GiveEmp(bool give)
        {
            shouldHaveEmp = give;
            if (give) CreateEmpTool();
            else if (empTool) Destroy(empTool);
        }

        protected override void HandleAnimEvent(StudioAnimLibrary.Event e)
        {
            if (string.Equals(e.name, "AE_ALYX_EMPTOOL_ATTACHMENT", StringComparison.OrdinalIgnoreCase))
            {
                AttachEmpTool(string.IsNullOrEmpty(e.options) ? "Emp_Holster" : e.options);
                return;
            }
            if (string.Equals(e.name, "AE_ALYX_EMPTOOL_SEQUENCE", StringComparison.OrdinalIgnoreCase))
            {
                if (empAnimator && !string.IsNullOrEmpty(e.options)) empAnimator.SetSequence(e.options, true);
                return;
            }
            base.HandleAnimEvent(e);
        }

        void CreateEmpTool()
        {
            if (!shouldHaveEmp || empTool || !Actor || !Actor.Rig) return;
            var asset = StudioAssets.Face("alyx_prop_emptool");
            if (asset == null) return;
            var rig = asset.Build(transform);
            empTool = rig.gameObject;
            var library = StudioAssets.Library("alyx_prop_emptool_anims");
            if (library != null)
            {
                empAnimator = empTool.AddComponent<StudioAnimator>();
                empAnimator.FootIK = false;
                empAnimator.Init(library, rig);
                empAnimator.SetSequence("idle");
                empAnimator.Tick(0f);
            }
            AttachEmpTool("Emp_Holster");
        }

        void AttachEmpTool(string attachmentName)
        {
            if (!empTool) CreateEmpTool();
            if (!empTool || !Actor || !Actor.Rig) return;
            var rig = Actor.Rig;
            StudioAnimLibrary.Attachment attachment = null;
            foreach (var a in rig.Face.Attachments)
                if (string.Equals(a.name, attachmentName, StringComparison.OrdinalIgnoreCase)) { attachment = a; break; }
            if (attachment == null) return;
            empAttachment = attachmentName;
            var bone = rig.Bones[attachment.bone];
            var local = attachment.local;
            empTool.transform.SetParent(bone, false);
            empTool.transform.localPosition = local.GetColumn(3);
            empTool.transform.localRotation = Quaternion.LookRotation(local.GetColumn(2), local.GetColumn(1));
            foreach (var renderer in empTool.GetComponentsInChildren<SkinnedMeshRenderer>(true)) renderer.localBounds = renderer.sharedMesh.bounds;
            foreach (var child in empTool.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = gameObject.layer;
        }

        protected override void PlayFootstep(int side, bool run)
        {
            var names = side == 0 ? WalkLeft : WalkRight;
            var clip = GSounds.Get(names[Random.Range(0, names.Length)]);
            if (!clip || !footstepSource) return;
            footstepSource.pitch = Random.Range(1.25f, 1.35f);
            footstepSource.PlayOneShot(clip, .5f);
        }

        static (AudioClip clip, SentenceData sentence) ResolveLine(string name)
        {
            const string Prefix = "npc_alyx.";
            if (string.IsNullOrEmpty(name) || !name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return (null, null);
            string key = name.Substring(Prefix.Length).ToLowerInvariant();
            if (key.StartsWith("excuseme", StringComparison.Ordinal)) key = "al_excuse" + key.Substring("excuseme".Length);
            if (key == "vehicle_impact_hard") return (null, null);
            var plugin = Plugin.Instance;
            var clip = plugin != null ? plugin.LoadAssetFromPath<AudioClip>(LineRoot + "alyx_" + key + ".wav") : null;
            return clip ? (clip, Flap(clip.length)) : (null, null);
        }

        static SentenceData Flap(float length)
        {
            string[] vowels = { "ah", "eh", "ih", "ow", "uw", "ey", "ae", "aa", "uh" };
            string[] consonants = { "m", "w", "l", "r", "f", "s", "t", "k", "n" };
            int count = Mathf.Max(2, Mathf.RoundToInt(length / .11f));
            float step = Mathf.Max(.05f, length / count);
            var phones = new Phone[count];
            for (int i = 0; i < count; i++)
            {
                string phoneme = i % 3 == 1 ? consonants[Random.Range(0, consonants.Length)] : vowels[Random.Range(0, vowels.Length)];
                phones[i] = new Phone(PhonemeConverter.Code(phoneme), phoneme, i * step, Mathf.Min(length, (i + 1) * step - step * .08f));
            }
            return new SentenceData(phones, null, new[] { new Emphasis(0, .5f), new Emphasis(length, .5f) }, "", false, 0);
        }

        protected override Response FallbackResponse(string concept, IDictionary<string, string> modifiers)
        {
            if (!FallbackLines.TryGetValue(concept, out var lines) || lines == null || lines.Length == 0) return null;
            return new Response { Type = ResponseType.Speak, Value = lines[Random.Range(0, lines.Length)], Rule = "AlyxFallback" };
        }

        public void CommanderUse()
        {
            if (isDead || provoked) { if (provoked) SpeakIfAllowed(Concepts.DenyCommand, null, true); return; }
            SpeakIfAllowed(Concepts.Use, null, true);
            if (!InPlayerSquad)
            {
                var existing = HEVSuit.Instance != null ? HEVSuit.Instance.currentSquad : null;
                if (existing != null && existing.Type == Squad.SquadType.HostedByPlayer && existing.NumMembers >= Citizen.MaxPlayerSquad)
                {
                    SpeakIfAllowed(Concepts.DenyCommand, null, true);
                    return;
                }
                HandleFindSquad();
                if (!InPlayerSquad) return;
                SpeakIfAllowed(commandGoal.HasValue ? Concepts.Commanded : Concepts.StartFollow, null, true);
            }
            else if (commandGoal.HasValue)
            {
                commandGoal = null;
                holdingPosition = false;
                SpeakIfAllowed(Concepts.StartFollow, null, true);
            }
            else
            {
                SpeakIfAllowed(Concepts.StopFollow, null, true);
                LeaveSquad();
            }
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
            squad.MaxMembers = Citizen.MaxPlayerSquad;
            if (currentSquad == squad) return;
            if (squad.NumMembers >= Citizen.MaxPlayerSquad) return;
            LeaveSquad();
            JoinSquad(squad);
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
                    SpeakIfAllowed(Concepts.Commanded, null, true);
                    break;
                case "goto":
                    if (!InPlayerSquad || param == null || param.Length < 3 ||
                        !float.TryParse(param[0], out float x) || !float.TryParse(param[1], out float y) || !float.TryParse(param[2], out float z))
                        return;
                    var dest = new Vector3(x, y, z);
                    if (float.IsNaN(dest.sqrMagnitude) || float.IsInfinity(dest.sqrMagnitude)) return;
                    commandGoal = dest;
                    holdingPosition = false;
                    nextPath = 0;
                    SpeakIfAllowed(Concepts.Commanded, null, true);
                    break;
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
                hit.collider.GetComponentInParent<AlyxVance>()?.CommanderUse();
        }

        protected override void OnDie()
        {
            base.OnDie();
            LeaveSquad();
            DropWeapon();
            if (empTool) Destroy(empTool);
            var body = BecomeRagdoll();
            var clip = GSounds.Get(DieSounds[Random.Range(0, DieSounds.Length)]);
            if (body && clip)
            {
                var source = body.AddEmitter();
                source.spatialBlend = 1;
                source.maxDistance = 22;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.PlayOneShot(clip, .5f);
            }
            Destroy(gameObject, .05f);
        }
    }
}
