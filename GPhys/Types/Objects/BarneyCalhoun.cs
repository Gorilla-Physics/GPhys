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
    public sealed class BarneyCalhoun : GPlayerCompanion
    {
        const float BarneyHealth = 80;

        static readonly string[] WalkLeft = { "barney_tile1", "barney_tile2" };
        static readonly string[] WalkRight = { "barney_tile3", "barney_tile4" };
        static readonly string[] RunLeft = { "barney_gear1", "barney_gear3", "barney_gear5" };
        static readonly string[] RunRight = { "barney_gear2", "barney_gear4", "barney_gear6" };
        static readonly string[] DieSounds = { "barney_ohshit03", "barney_pain03", "barney_pain10" };

        static readonly string[] Greetings = { "ep_01.ba_greeting01", "ep_01.ba_greeting02" };
        static readonly string[] IdleChatter = { "npc_barney.ba_oldtimes", "ep_01.ba_doingok" };
        static readonly string[] Questions = { "ep_01.ba_areyousure", "ep_01.ba_doingok" };
        static readonly string[] Answers = { "ep_01.ba_ifyousayso", "npc_barney.ba_ohyeah" };
        static readonly string[] FollowLines = { "npc_barney.ba_imwithyou", "npc_barney.ba_letsgo", "npc_barney.ba_letsdoit" };
        static readonly string[] WaitLines = { "ep_01.ba_ifyousayso", "ep_01.ba_laterseeyou" };
        static readonly string[] RefusalLines = { "npc_barney.ba_no01", "ep_01.ba_areyoucrazy" };
        static readonly string[] MadLines = { "npc_barney.ba_damnit", "npc_barney.ba_getoutofway" };
        static readonly string[] InjuryLines = { "ep_01.ba_doingok" };
        static readonly string[] CombatLines = { "npc_barney.ba_bringiton", "npc_barney.ba_openfiregord", "npc_barney.ba_heretheycome01", "npc_barney.ba_heretheycome02", "npc_barney.ba_soldiers", "npc_barney.ba_letsdoit" };
        static readonly string[] DangerLines = { "npc_barney.ba_getaway", "npc_barney.ba_damnit", "npc_barney.ba_lookout", "npc_barney.ba_getdown", "npc_barney.ba_duck" };
        static readonly string[] EnemyDeadLines = { "npc_barney.ba_gotone", "npc_barney.ba_downyougo", "npc_barney.ba_losttouch", "npc_barney.ba_ohyeah", "npc_barney.ba_laugh01" };
        static readonly string[] WoundLines = { "npc_barney.ba_wounded01", "npc_barney.ba_wounded02", "npc_barney.ba_wounded03" };
        static readonly string[] MortalLines = { "npc_barney.ba_no01", "npc_barney.ba_no02", "npc_barney.ba_damnit" };
        static readonly string[] CoverLines = { "npc_barney.ba_covermegord", "npc_barney.ba_oldtimes" };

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
            { Concepts.PlayerHurt3, InjuryLines }, { Concepts.Heal, InjuryLines }, { "TLK_SMELL", IdleChatter },
            { Concepts.Attacking, CombatLines }, { Concepts.StartCombat, CombatLines }, { Concepts.SeeCombine, CombatLines },
            { Concepts.Mobbed, CombatLines }, { Concepts.ManyEnemies, CombatLines }, { Concepts.GiveAmmo, Answers },
            { Concepts.NewWeapon, Answers }, { Concepts.PlayerKilledNpc, MadLines }, { Concepts.AllyKilled, MortalLines },
            { Concepts.Danger, DangerLines }, { Concepts.WatchOut, DangerLines }, { Concepts.EnemyBurning, DangerLines },
            { Concepts.EnemyDead, EnemyDeadLines }, { Concepts.Wound, WoundLines }, { Concepts.Mortal, MortalLines },
            { Concepts.HideAndReload, CoverLines }, { Concepts.PlayerReload, CoverLines }, { Concepts.PlayerDead, MortalLines },
        };

        static int useFrame = -1;
        static bool useHeld;
        AudioSource footstepSource;

        public override string ClassName => "npc_barney";
        public override string FaceName => "BarneyFace";
        public override string LibraryName => "BarneyAnims";

        protected override void InitializeGNPC()
        {
            maxHealth = BarneyHealth;
            isDangerous = false;
            base.InitializeGNPC();
            currentHealth = maxHealth;
        }

        protected override void OnBodyBuilt()
        {
            base.OnBodyBuilt();
            GiveWeapon(WeaponKind.Ar2);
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
                name = "Barney", target = transform, lip = Actor.Lip, animationDriver = Actor.Driver, boneDriver = Actor.Driver,
            };
            actor.Bind();
            speaker.Bind();
            Actor.Bindings.actors = new[] { actor, speaker };

            Actor.IdleExpression = "scenes/Expressions/BarneyIdle.vcd";
            Actor.AlertExpression = "scenes/Expressions/BarneyAlert.vcd";
            Actor.CombatExpression = "scenes/Expressions/BarneyCombat.vcd";
            Actor.PlayExpression(ExpressionForState(State));
        }

        protected override string ExpressionForState(NpcState state) => state switch
        {
            NpcState.Idle => Actor?.IdleExpression,
            NpcState.Alert => Actor?.AlertExpression,
            NpcState.Combat => Actor?.CombatExpression,
            _ => null,
        };

        protected override void PlayFootstep(int side, bool run)
        {
            var names = run ? (side == 0 ? RunLeft : RunRight) : (side == 0 ? WalkLeft : WalkRight);
            var clip = GSounds.Get(names[Random.Range(0, names.Length)]);
            if (!clip || !footstepSource) return;
            footstepSource.pitch = Random.Range(.95f, 1.05f);
            footstepSource.PlayOneShot(clip, run ? .75f : 1f);
        }

        protected override Response FallbackResponse(string concept, IDictionary<string, string> modifiers)
        {
            if (!FallbackLines.TryGetValue(concept, out var lines) || lines == null || lines.Length == 0) return null;
            return new Response { Type = ResponseType.Speak, Value = lines[Random.Range(0, lines.Length)], Rule = "BarneyFallback" };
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
                hit.collider.GetComponentInParent<BarneyCalhoun>()?.CommanderUse();
        }

        protected override void OnDie()
        {
            base.OnDie();
            LeaveSquad();
            DropWeapon();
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
