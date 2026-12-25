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

using System.Collections.Generic;
using System.Linq;
using GPhys.Abstracts;
using GPhys.Types.Studio;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public abstract class GPlayerAlly : GActor, IAllyTalker
    {
        protected static readonly List<GPlayerAlly> Allies = new();

        protected Expresser expresser;
        protected Transform speechTarget;
        protected int qaRandomNumber = -1;
        protected bool provoked;
        protected Transform enemy;
        protected Vector3 lastSeen;
        protected float lastEnemyTime, lastContact = -100, nextSight, nextPainSound;
        float nextIdleSpeech, timePlayerStartStare = -1, lastSeenPlayer = -1, idleStartTime;
        bool hadEnemy;
        GPlayerAlly pendingAnswerFrom;
        float answerAt;
        bool answerHello;
        int playerHits;
        float firstPlayerHit;

        public abstract string ClassName { get; }
        public virtual string EntityName => name;
        public Expresser Expresser => expresser;
        public Transform Enemy => enemy;
        protected override Transform ScriptEnemy => enemy;
        public bool Provoked => provoked;
        public override string NpcClass => "Friendly";

        protected override void InitializeGNPC()
        {
            base.InitializeGNPC();
            if (!Allies.Contains(this)) Allies.Add(this);
            nextIdleSpeech = Time.time + Random.Range(5f, 10f);
        }

        protected override void OnBodyBuilt()
        {
            base.OnBodyBuilt();
            expresser = new Expresser(this, Actor)
            {
                PositionOf = () => transform.position,
                CanSee = other => other.Actor && CanSee(other.Actor.transform),
                ModifyCriteria = ModifyCriteria,
                OnSpokeConcept = OnSpokeConcept,
                OnStartSpeaking = OnStartSpeaking,
            };
        }

        protected override void OnDestroy()
        {
            Allies.Remove(this);
            if (expresser != null && TimedSemaphore.Friendlies.Owner == this) TimedSemaphore.Friendlies.Release();
            base.OnDestroy();
        }

        static string StateName(NpcState s) => s switch
        {
            NpcState.Idle => "Idle", NpcState.Alert => "Alert", NpcState.Combat => "Combat", NpcState.Script => "Script",
            NpcState.Dead => "Dead", _ => "None",
        };

        protected virtual string WeaponClass => "none";

        static string ClassOf(Transform t)
        {
            if (!t) return "";
            if (t == GlobalGorillaTransform) return "player";
            var ally = t.GetComponentInParent<GPlayerAlly>();
            if (ally) return ally.ClassName;
            var npc = t.GetComponentInParent<GNPC>();
            return npc ? "npc_" + npc.GetType().Name.ToLowerInvariant() : t.name;
        }

        protected virtual void ModifyCriteria(CriteriaSet set)
        {
            float now = Time.time;
            set.Append("map", (Maps.Source.SourceMapSpeech.Map ?? SceneManager.GetActiveScene().name).ToLowerInvariant());
            set.Append("classname", ClassName);
            set.Append("name", EntityName);
            set.Append("randomnum", Random.Range(0, 101));
            set.Append("health", Mathf.CeilToInt(currentHealth));
            set.Append("healthfrac", maxHealth > 0 ? currentHealth / maxHealth : 0);
            set.Append("npcstate", "[NPCState::" + StateName(State) + "]");
            set.Append("activity", Activity ?? "ACT_IDLE");
            set.Append("timesinceseenplayer", lastSeenPlayer < 0 ? -1 : now - lastSeenPlayer);
            if (enemy)
            {
                set.Append("enemy", ClassOf(enemy));
                set.Append("timesincecombat", -1);
                set.Append("distancetoenemy", Vector3.Distance(transform.position, enemy.position) / HU);
            }
            else
            {
                set.Append("timesincecombat", lastEnemyTime <= 0 ? 999999 : now - lastEnemyTime);
                set.Append("distancetoenemy", -1);
            }
            set.Append("speed", Flat(Velocity).magnitude / HU);
            set.Append("weapon", WeaponClass);
            var player = GlobalGorillaTransform;
            if (player)
            {
                set.Append("distancetoplayer", Vector3.Distance(transform.position, player.position) / HU);
                set.Append("seeplayer", CanSee(player));
                set.Append("seenbyplayer", PlayerCanSeeMe(player));
                var health = GTHealth.Instance;
                if (health)
                {
                    set.Append("playerhealth", Mathf.CeilToInt(health.currentHealth));
                    set.Append("playerhealthfrac", health.maxHealth > 0 ? health.currentHealth / health.maxHealth : 1);
                }
                float speed = Flat(VelocityOf(player)).magnitude / HU;
                set.Append("playerspeed", speed);
                set.Append("playeractivity", speed > 150 ? "ACT_RUN" : speed > 10 ? "ACT_WALK" : "ACT_IDLE");
                set.Append("playerweapon", "none");
            }
            set.Append("gordon_precriminal", "0");
            if (Maps.Source.SourceMapSpeech.Globals is { } globals)
                foreach (var (key, state) in globals) set.Append(key.ToLowerInvariant(), state.ToString());
            if (speechTarget)
            {
                set.Append("speechtarget", ClassOf(speechTarget));
                set.Append("speechtargetname", speechTarget.name);
                set.Append("randomnum", qaRandomNumber);
            }
        }

        protected bool PlayerCanSeeMe(Transform player) =>
            Vector3.Dot(player.forward, (WorldSpaceCenter() - player.position).normalized) > .5f && CanSee(player);

        public bool IsOkToSpeak(SpeechCategory category, bool respondingToPlayer = false)
        {
            if (isDead || expresser == null || IsBarnacleCaptive || SuppressSourceIdleVoice) return false;
            if (State == NpcState.Script) return false;
            if (category != SpeechCategory.Priority)
            {
                if (!respondingToPlayer && (!AllySpeechManager.CategoryDelayExpired(category) || !expresser.CategoryDelayExpired(category)))
                    return false;
                if (category == SpeechCategory.Idle && State != NpcState.Idle && State != NpcState.Alert) return false;
                if (!expresser.SemaphoreIsAvailable() || Time.time < TalkMonster.RoomVoiceReady) return false;
                if (respondingToPlayer ? !expresser.CanSpeakAfterMyself() : !expresser.CanSpeak()) return false;
                var player = GlobalGorillaTransform;
                float max = PlayerAllyTalkRange.MaxDist * HU;
                if (player && (player.position - WorldSpaceCenter()).sqrMagnitude > max * max) return false;
            }
            return true;
        }

        public bool IsAllowedToSpeak(string concept, bool respondingToPlayer = false)
        {
            var info = AllySpeechManager.Get(concept);
            if (!IsOkToSpeak(info?.Category ?? SpeechCategory.Idle, respondingToPlayer)) return false;
            if (!AllySpeechManager.ConceptDelayExpired(concept)) return false;
            if (info != null && (info.Flags & ConceptFlags.SpeakOnce) != 0 && expresser.SpokeConcept(concept)) return false;
            return expresser.CanSpeakConcept(concept);
        }

        protected virtual Response FallbackResponse(string concept, IDictionary<string, string> modifiers) => null;

        public virtual bool Speak(string concept, IDictionary<string, string> modifiers = null, Transform target = null)
        {
            if (expresser == null) return false;
            var info = AllySpeechManager.Get(concept);
            Transform player = GlobalGorillaTransform;
            if (target == null && info != null && (info.Flags & ConceptFlags.TargetPlayer) != 0) target = player;
            var response = expresser.FindResponse(concept, modifiers);
            if (response == null || response.Type == ResponseType.None) response = FallbackResponse(concept, modifiers);
            if (response == null) return false;
            if (!expresser.Dispatch(concept, response, target, player)) return false;
            if (response.Type == ResponseType.Scene) PublishScene(StudioActor.ExpandGender(response.Value, Actor.Female));
            else if (response.Type == ResponseType.Speak) PublishVoiceTake();
            TalkMonster.RoomVoiceReady = Mathf.Max(TalkMonster.RoomVoiceReady, Time.time + expresser.LastDuration);
            if (target && target != transform) Actor.AddLookTarget(target, 1, expresser.LastDuration + Random.Range(.4f, 1.2f), .5f);
            return true;
        }

        public bool SpeakIfAllowed(string concept, IDictionary<string, string> modifiers = null, bool respondingToPlayer = false,
            Transform target = null) =>
            IsAllowedToSpeak(concept, respondingToPlayer) && Speak(concept, modifiers, target);

        protected bool ShouldSpeakRandom(int chance) => chance <= 1 || Random.Range(1, chance + 1) == 1;

        protected virtual void OnSpokeConcept(string concept, Response response)
        {
            AllySpeechManager.OnSpokeConcept(expresser, concept, Allies.Where(a => a && a.expresser != null).Select(a => a.expresser));
            var info = AllySpeechManager.Get(concept);
            if (info != null && (info.Flags & ConceptFlags.Question) != 0 && speechTarget &&
                speechTarget.TryGetComponent<GPlayerAlly>(out var friend))
            {
                float duration = expresser.SemaphoreAvailableTime - Time.time;
                friend.QueueAnswer(this, concept == Concepts.HelloNpc, expresser.SemaphoreAvailableTime + .2f);
                Actor.AddLookTarget(friend.transform, 1, duration + Random.Range(.4f, 1.2f), .5f);
                friend.Actor?.AddLookTarget(transform, 1, duration + Random.Range(.4f, 1f), .7f);
                DeferAllIdleSpeech(Random.Range(10f, 20f));
            }
        }

        protected virtual void OnStartSpeaking()
        {
            if (!expresser.SpokeConcept(Concepts.Hello)) expresser.SetSpokeConcept(Concepts.Hello, null, false);
        }

        public static void DeferAllIdleSpeech(float delay)
        {
            AllySpeechManager.SetCategoryDelay(SpeechCategory.Idle, delay, delay);
        }

        void QueueAnswer(GPlayerAlly asker, bool hello, float at)
        {
            pendingAnswerFrom = asker;
            answerHello = hello;
            answerAt = at;
            qaRandomNumber = asker.qaRandomNumber;
        }

        protected Transform FindSpeechTarget(bool players, bool npcs, bool facing)
        {
            float range = PlayerAllyTalkRange.Min * HU;
            var player = GlobalGorillaTransform;
            if (players && player && (player.position - transform.position).sqrMagnitude < range * range && CanSee(player) &&
                (!facing || PlayerFacing(player, .5f)))
                return player;
            if (!npcs) return null;
            GPlayerAlly best = null;
            float bestDist = range * range;
            foreach (var ally in Allies)
            {
                if (!ally || ally == this || ally.IsDead || ally.provoked || ally.State == NpcState.Script || !ally.Actor) continue;
                float d = (ally.transform.position - transform.position).sqrMagnitude;
                if (d >= bestDist || !CanSee(ally.transform)) continue;
                if (facing && !ally.InViewCone(transform.position)) continue;
                bestDist = d;
                best = ally;
            }
            return best ? best.transform : null;
        }

        protected bool PlayerFacing(Transform player, float dot) =>
            Vector3.Dot(Flat(player.forward).normalized, Flat(transform.position - player.position).normalized) > dot;

        protected void AllyThink()
        {
            if (expresser == null || isDead) return;
            float now = Time.time;
            var player = GlobalGorillaTransform;
            bool seePlayer = player && (player.position - transform.position).sqrMagnitude < 30 * 30 && CanSee(player);
            if (seePlayer) lastSeenPlayer = now;

            if (player && seePlayer && (player.position - transform.position).sqrMagnitude <
                PlayerAllyTalkRange.StareDist * HU * PlayerAllyTalkRange.StareDist * HU && PlayerFacing(player, .9f))
            {
                if (timePlayerStartStare < 0) timePlayerStartStare = now;
            }
            else timePlayerStartStare = -1;

            if (pendingAnswerFrom && now >= answerAt)
            {
                var asker = pendingAnswerFrom;
                pendingAnswerFrom = null;
                speechTarget = asker.transform;
                if (asker && !asker.IsDead)
                    SpeakIfAllowed(answerHello ? Concepts.AnswerHello : Concepts.Answer, null, true, asker.transform);
                speechTarget = null;
                qaRandomNumber = -1;
            }

            if (currentHealth <= maxHealth * .75f && IsAllowedToSpeak(Concepts.Wound) && !expresser.SpokeConcept(Concepts.Wound))
                SpeakIfAllowed(Concepts.Wound);
            else if (currentHealth <= maxHealth * .5f && IsAllowedToSpeak(Concepts.Mortal))
                Speak(Concepts.Mortal);

            if (State == NpcState.Idle || State == NpcState.Alert)
            {
                if (idleStartTime <= 0) idleStartTime = now;
                if (now >= nextIdleSpeech && now - stateTime > 0)
                {
                    bool spoke = State == NpcState.Alert ? SelectAlertSpeech(player) : SelectIdleSpeech(player);
                    nextIdleSpeech = now + (spoke ? Random.Range(20f, 30f) : Random.Range(10f, 20f));
                }
            }
            else idleStartTime = 0;
        }

        protected virtual bool SelectIdleSpeech(Transform player)
        {
            if (!IsOkToSpeak(SpeechCategory.Idle)) return false;
            var target = FindSpeechTarget(true, false, true);
            if (target && SpeakIfAllowed(Concepts.Hello, null, false, target)) return true;
            if (target && timePlayerStartStare >= 0 && Time.time - timePlayerStartStare > 6 && !IsMoving &&
                SpeakIfAllowed(Concepts.Stare, null, false, target))
                return true;
            if (ShouldSpeakRandom(IsMoving ? 20 : 2) && SpeakIfAllowed(Concepts.Idle, null, false, player)) return true;
            return SelectQuestionFriend();
        }

        protected virtual bool SelectAlertSpeech(Transform player)
        {
            var health = GTHealth.Instance;
            if (player && health && health.currentHealth <= health.maxHealth * .5f && CanSee(player) &&
                SpeakIfAllowed(Concepts.PlayerHurt, null, false, player))
                return true;
            return SelectIdleSpeech(player);
        }

        protected bool SelectQuestionFriend()
        {
            var friendT = FindSpeechTarget(false, true, false);
            if (!friendT || !friendT.TryGetComponent<GPlayerAlly>(out var friend) || !ShouldSpeakRandom(3)) return false;
            qaRandomNumber = Random.Range(0, 101);
            speechTarget = friendT;
            bool spoke = false;
            if (!expresser.SpokeConcept(Concepts.HelloNpc) && friend.ClassName != ClassName)
                spoke = SpeakIfAllowed(Concepts.HelloNpc, null, false, friendT);
            if (!spoke) spoke = SpeakIfAllowed(Concepts.Question, null, false, friendT);
            if (!spoke)
            {
                speechTarget = null;
                qaRandomNumber = -1;
            }
            return spoke;
        }

        bool IAllyTalker.CanTradeLines => !isDead && expresser != null && enemy == null && !provoked && !IsMoving &&
                                          IsOkToSpeak(SpeechCategory.Important);
        void IAllyTalker.AnswerAlly(Transform speaker)
        {
            speechTarget = speaker;
            qaRandomNumber = Random.Range(0, 101);
            SpeakIfAllowed(Concepts.Answer, null, true, speaker);
            speechTarget = null;
        }

        protected virtual bool Hostile(Transform target)
        {
            if (!AGrunt.IsAlive(target) || target == transform) return false;
            if (SourceMapCanTarget?.Invoke(target) is bool hostile) return hostile;
            if (target == GlobalGorillaTransform) return provoked;
            return target.TryGetComponent<GNPC>(out var npc) && npc.IsDangerous && npc.NpcClass != NpcClass &&
                   (currentSquad == null || currentSquad != npc.currentSquad);
        }

        protected virtual float SightRange => 2048 * HU;

        public override Transform Look()
        {
            Transform best = null;
            float range = SightRange * SightRange;
            void Check(Transform candidate)
            {
                if (!Hostile(candidate)) return;
                Vector3 delta = candidate.position - transform.position;
                if (delta.sqrMagnitude >= range || delta.sqrMagnitude > 9 && !InViewCone(candidate.position) || !CanSee(candidate)) return;
                range = delta.sqrMagnitude;
                best = candidate;
            }
            if (provoked) Check(GlobalGorillaTransform);
            foreach (var npc in GNPC.TargetableNPCs)
                if (npc != null) Check(npc.transform);
            return best;
        }

        protected void UpdateEnemy()
        {
            float now = Time.time;
            if (now < nextSight) return;
            nextSight = now + .2f;
            if (!Hostile(enemy))
            {
                if (enemy && enemy.TryGetComponent<GNPC>(out var dead) && dead.IsDeadNPC()) SpeakIfAllowed(Concepts.EnemyDead);
                if (enemy) lastEnemyTime = now;
                enemy = null;
            }
            if (enemy && CanSee(enemy))
            {
                lastContact = now;
                lastSeen = enemy.position;
            }
            else
            {
                var seen = Look();
                if (seen)
                {
                    bool fresh = enemy == null && (lastEnemyTime <= 0 || now - lastEnemyTime > 30);
                    enemy = seen;
                    lastSeen = seen.position;
                    lastContact = now;
                    if (fresh) SpeakIfAllowed(Concepts.StartCombat);
                }
                else if (now - lastContact > 8)
                {
                    if (enemy) lastEnemyTime = now;
                    enemy = null;
                }
            }
            if (Actor)
            {
                Actor.Enemy = enemy;
                Actor.EnemyVisible = enemy && now - lastContact < .3f;
            }
            if (enemy) SetState(NpcState.Combat);
            else if (State == NpcState.Combat) SetState(NpcState.Alert);
            else if (State == NpcState.Alert && now - stateTime > 20 && now - lastEnemyTime > 20) SetState(NpcState.Idle);
            hadEnemy = enemy;
        }

        protected override void OnTakeDamage(float damage)
        {
            if (isDead || damage <= .01f) return;
            var player = GlobalGorillaTransform;
            bool fromPlayer = player && GorillaTagger.Instance != null && lastAttacker == LocalNickname();
            if (fromPlayer && !provoked)
            {
                float now = Time.time;
                if (now - firstPlayerHit > 10)
                {
                    firstPlayerHit = now;
                    playerHits = 0;
                }
                playerHits++;
                if (playerHits >= 3 || currentHealth <= maxHealth * .5f)
                {
                    provoked = true;
                    LeaveSquad();
                    enemy = player;
                    lastSeen = player.position;
                    lastContact = now;
                    Speak(Concepts.Betrayed, null, player);
                    return;
                }
                SpeakIfAllowed(Concepts.Shot, ShotModifiers(), true, player);
            }
            else if (Time.time >= nextPainSound)
            {
                nextPainSound = Time.time + Random.Range(.5f, .75f);
                SpeakIfAllowed(Concepts.Wound);
            }
            if (State == NpcState.Idle) SetState(NpcState.Alert);
        }

        protected virtual Dictionary<string, string> ShotModifiers() => null;

        protected override void OnDie()
        {
            SetState(NpcState.Dead);
            if (expresser != null)
            {
                expresser.ForceNotSpeaking();
                if (TimedSemaphore.Friendlies.Owner == this) TimedSemaphore.Friendlies.Release();
            }
            GPlayerAlly witness = null;
            float best = float.MaxValue;
            foreach (var ally in Allies)
            {
                if (!ally || ally == this || ally.IsDead || ally.provoked) continue;
                float d = (ally.transform.position - transform.position).sqrMagnitude;
                if (d < best && ally.CanSee(transform)) { best = d; witness = ally; }
            }
            if (witness) witness.SpeakIfAllowed(Concepts.AllyKilled, null, false, transform);
            Allies.Remove(this);
        }
    }
}
