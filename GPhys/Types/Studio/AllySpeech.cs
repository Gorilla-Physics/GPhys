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
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Studio
{
    public enum SpeechCategory { Idle, Important, Priority }

    [Flags]
    public enum ConceptFlags { Default = 0, SpeakOnce = 1, PropagateSpoken = 2, TargetPlayer = 4, Question = 8, Answer = 16 }

    public sealed class ConceptInfo
    {
        public string Concept;
        public SpeechCategory Category;
        public float MinGlobal, MaxGlobal, MinPersonal, MaxPersonal, MinConcept, MaxConcept;
        public ConceptFlags Flags;
    }

    public static class Concepts
    {
        public const string Answer = "TLK_ANSWER", AnswerHello = "TLK_ANSWER_HELLO", Question = "TLK_QUESTION", Idle = "TLK_IDLE",
            Stare = "TLK_STARE", Look = "TLK_LOOK", Hello = "TLK_HELLO", HelloNpc = "TLK_HELLO_NPC", Use = "TLK_USE",
            StartFollow = "TLK_STARTFOLLOW", StopFollow = "TLK_STOPFOLLOW", JoinPlayer = "TLK_JOINPLAYER", Stop = "TLK_STOP",
            NoShoot = "TLK_NOSHOOT", PlayerHurt1 = "TLK_PLHURT1", PlayerHurt2 = "TLK_PLHURT2", PlayerHurt3 = "TLK_PLHURT3",
            PlayerHurt = "TLK_PLHURT", PlayerPush = "TLK_PLPUSH", PlayerReload = "TLK_PLRELOAD", Shot = "TLK_SHOT", Wound = "TLK_WOUND",
            Mortal = "TLK_MORTAL", SeeCombine = "TLK_SEE_COMBINE", EnemyDead = "TLK_ENEMY_DEAD", Selected = "TLK_SELECTED",
            Commanded = "TLK_COMMANDED", CommandFailed = "TLK_COMMAND_FAILED", DenyCommand = "TLK_DENY_COMMAND",
            Betrayed = "TLK_BETRAYED", AllyKilled = "TLK_ALLY_KILLED", Attacking = "TLK_ATTACKING", Heal = "TLK_HEAL",
            GiveAmmo = "TLK_GIVEAMMO", HelpMe = "TLK_HELP_ME", PlayerPhysAttack = "TLK_PLYR_PHYSATK", NewWeapon = "TLK_NEWWEAPON",
            StartCombat = "TLK_STARTCOMBAT", WatchOut = "TLK_WATCHOUT", Mobbed = "TLK_MOBBED", ManyEnemies = "TLK_MANY_ENEMIES",
            Danger = "TLK_DANGER", PlayerDead = "TLK_PLDEAD", HideAndReload = "TLK_HIDEANDRELOAD", FoundPlayer = "TLK_FOUNDPLAYER",
            PlayerKilledNpc = "TLK_PLAYER_KILLED_NPC", EnemyBurning = "TLK_ENEMY_BURNING", Death = "TLK_DEATH", Pain = "TLK_PAIN";
    }

    public static class AllySpeechManager
    {
        static readonly (float minGlobal, float maxGlobal, float minPersonal, float maxPersonal)[] categories =
        {
            (10, 20, 0, 0),
            (0, 0, 0, 0),
            (0, 0, 0, 0),
        };

        static readonly Dictionary<string, ConceptInfo> concepts = new(StringComparer.OrdinalIgnoreCase);
        static readonly float[] categoryTimers = new float[3];
        static readonly Dictionary<string, float> conceptTimers = new(StringComparer.OrdinalIgnoreCase);
        public static bool NoTalkDelay;

        static void C(string concept, SpeechCategory category, float minG, float maxG, float minP, float maxP, float minC, float maxC,
            ConceptFlags flags = ConceptFlags.Default) =>
            concepts[concept] = new ConceptInfo
            {
                Concept = concept, Category = category, MinGlobal = minG, MaxGlobal = maxG, MinPersonal = minP, MaxPersonal = maxP,
                MinConcept = minC, MaxConcept = maxC, Flags = flags,
            };

        static AllySpeechManager()
        {
            const SpeechCategory I = SpeechCategory.Idle, M = SpeechCategory.Important, P = SpeechCategory.Priority;
            C(Concepts.Answer, M, -1, -1, -1, -1, -1, -1, ConceptFlags.Answer);
            C(Concepts.AnswerHello, M, -1, -1, -1, -1, -1, -1, ConceptFlags.Answer);
            C(Concepts.Question, M, -1, -1, -1, -1, -1, -1, ConceptFlags.Question);
            C(Concepts.Idle, I, -1, -1, -1, -1, -1, -1, ConceptFlags.TargetPlayer);
            C(Concepts.Stare, I, -1, -1, -1, -1, 180, 0, ConceptFlags.TargetPlayer);
            C(Concepts.Look, P, -1, -1, -1, -1, -1, -1, ConceptFlags.TargetPlayer);
            C(Concepts.Hello, I, 5, 10, -1, -1, -1, -1, ConceptFlags.SpeakOnce | ConceptFlags.PropagateSpoken | ConceptFlags.TargetPlayer);
            C("TLK_PHELLO", I, -1, -1, -1, -1, -1, -1, ConceptFlags.SpeakOnce | ConceptFlags.PropagateSpoken | ConceptFlags.TargetPlayer);
            C(Concepts.HelloNpc, I, 5, 10, -1, -1, -1, -1, ConceptFlags.Question | ConceptFlags.SpeakOnce);
            C("TLK_PIDLE", I, -1, -1, -1, -1, -1, -1);
            C("TLK_PQUESTION", I, -1, -1, -1, -1, -1, -1);
            C("TLK_SMELL", I, -1, -1, -1, -1, -1, -1);
            foreach (var important in new[]
            {
                Concepts.Use, Concepts.StartFollow, Concepts.StopFollow, Concepts.JoinPlayer, Concepts.Stop, Concepts.NoShoot,
                Concepts.PlayerHurt1, Concepts.PlayerHurt2, Concepts.PlayerHurt3, Concepts.PlayerHurt, Concepts.Shot, Concepts.Wound,
                Concepts.SeeCombine, Concepts.EnemyDead, "TLK_ALYX_ENEMY_DEAD", Concepts.Selected, Concepts.Commanded,
                Concepts.CommandFailed, Concepts.DenyCommand, Concepts.Betrayed, Concepts.Attacking, Concepts.Heal, Concepts.GiveAmmo,
                Concepts.PlayerPhysAttack, Concepts.NewWeapon, Concepts.PlayerKilledNpc, Concepts.EnemyBurning,
                "TLK_LEAD_START", "TLK_LEAD_ARRIVAL", "TLK_LEAD_SUCCESS", "TLK_LEAD_FAILURE", "TLK_LEAD_COMINGBACK",
                "TLK_LEAD_CATCHUP", "TLK_LEAD_RETRIEVE",
            })
                C(important, M, -1, -1, -1, -1, -1, -1);
            C(Concepts.PlayerPush, M, -1, -1, -1, -1, 15, 30);
            C(Concepts.PlayerReload, M, -1, -1, -1, -1, 60, 0);
            C(Concepts.Mortal, M, -1, -1, -1, -1, -1, -1, ConceptFlags.SpeakOnce);
            C(Concepts.AllyKilled, M, -1, -1, -1, -1, 15, 30);
            C(Concepts.HelpMe, M, -1, -1, -1, -1, 7, 10);
            C(Concepts.StartCombat, M, -1, -1, -1, -1, 30, 0);
            C(Concepts.WatchOut, M, -1, -1, -1, -1, 30, 45);
            C(Concepts.Mobbed, M, -1, -1, -1, -1, 10, 12);
            C(Concepts.ManyEnemies, M, -1, -1, -1, -1, 45, 60);
            C(Concepts.Danger, P, -1, -1, -1, -1, 5, 7);
            C(Concepts.PlayerDead, P, -1, -1, -1, -1, 100, 0);
            C(Concepts.HideAndReload, P, -1, -1, -1, -1, 45, 60);
            C(Concepts.FoundPlayer, M, -1, -1, -1, -1, -1, -1, ConceptFlags.TargetPlayer);
            foreach (var c in concepts.Values)
                if (c.MinConcept != -1) conceptTimers[c.Concept] = 0;
        }

        public static ConceptInfo Get(string concept) => concept != null && concepts.TryGetValue(concept, out var c) ? c : null;

        public static void Reset()
        {
            Array.Clear(categoryTimers, 0, categoryTimers.Length);
            foreach (var key in new List<string>(conceptTimers.Keys)) conceptTimers[key] = 0;
        }

        public static void SetCategoryDelay(SpeechCategory category, float min, float max = 0) =>
            categoryTimers[(int)category] = Time.time + (max > min ? Random.Range(min, max) : min);

        public static bool CategoryDelayExpired(SpeechCategory category) => categoryTimers[(int)category] <= Time.time;

        public static bool ConceptDelayExpired(string concept) =>
            !conceptTimers.TryGetValue(concept, out float until) || until <= Time.time;

        public static void OnSpokeConcept(Expresser talker, string concept, IEnumerable<Expresser> others)
        {
            var info = Get(concept);
            var category = info?.Category ?? SpeechCategory.Idle;
            var cat = categories[(int)category];
            if (info != null && (info.Flags & ConceptFlags.PropagateSpoken) != 0 && others != null)
            {
                float range = 2 * PlayerAllyTalkRange.Min * StudioAnimLibrary.HU;
                foreach (var other in others)
                    if (other != null && other != talker && (other.Position - talker.Position).sqrMagnitude < range * range &&
                        (talker.CanSee == null || talker.CanSee(other)))
                        other.SetSpokeConcept(concept, null, false);
            }
            if (NoTalkDelay) return;
            if (info != null && info.MinGlobal != -1) SetCategoryDelay(category, info.MinGlobal, info.MaxGlobal);
            else if (cat.maxGlobal > 0) SetCategoryDelay(category, cat.minGlobal, cat.maxGlobal);
            if (info != null && info.MinPersonal != -1) talker.SetCategoryDelay(category, info.MinPersonal, info.MaxPersonal);
            else if (cat.maxPersonal > 0) talker.SetCategoryDelay(category, cat.minPersonal, cat.maxPersonal);
            if (info != null && info.MinConcept != -1 && conceptTimers.ContainsKey(concept))
                conceptTimers[concept] = Time.time + info.MinConcept;
        }
    }

    public static class PlayerAllyTalkRange
    {
        public const float Min = 500, StareDist = 128, MaxDist = 1024;
    }

    public sealed class Expresser
    {
        public readonly UnityEngine.Object Owner;
        public readonly StudioActor Actor;
        public Func<Vector3> PositionOf;
        public Vector3 Position => PositionOf != null ? PositionOf() : Actor ? Actor.transform.position : Vector3.zero;
        public Func<Expresser, bool> CanSpeak2;
        public Func<Expresser, bool> CanSee;
        public Action<CriteriaSet> ModifyCriteria;
        public Action<string, Response> OnSpokeConcept;
        public Action OnStartSpeaking;
        public TimedSemaphore Semaphore = TimedSemaphore.Friendlies;
        public ResponseSystem Rules = ResponseSystem.Shared;
        public bool UseSemaphore = true;

        float stopTalkTime, stopTalkTimeWithoutDelay, blockedTalkTime, lastTimeAcceptedSpeak = -1;
        readonly float[] categoryTimers = new float[3];
        readonly Dictionary<string, (float time, Response response)> history = new(StringComparer.OrdinalIgnoreCase);

        public string LastConcept { get; private set; }
        public Response LastResponse { get; private set; }
        public float LastDuration { get; private set; }

        public Expresser(UnityEngine.Object owner, StudioActor actor)
        {
            Owner = owner;
            Actor = actor;
        }

        public void SetCategoryDelay(SpeechCategory category, float min, float max = 0) =>
            categoryTimers[(int)category] = Time.time + (max > min ? Random.Range(min, max) : min);

        public bool CategoryDelayExpired(SpeechCategory category) => categoryTimers[(int)category] <= Time.time;

        public bool CanSpeak() => lastTimeAcceptedSpeak != Time.time && Mathf.Max(stopTalkTime, blockedTalkTime) <= Time.time;

        public bool CanSpeakAfterMyself() =>
            lastTimeAcceptedSpeak != Time.time && Mathf.Max(stopTalkTimeWithoutDelay, blockedTalkTime) <= Time.time;

        public bool IsSpeaking => stopTalkTime > Time.time;

        public bool SemaphoreIsAvailable() => !UseSemaphore || Semaphore.IsAvailable(Owner);

        public float SemaphoreAvailableTime => Semaphore.Owner == Owner ? Semaphore.ReleaseTime : Time.time;

        public void BlockSpeechUntil(float time) => blockedTalkTime = time;

        public bool SpokeConcept(string concept) => history.ContainsKey(concept);

        public void ClearSpokeConcept(string concept) => history.Remove(concept);

        public bool CanSpeakConcept(string concept)
        {
            if (!history.TryGetValue(concept, out var h)) return true;
            if (h.response != null)
            {
                if (h.response.GetSpeakOnce()) return false;
                float respeak = h.response.GetRespeakDelay();
                if (respeak != 0 && h.time + respeak > Time.time) return false;
            }
            return true;
        }

        public void SetSpokeConcept(string concept, Response response, bool callback = true)
        {
            history[concept] = (Time.time, response);
            if (callback) OnSpokeConcept?.Invoke(concept, response);
        }

        public void NoteSpeaking(float duration, float delay = 0)
        {
            duration += delay;
            stopTalkTime = Time.time + duration;
            stopTalkTimeWithoutDelay = stopTalkTime - delay;
            OnStartSpeaking?.Invoke();
            if (UseSemaphore) Semaphore.Acquire(duration, Owner);
        }

        public void ForceNotSpeaking()
        {
            if (IsSpeaking)
            {
                stopTalkTime = stopTalkTimeWithoutDelay = Time.time;
                if (UseSemaphore && Semaphore.Owner == Owner) Semaphore.Release();
            }
        }

        public CriteriaSet GatherCriteria(string concept, IDictionary<string, string> modifiers = null)
        {
            var set = new CriteriaSet();
            set.Append("concept", concept, 1);
            ModifyCriteria?.Invoke(set);
            if (modifiers != null)
                foreach (var m in modifiers) set.Append(m.Key, m.Value);
            return set;
        }

        bool Valid(ResponseType type, string value) => type != ResponseType.Scene || !Actor || Actor.HasScene(value);

        public Response FindResponse(string concept, IDictionary<string, string> modifiers = null) =>
            Rules?.FindBestResponse(GatherCriteria(concept, modifiers), Valid);

        public bool Speak(string concept, IDictionary<string, string> modifiers = null, Transform target = null, Transform player = null)
        {
            var response = FindResponse(concept, modifiers);
            return response != null && Dispatch(concept, response, target, player);
        }

        public bool Dispatch(string concept, Response response, Transform target = null, Transform player = null)
        {
            int odds = response.GetOdds();
            if (odds < 100 && Random.Range(1, 101) <= odds) return false;
            float delay = response.GetDelay();
            float duration = 0;
            switch (response.Type)
            {
                case ResponseType.Scene:
                    if (Actor) duration = Actor.PlayScene(response.Value, target, player);
                    break;
                case ResponseType.Speak:
                    if (Actor) duration = Actor.PlaySound(response.Value);
                    break;
                default:
                    return false;
            }
            if (duration <= 0) return false;
            lastTimeAcceptedSpeak = Time.time;
            NoteSpeaking(duration, delay);
            LastConcept = concept;
            LastResponse = response;
            LastDuration = duration;
            SetSpokeConcept(concept, response);
            return true;
        }
    }
}
