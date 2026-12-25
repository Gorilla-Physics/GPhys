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
using System.Collections;
using System.Collections.Generic;
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcActor : MonoBehaviour
    {
        internal static readonly HashSet<string> FuncClasses = new(StringComparer.Ordinal)
        {
            "func_wall", "func_wall_toggle", "func_conveyor", "func_illusionary", "func_monsterclip",
            "func_rotating", "func_pendulum", "func_button", "func_rot_button", "func_door", "func_water",
            "func_door_rotating", "func_breakable", "func_pushable", "func_tank", "func_tanklaser",
            "func_tankrocket", "func_tankmortar", "func_tankcontrols", "func_recharge", "func_healthcharger",
            "func_mortar_field", "func_plat", "func_platrot", "func_train", "func_tracktrain", "func_traincontrols",
            "func_trackchange", "func_trackautochange", "func_guntarget", "func_friction", "func_ladder",
            "func_vehicle", "func_vehiclecontrols"
        };

        internal MapEntity Entity { get; private set; }
        internal bool IsOn { get; private set; }
        internal bool Removed { get; private set; }
        internal bool IsPushable => Kind == "func_pushable" && !Removed;
        internal Collider PlayerVolume => Removed ? null : collision;
        internal GNPC BoundNpc => npc;
        internal bool IsGun => IsTank;
        internal bool IsRailTransport => IsTrain && Kind != "func_guntarget";
        internal bool IsMasterReady => IsOn && (!suitMaster || GameBindings.PlayerHasSuit);
        internal bool HasPersistentPose => IsDoor || IsButton || IsPlatform || Kind is "func_wall_toggle" or "infodecal" ||
            GoldSrcLightmaps.IsLight(Entity);
        internal bool CanDrive => (Kind == "func_tracktrain" && !Entity.HasFlag(2) && !railControlsDisabled) ||
            Kind == "func_vehicle" || Kind == "func_train";
        internal bool UsesSteppedTrainControls => Kind == "func_tracktrain";
        internal Collider RouteBlocker { get; private set; }
        internal bool CanHoldUse => Kind is "func_healthcharger" or "func_recharge";
        internal bool CanUse => Kind switch
        {
            "func_door" or "func_door_rotating" => Entity.Get("targetname").Length == 0,
            "func_button" or "func_rot_button" or "button_target" => Entity.Number("health") <= 0,
            "func_healthcharger" or "func_recharge" or "func_traincontrols" or "func_tankcontrols" or "func_trackchange" or "func_vehiclecontrols" => true,
            "func_tracktrain" or "func_vehicle" => CanDrive,
            _ => false
        };

        private GoldSrcEntityIO io;
        public string Kind => Entity.ClassName;
        private MeshCollider mesh;
        private Collider collision;
        private Rigidbody body;
        private Vector3 home, open, axis;
        private Quaternion rest, opened;
        private float speed, wait, health, reservoir, nextUse, nextDamage;
        private float lastCharge, nextChargeDenied;
        private bool chargeSoundActive;
        private int count;
        private Coroutine motion;
        private GNPC npc;
        private bool hasNpc, waiting;
        private bool npcOutputFired;
        private float npcHealth, nextNpcSense;
        private bool moving;
        private int liveChildren;
        private GoldSrcActor path;
        private GoldSrcActor manualDestination, previousWaypoint;
        private bool playerControlled, reversing;
        private bool railControlsDisabled;
        private float railThrottle;
        private float scriptedRailSpeed;
        private GameObject railDriver;
        private RaycastHit[] moverHits;
        private GoldSrcActor liftedTrain;
        private Vector3 liftOffset;
        private Quaternion liftRotation;
        private GameObject moverActivator;
        private string moveSound, stopSound;
        private readonly HashSet<GoldSrcActor> masterInputs = new();
        private readonly HashSet<GoldSrcActor> enabledInputs = new();

        private bool IsDoor => Kind is "func_door" or "func_door_rotating" or "momentary_door" or "func_water";
        private bool IsButton => Kind is "func_button" or "func_rot_button" or "button_target" or "momentary_rot_button";
        private bool IsPlatform => Kind is "func_plat" or "func_platrot" or "func_trackchange" or "func_trackautochange";
        private bool IsTrackLift => Kind is "func_trackchange" or "func_trackautochange";
        private bool IsTrain => Kind is "func_train" or "func_tracktrain" or "func_guntarget" or "func_vehicle";
        private bool IsBreakable => Kind is "func_breakable" or "func_pushable";
        private bool IsTank => Kind is "func_tank" or "func_tanklaser" or "func_tankrocket" or "func_tankmortar";
        private bool IsTrackTrain => Kind is "func_tracktrain" or "func_vehicle";

        internal static bool IsVolume(string name) => name is "trigger_once" or "trigger_multiple" or "trigger_hurt" or
            "trigger_push" or "trigger_teleport" or "trigger_gravity" or "trigger_monsterjump" or "trigger_changelevel" or
            "trigger_autosave" or "trigger_cdaudio" or "func_friction" or "func_traincontrols" or "func_tankcontrols" or "func_vehiclecontrols" or "func_ladder";

        internal void Configure(GoldSrcEntityIO graph, MapEntity entity)
        {
            io = graph;
            Entity = entity;
            graph.Register(this);
            home = transform.localPosition;
            rest = opened = transform.localRotation;
            open = home;
            mesh = GetComponent<MeshCollider>();
            collision = mesh ? mesh : GetComponent<Collider>();
            if (collision && (IsDoor && CanUse && !Entity.HasFlag(256) || IsButton && CanUse && Entity.HasFlag(256)))
                graph.RegisterTouchBrush(this);
            if (collision && collision.isTrigger && (IsVolume(Kind) && Kind != "func_ladder" ||
                Kind == "target_cdaudio" || GameBindings.HasPickup(Kind)))
                graph.RegisterVolume(this);
            count = Kind == "monster_maker" ? (int)Entity.Number("monstercount", -1f) : Mathf.Max(1, (int)Entity.Number("count", 2f));
            if (Kind == "monster_maker" && count == 0) count = -1;
            health = Entity.Number("health", IsBreakable ? 10f : 0f);
            reservoir = Kind == "func_recharge" ? 30f : 50f;
            wait = Entity.Number("wait", IsButton ? 1f : 3f);
            speed = Mathf.Abs(Entity.Number("speed", IsTrain ? 100f : 50f));
            if (speed < .01f) speed = 50f;
            (moveSound, stopSound) = GoldSrcAudio.MoverSounds(Entity);
            if (Kind == "ambient_generic") IsOn = !Entity.HasFlag(16) && !Entity.HasFlag(32);
            if (Kind == "speaker") IsOn = !Entity.HasFlag(1);
            if (Kind == "path_track") IsOn = !Entity.HasFlag(Entity.Get("altpath").Length > 0 ? 32768 : 1);
            if (GoldSrcLightmaps.IsLight(Entity)) IsOn = !Entity.HasFlag(1);
            if (Kind == "env_global" && Entity.HasFlag(1))
                io.SetGlobal(Entity.Get("globalstate"), (int)Entity.Number("initialstate"), true);

            if (IsVolume(Kind))
            {
                if (Kind == "func_ladder")
                {
                    GameBindings.MakeLadder(gameObject);
                    return;
                }
                if (Kind == "func_friction") GameBindings.RegisterFriction(gameObject, Entity.Number("modifier", 100f));
                MakeBody(true);
                IsOn = Kind != "trigger_hurt" || !Entity.HasFlag(2);
                return;
            }
            if (IsTank)
            {
                MakeBody(true);
                IsOn = Entity.HasFlag(1);
                return;
            }
            if (IsBreakable)
            {
                if (Kind == "func_pushable") MakeBody(false);
                return;
            }
            if (Kind == "func_wall_toggle") SetWall(!Entity.HasFlag(1));
            if (Kind == "func_water") GameBindings.MakeWater(gameObject);
            if (!(IsDoor || IsButton || IsPlatform || IsTrain || Kind is "func_rotating" or "func_pendulum" or "func_conveyor"))
                return;
            if (Kind == "func_conveyor")
            {
                IsOn = true;
                return;
            }

            MakeBody(true);
            if (body && !collision.isTrigger && (IsPlatform || IsTrain || Kind is "func_rotating" or "func_pendulum"))
                GameBindings.MarkMovingSurface(gameObject);
            if (Kind is "func_door_rotating" or "func_rot_button" or "momentary_rot_button" or "func_rotating" or "func_pendulum")
            {
                axis = Kind == "func_rotating" ? Entity.BrushAxis(4, 8) : Entity.BrushAxis();
                float degrees = Entity.Number("distance", 90f);
                opened = rest * Quaternion.AngleAxis(Entity.HasFlag(2) ? degrees : -degrees, axis);
                IsOn = Kind == "func_rotating" && Entity.HasFlag(1);
            }
            else if (IsPlatform)
            {
                var dimensions = collision ? collision.bounds.size : Vector3.one;
                float height = Entity.Number("height", dimensions.y / GoldSrcBsp.UnitsToMetres - 8f);
                Vector3 bottom = home - Vector3.up * Mathf.Max(0f, height) * GoldSrcBsp.UnitsToMetres;
                if (Kind is "func_platrot" or "func_trackchange" or "func_trackautochange")
                    opened *= Quaternion.AngleAxis(-Entity.Number("rotation"), Entity.BrushAxis());
                if (IsTrackLift)
                {
                    wait = -1;
                    open = Entity.HasFlag(16) ? home : bottom;
                    if (Entity.HasFlag(8)) (home, open, rest, opened) = (open, home, opened, rest);
                }
                else home = bottom;
                transform.localPosition = home;
            }
            else if (IsDoor || IsButton)
            {
                var direction = Entity.Rotation * Vector3.forward;
                var localDirection = Quaternion.Inverse(rest) * direction;
                var size = mesh ? mesh.sharedMesh.bounds.size : collision is BoxCollider box ? box.size :
                    TryGetComponent<MeshFilter>(out var visibleMesh) && visibleMesh.sharedMesh ? visibleMesh.sharedMesh.bounds.size : Vector3.one;
                float span = Vector3.Dot(new Vector3(Mathf.Abs(localDirection.x), Mathf.Abs(localDirection.y), Mathf.Abs(localDirection.z)), size);
                float lip = Entity.Number("lip", IsButton ? 4f : 8f) * GoldSrcBsp.UnitsToMetres;
                if (!IsButton || !Entity.HasFlag(1)) open += direction * Mathf.Max(0f, span - lip);
            }
            if (IsDoor && Entity.HasFlag(1)) (home, open, rest, opened) = (open, home, opened, rest);
            transform.SetLocalPositionAndRotation(home, rest);
            if (body && !IsTrain)
            {
                body.position = transform.position;
                body.rotation = transform.rotation;
            }
        }

        internal void TouchBrush(GameObject player)
        {
            if (!Removed && !IsOn && !moving) TryUse(player);
        }

        internal void PrepareControls()
        {
            if (Kind is not ("func_traincontrols" or "func_vehiclecontrols") || !io.Find(Entity.Get("target"))) return;
            transform.SetParent(io.Find(Entity.Get("target")).transform, true);
        }

        internal void PreparePath()
        {
            if (!IsTrain || !(path = io.Find(Entity.Get("target")))) return;
            AlignWithPath(path, true);
            var next = NextWaypoint(path);
            if (IsTrackTrain && next) transform.localRotation = WaypointRotation(path, next);
            else if (IsTrackTrain)
            {
                foreach (var actor in io.Actors)
                    if (actor.Entity.ClassName == "path_track" && NextWaypoint(actor) == path)
                    {
                        transform.localRotation = WaypointRotation(actor, path);
                        previousWaypoint = actor;
                        break;
                    }
            }
            if (body)
            {
                body.position = transform.position;
                body.rotation = transform.rotation;
            }
        }

        internal void Begin()
        {
            io.Visuals?.Begin(this);
            if (GoldSrcNpcScripts.IsScript(Kind)) io.Scripts?.Begin(this);
            if (Kind == "ambient_generic" && IsOn) PlayAmbient();
            if (Kind == "speaker" && IsOn) motion = StartCoroutine(Announce());
            if (Kind == "func_rotating" && IsOn) StartMovingAudio();
            if (Kind == "trigger_auto")
                io.Schedule(.1f, () => Receive(GoldSrcUse.On, null, null));
            if (Kind == "monster_maker" && (Entity.Get("targetname").Length == 0 || Entity.HasFlag(1)))
                Receive(GoldSrcUse.On, null, null);
            if (IsTrain && path && (Entity.Get("targetname").Length == 0 || Entity.Number("startspeed") > 0f))
                Receive(GoldSrcUse.On, null, null);
        }

        private bool suitMaster;

        internal void AddMasterSource(GoldSrcActor actor)
        {
            if (Kind != "multisource" || !masterInputs.Add(actor)) return;
            if (actor.Kind == "item_suit")
            {
                suitMaster = true;
                if (actor.Removed) enabledInputs.Add(actor);
            }
            IsOn = enabledInputs.Count == masterInputs.Count;
        }

        internal void BindNpc(GNPC value)
        {
            if (!value || hasNpc) return;
            npc = value;
            hasNpc = true;
            IsOn = npc is not (GPhys.Types.Objects.RetroApache or GPhys.Types.Objects.RetroOsprey) || !npc.disableThinking;
            npcHealth = npc.CurrentHealth;
            npc.OnDeath += NpcDied;
        }

        private void NpcDied(GNPC value)
        {
            if (Removed) return;
            IsOn = false;
            string target = Entity.Get("TriggerTarget");
            int condition = (int)Entity.Number("TriggerCondition", 4f);
            if (target.Length != 0 && condition is 2 or 3 or 4)
                FireNpcCondition(target);
            if (target.Length == 0 || Entity.Get("target").Length != 0) io.Fire(this, value.gameObject);
        }

        private void FireNpcCondition(string target)
        {
            if (npcOutputFired) return;
            npcOutputFired = true;
            io.Fire(this, npc.gameObject, target: target);
        }

        private void CheckNpcCondition()
        {
            if (!npc || npc.IsDead || npcOutputFired) return;
            string target = Entity.Get("TriggerTarget");
            if (target.Length == 0 || Time.time < nextNpcSense) return;
            nextNpcSense = Time.time + .1f;
            bool fires = (int)Entity.Number("TriggerCondition", 4f) switch
            {
                1 => GameBindings.NpcSeesPlayer(npc, true),
                2 => npc.CurrentHealth < npcHealth,
                3 => npc.GetHealthPercentage() <= .5f,
                9 => GameBindings.NpcHeardCombat(npc),
                10 => GameBindings.NpcSeesPlayer(npc, false),
                _ => false
            };
            npcHealth = npc.CurrentHealth;
            if (fires) FireNpcCondition(target);
        }

        private void OnDestroy()
        {
            if (npc) npc.OnDeath -= NpcDied;
        }

        internal void Remove()
        {
            if (Removed) return;
            Removed = true;
            io.Audio?.StopLoop(gameObject);
            io.Audio?.StopSentence(transform);
            io.Scripts?.Cancel(this);
            if (npc) npc.gameObject.SetActive(false);
            gameObject.SetActive(false);
        }

        internal void Receive(GoldSrcUse use, GameObject activator, GoldSrcActor caller)
        {
            if (Removed || !io.IsUnlocked(Entity)) return;
            bool enable = use == GoldSrcUse.Toggle ? !IsOn : use == GoldSrcUse.On;
            if (GoldSrcVisualEffects.Handles(Kind))
            {
                io.Visuals?.Set(this, use);
                return;
            }
            if (GoldSrcLightmaps.IsLight(Entity))
            {
                IsOn = enable;
                io.Lightmaps?.SetLight(Entity, enable);
                return;
            }
            if (GoldSrcNpcScripts.IsScript(Kind))
            {
                if (use == GoldSrcUse.Off) io.Scripts?.Cancel(this);
                else io.Scripts?.Run(this, activator);
                return;
            }
            if (hasNpc)
            {
                if (npc && !npc.IsDead)
                {
                    if (npc is GPhys.Types.Objects.RetroApache apache)
                    {
                        if (use != GoldSrcUse.Off) apache.StartMapFlight();
                        IsOn = !apache.disableThinking;
                    }
                    else if (npc is GPhys.Types.Objects.RetroOsprey osprey)
                    {
                        osprey.StartMapFlight();
                        IsOn = !osprey.disableThinking;
                    }
                    else if (npc is GPhys.Types.Objects.RetroBullsquid squid)
                    {
                        IsOn = use != GoldSrcUse.Off;
                        squid.SetMapAI(IsOn);
                    }
                    else
                    {
                        IsOn = enable;
                        npc.disableThinking = !enable;
                    }
                }
                return;
            }
            if (IsTank)
            {
                IsOn = enable;
                moverActivator = enable ? activator : null;
                return;
            }
            if (Kind == "monster_maker")
            {
                if (Entity.HasFlag(4))
                {
                    if (use != GoldSrcUse.Off) MakeNpc(activator);
                    return;
                }
                if (IsOn == enable) return;
                IsOn = enable;
                if (motion != null) StopCoroutine(motion);
                motion = enable ? StartCoroutine(SpawnRepeatedly(activator)) : null;
                return;
            }
            if (IsDoor || IsButton || IsPlatform)
            {
                if (IsButton && use == GoldSrcUse.Toggle && IsOn && !Entity.HasFlag(32)) return;
                StartMove(enable, activator);
                return;
            }
            if (IsTrain)
            {
                if (IsOn == enable) return;
                railThrottle = 0f;
                scriptedRailSpeed = Mathf.Max(0f, Entity.Number("startspeed"));
                manualDestination = null;
                IsOn = enable;
                if (Kind == "func_guntarget" && enable) health = Entity.Number("health", 10f);
                moverActivator = activator;
                if (motion != null) StopCoroutine(motion);
                if (enable) StartMovingAudio();
                else StopMovingAudio();
                motion = enable && path ? StartCoroutine(FollowPath(activator)) : null;
                return;
            }
            switch (Kind)
            {
                case "func_breakable":
                case "func_pushable":
                    if (use != GoldSrcUse.Off) Break(activator);
                    break;
                case "func_wall_toggle": SetWall(enable); break;
                case "infodecal":
                    if (use != GoldSrcUse.Off) SetWall(true);
                    break;
                case "func_wall":
                    IsOn = enable;
                    if (TryGetComponent<GoldSrcWallTexture>(out var wall)) wall.SetAlternate(enable);
                    break;
                case "func_rotating":
                    IsOn = enable;
                    if (enable) StartMovingAudio();
                    else StopMovingAudio();
                    break;
                case "func_pendulum":
                case "func_conveyor":
                case "path_track": IsOn = enable; break;
                case "trigger_hurt":
                case "trigger_push":
                case "trigger_teleport":
                case "trigger_gravity": IsOn = enable; break;
                case "multisource":
                    if (!caller || !masterInputs.Contains(caller)) break;
                    if (use == GoldSrcUse.On || (use == GoldSrcUse.Toggle && !enabledInputs.Contains(caller)))
                        enabledInputs.Add(caller);
                    else enabledInputs.Remove(caller);
                    bool ready = masterInputs.Count > 0 && enabledInputs.Count == masterInputs.Count;
                    bool becameReady = ready && !IsOn;
                    IsOn = ready;
                    if (becameReady) io.Fire(this, activator, GoldSrcUse.On);
                    break;
                case "multi_manager":
                    if (waiting && !Entity.HasFlag(1)) break;
                    waiting = true;
                    float last = 0f;
                    foreach (var field in Entity)
                    {
                        if (field.Key.ToLowerInvariant() is "classname" or "targetname" or "spawnflags" or "origin" or "angles" or "angle") continue;
                        float delay = Entity.Number(field.Key, -1f);
                        if (delay < 0) continue;
                        last = Mathf.Max(last, delay);
                        string target = field.Key.Split('#')[0];
                        io.Schedule(delay, () => { if (!Removed) io.Send(target, GoldSrcUse.Toggle, activator, this); });
                    }
                    io.Schedule(last, () => waiting = false);
                    break;
                case "trigger_changelevel":
                    if (use != GoldSrcUse.Off) io.RequestLevelChange(this);
                    break;
                case "func_mortar_field":
                    if (use != GoldSrcUse.Off) FireMortars(activator);
                    break;
                case "trigger_counter":
                    if (--count == 0) FireOnce(activator);
                    break;
                case "ambient_generic":
                    IsOn = enable && !Entity.HasFlag(32);
                    if (enable) PlayAmbient();
                    else io.Audio?.StopLoop(gameObject);
                    break;
                case "speaker":
                    if (IsOn == enable) break;
                    IsOn = enable;
                    if (motion != null) StopCoroutine(motion);
                    if (!enable) io.Audio?.StopSentence(transform);
                    motion = enable ? StartCoroutine(Announce()) : null;
                    break;
                case "env_message":
                    if (use == GoldSrcUse.Off) break;
                    io.Audio?.PlayOneShot(Entity.Get("messagesound"), transform.position,
                        Entity.Number("messagevolume", 10f) * .1f, AudioRange((int)Entity.Number("messageattenuation")));
                    if (Entity.HasFlag(1)) Remove();
                    io.Fire(this, activator);
                    break;
                case "env_explosion":
                case "env_shake":
                case "env_fade":
                    if (use != GoldSrcUse.Off)
                    {
                        GameBindings.PlayMapEffect(Entity, transform.position);
                        io.Fire(this, activator);
                    }
                    break;
                case "trigger_cdaudio":
                case "target_cdaudio":
                    PlayMusic();
                    break;
                case "trigger_relay":
                case "trigger_auto":
                    if (Kind == "trigger_auto" && !io.IsGlobalOn(Entity.Get("globalstate"))) break;
                    var state = Entity.Number("triggerstate", 2f);
                    io.Fire(this, activator, state == 0f ? GoldSrcUse.Off : state == 1f ? GoldSrcUse.On : GoldSrcUse.Toggle);
                    if (Entity.HasFlag(1)) Remove();
                    break;
                case "env_global":
                    io.SetGlobal(Entity.Get("globalstate"), (int)Entity.Number("triggermode"));
                    break;
                case "trigger_changetarget":
                    var changed = io.Find(Entity.Get("target"));
                    if (changed)
                    {
                        string destination = Entity.Get("m_iszNewTarget");
                        changed.Entity["target"] = destination;
                        if (changed.npc is GPhys.Types.Objects.RetroOsprey transport)
                            transport.SetMapTarget(destination);
                    }
                    break;
                case "trigger_once": FireOnce(activator); break;
                case "trigger_multiple": FireMultiple(activator); break;
            }
        }

        internal void RestoreState(bool removed, bool enabled)
        {
            if (removed) { Remove(); return; }
            if (IsDoor || IsButton || IsPlatform)
            {
                IsOn = enabled;
                transform.SetLocalPositionAndRotation(enabled ? open : home, enabled ? opened : rest);
                if (body)
                {
                    body.position = transform.position;
                    body.rotation = transform.rotation;
                }
            }
            else if (Kind == "func_wall_toggle" || Kind == "infodecal") SetWall(enabled);
            else if (IsOn != enabled && (GoldSrcLightmaps.IsLight(Entity) || GoldSrcVisualEffects.Handles(Kind)))
                Receive(enabled ? GoldSrcUse.On : GoldSrcUse.Off, null, null);
            else IsOn = enabled;
        }

        private void PlayAmbient()
        {
            if (!io.Audio) return;
            string sound = Entity.Get("message");
            float volume = Mathf.Clamp01(Entity.Number("health", 10f) * .1f);
            float range = Entity.HasFlag(1) ? 0f : Entity.HasFlag(2) ? 15f : Entity.HasFlag(8) ? 75f : 34f;
            if (sound.StartsWith("!", StringComparison.Ordinal)) StartCoroutine(io.Audio.PlaySentence(sound, transform, volume, range));
            else if (Entity.HasFlag(32)) io.Audio.PlayOneShot(sound, transform.position, volume, range);
            else io.Audio.Loop(gameObject, sound, volume, range);
        }

        private void PlayMusic()
        {
            io.Audio?.PlayTrack((int)Entity.Number("health"));
            Remove();
        }

        private static float AudioRange(int attenuation) => attenuation switch
        {
            1 => 32f, 2 => 64f, 3 => 0f, _ => 15f
        };

        private IEnumerator Announce()
        {
            string sentence = GoldSrcAudio.Announcement(Entity);
            if (sentence.Length == 0 || !io.Audio) yield break;
            yield return new WaitForSeconds(UnityEngine.Random.Range(5f, 15f));
            while (IsOn && !Removed)
            {
                yield return io.Audio.PlaySentence(sentence, transform, Entity.Number("health", 10f) * .1f, 64f);
                if (sentence[0] == '!')
                {
                    IsOn = false;
                    yield break;
                }
                yield return new WaitForSeconds(UnityEngine.Random.Range(15f, 135f));
            }
        }

        private void StartMovingAudio() => io.Audio?.Loop(gameObject, moveSound, Mathf.Clamp01(Entity.Number("volume", 10f) * .1f));

        private void StopMovingAudio()
        {
            io.Audio?.StopLoop(gameObject);
            io.Audio?.PlayOneShot(stopSound, transform.position);
        }

        private void FireMortars(GameObject activator)
        {
            var bounds = collision ? collision.bounds : new Bounds(transform.position, Vector3.zero);
            float spread = Entity.Number("m_flSpread") * GoldSrcBsp.UnitsToMetres;
            int shells = Mathf.Clamp((int)Entity.Number("m_iCount", 1f), 1, 32);
            for (int i = 0; i < shells; i++)
            {
                float delay = 1f + i * .35f;
                var point = new Vector3(UnityEngine.Random.Range(bounds.min.x, bounds.max.x), bounds.max.y,
                    UnityEngine.Random.Range(bounds.min.z, bounds.max.z));
                if (Entity.Number("m_fControl") == 1f && activator)
                    point = new Vector3(activator.transform.position.x, bounds.max.y, activator.transform.position.z);
                point += new Vector3(UnityEngine.Random.Range(-spread, spread), 0f, UnityEngine.Random.Range(-spread, spread));
                io.Schedule(delay, () => { if (!Removed) GameBindings.Mortar(Entity, transform, point); });
            }
        }

        private void MakeNpc(GameObject activator)
        {
            int maximum = (int)Entity.Number("m_imaxlivechildren");
            if (count == 0 || (maximum > 0 && liveChildren >= maximum)) return;
            var child = io.SpawnNpc?.Invoke(Entity);
            if (!child) return;
            if (count > 0) count--;
            liveChildren++;
            child.OnDeath += _ => liveChildren = Mathf.Max(0, liveChildren - 1);
            io.Fire(this, activator, GoldSrcUse.Toggle);
        }

        private IEnumerator SpawnRepeatedly(GameObject activator)
        {
            while (IsOn && count != 0)
            {
                yield return new WaitForSeconds(Mathf.Max(.1f, Entity.Number("delay", 1f)));
                MakeNpc(activator);
            }
            IsOn = false;
        }

        internal bool TryUse(GameObject activator)
        {
            if (Removed || !CanUse || !io.IsUnlocked(Entity)) return false;
            if (Kind is "func_healthcharger" or "func_recharge")
            {
                if (Time.time < nextUse) return true;
                bool suit = Kind == "func_recharge";
                if (reservoir > 0f && GameBindings.Charge(suit, 1f, activator))
                {
                    reservoir--;
                    lastCharge = Time.time;
                    nextUse = Time.time + .1f;
                    if (!chargeSoundActive)
                    {
                        chargeSoundActive = true;
                        io.Audio?.PlayOneShot(suit ? "items/suitchargeok1.wav" : "items/medshot4.wav", transform.position);
                        io.Audio?.Loop(gameObject, suit ? "items/suitcharge1.wav" : "items/medcharge4.wav", .7f);
                    }
                }
                else if (Time.time >= nextChargeDenied && !chargeSoundActive)
                {
                    nextChargeDenied = Time.time + .6f;
                    io.Audio?.PlayOneShot(suit ? "items/suitchargeno1.wav" : "items/medshotno1.wav", transform.position);
                }
                return true;
            }
            if (Kind is "func_traincontrols" or "func_tankcontrols" or "func_vehiclecontrols")
                return GameBindings.TakeControl(activator, this, io.Find(Entity.Get("target")));
            else if (CanDrive)
                return GameBindings.TakeControl(activator, this, this);
            else if (IsDoor && !Entity.HasFlag(32)) Receive(GoldSrcUse.On, activator, null);
            else Receive(GoldSrcUse.Toggle, activator, null);
            return true;
        }

        internal bool TryOpenForMonster(GameObject monster) =>
            !Removed && !IsOn && !moving && IsDoor && !Entity.HasFlag(256) && TryUse(monster);

        internal static bool ApplyHit(Collider collider, float amount, GameObject activator) =>
            collider && collider.TryGetComponent<GoldSrcActor>(out var actor) && actor.Damage(amount, activator);

        internal void ApplySonicDamage(float amount, GameObject activator)
        {
            if (IsBreakable) Damage(amount, activator);
        }

        internal bool Damage(float amount, GameObject activator)
        {
            bool movingTarget = Kind == "func_guntarget" && IsOn;
            if (Removed || amount <= 0f || !(IsBreakable || movingTarget || (IsButton && Entity.Number("health") > 0f))) return false;
            if (IsBreakable && (Entity.HasFlag(1) || Entity.Number("material") == 7f)) return true;
            health -= amount;
            if (health > 0f) return true;
            if (movingTarget)
            {
                Receive(GoldSrcUse.Off, activator, null);
                io.Fire(this, activator, target: Entity.Get("message"));
            }
            else if (IsBreakable) Break(activator);
            else
            {
                health = Entity.Number("health");
                Receive(GoldSrcUse.On, activator, null);
            }
            return true;
        }

        private void Break(GameObject activator)
        {
            if (Removed) return;
            var bounds = collision ? collision.bounds : new Bounds(transform.position, Vector3.zero);
            if (Entity.Number("material") == 0f && io.Visuals)
            {
                Vector3 launch = activator && Entity.Get("explosion") == "1"
                    ? (bounds.center - activator.transform.position).normalized * (200f * GoldSrcBsp.UnitsToMetres) : Vector3.zero;
                io.Visuals.BreakGlass(bounds, launch);
            }
            string sound = (int)Entity.Number("material") switch
            {
                1 => "bustcrate", 2 or 6 => "bustmetal", 3 => "bustflesh", 4 => "bustconcrete", _ => "bustglass"
            };
            io.Audio?.PlayOneShot($"debris/{sound}{UnityEngine.Random.Range(1, 3)}.wav", bounds.center);
            if (collision) collision.enabled = false;
            FireOnce(activator);
        }

        private void FireOnce(GameObject activator)
        {
            Remove();
            io.Fire(this, activator);
        }

        private void FireMultiple(GameObject activator)
        {
            if (Time.time < nextUse) return;
            float interval = Entity.Number("wait", .2f);
            if (interval < 0f)
            {
                FireOnce(activator);
                return;
            }
            nextUse = Time.time + Mathf.Max(.05f, interval);
            io.Fire(this, activator);
        }

        private void SetWall(bool visible)
        {
            IsOn = visible;
            if (collision) collision.enabled = visible;
            foreach (var renderer in GetComponentsInChildren<Renderer>()) renderer.enabled = visible;
        }

        private void MakeBody(bool kinematic)
        {
            if (!collision) return;
            gameObject.isStatic = false;
            if (!kinematic && mesh)
            {
                var box = gameObject.AddComponent<BoxCollider>();
                Bounds bounds = mesh.sharedMesh.bounds;
                box.center = bounds.center;
                box.size = bounds.size;
                mesh.enabled = false;
                collision = box;
            }
            body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = kinematic;
            body.useGravity = !kinematic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            if (!kinematic)
            {
                body.mass = Mathf.Max(8f, collision.bounds.size.sqrMagnitude * 8f);
                body.constraints = RigidbodyConstraints.FreezeRotation;
            }
        }

        private void StartMove(bool toOpen, GameObject activator)
        {
            if (IsOn == toOpen) return;
            if (IsTrackLift)
            {
                var train = io.Find(Entity.Get("train"));
                var currentTrack = io.Find(Entity.Get(IsOn == Entity.HasFlag(8) ? "toptrack" : "bottomtrack"));
                if (train && train.collision && collision &&
                    (currentTrack && train.path == currentTrack || collision.bounds.Intersects(train.collision.bounds)))
                {
                    if (train.IsOn) train.Receive(GoldSrcUse.Off, activator, this);
                    liftedTrain = train;
                    liftOffset = Quaternion.Inverse(transform.localRotation) * (train.transform.localPosition - transform.localPosition);
                    liftRotation = Quaternion.Inverse(transform.localRotation) * train.transform.localRotation;
                }
            }
            IsOn = toOpen;
            moving = true;
            moverActivator = activator;
            if (motion != null) StopCoroutine(motion);
            if (!IsButton) StartMovingAudio();
            else if (toOpen) io.Audio?.PlayOneShot(GoldSrcAudio.ButtonSound((int)Entity.Number("sounds")), transform.position);
            motion = StartCoroutine(Move(toOpen));
        }

        private IEnumerator Move(bool toOpen)
        {
            yield return StepTo(toOpen ? open : home, toOpen ? opened : rest);
            if (!this || Removed) yield break;
            moving = false;
            StopMovingAudio();
            if (liftedTrain)
            {
                liftedTrain.path = io.Find(Entity.Get(toOpen == Entity.HasFlag(8) ? "toptrack" : "bottomtrack"));
                if (Kind == "func_trackautochange" || Entity.HasFlag(1)) liftedTrain.Receive(GoldSrcUse.On, moverActivator, this);
                liftedTrain = null;
            }
            if (toOpen) io.Fire(this, moverActivator);
            if (toOpen && wait >= 0f && !Entity.HasFlag(32))
            {
                yield return new WaitForSeconds(wait);
                if (IsOn) StartMove(false, moverActivator);
            }
        }

        private IEnumerator StepTo(Vector3 position, Quaternion rotation)
        {
            var startPos = transform.localPosition;
            var startRot = transform.localRotation;
            float angular = Quaternion.Angle(startRot, rotation) / speed;
            float linear = Vector3.Distance(startPos, position) / (speed * GoldSrcBsp.UnitsToMetres);
            float duration = Mathf.Max(.02f, angular, linear);
            float time = 0;
            while (time < duration)
            {
                yield return new WaitForFixedUpdate();
                float nextTime = Mathf.Min(duration, time + Time.fixedDeltaTime);
                float progress = IsTrain ? nextTime / duration : EaseEnds(nextTime / duration, Mathf.Clamp(.12f / duration, .025f, .2f));
                var platformPosition = Vector3.Lerp(startPos, position, progress);
                var platformRotation = Quaternion.Slerp(startRot, rotation, progress);
                if (IsTrain && !CanMoveTrainTo(platformPosition, platformRotation)) continue;
                time = nextTime;
                MovePose(platformPosition, platformRotation);
                if (liftedTrain)
                    liftedTrain.MovePose(platformPosition + platformRotation * liftOffset, platformRotation * liftRotation);
            }
            if (body) yield return new WaitForFixedUpdate();
        }

        private static float EaseEnds(float t, float duration)
        {
            if (t < duration) return t * t / (2f * duration * (1f - duration));
            if (t > 1f - duration) return 1f - (1f - t) * (1f - t) / (2f * duration * (1f - duration));
            return (t - duration * .5f) / (1f - duration);
        }

        private bool CanMoveTrainTo(Vector3 position, Quaternion rotation)
        {
            if (!collision || collision.isTrigger || !collision.enabled) return true;
            var parent = transform.parent;
            Vector3 frame = body ? body.position : transform.position;
            Quaternion current = body ? body.rotation : transform.rotation;
            Vector3 next = parent ? parent.TransformPoint(position) : position;
            Quaternion facing = parent ? parent.rotation * rotation : rotation;
            Bounds local = mesh ? mesh.sharedMesh.bounds : collision is BoxCollider box ? new Bounds(box.center, box.size) : default;
            if (local.size == Vector3.zero) return true;
            Vector3 scale = transform.lossyScale;
            var center = Vector3.Scale(local.center, scale);
            Vector3 from = frame + current * center;
            Vector3 offset = next + facing * center - from;
            float distance = offset.magnitude;
            if (distance < .0001f) return true;
            moverHits ??= new RaycastHit[24];
            var direction = offset / distance;
            float clearance = Mathf.Clamp(Mathf.Abs(local.extents.z * scale.z) * .35f, .08f, .4f);
            int count = UsesSteppedTrainControls
                ? Physics.SphereCastNonAlloc(from, clearance, direction, moverHits, distance + .35f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                : Physics.BoxCastNonAlloc(from, Vector3.Scale(local.extents, scale) * .88f, direction, moverHits, facing,
                    distance + .01f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = moverHits[i];
                if (!hit.collider || hit.collider == collision || hit.distance <= .001f ||
                    !hit.collider.transform.IsChildOf(io.transform) || Vector3.Dot(hit.normal, direction) > -.15f) continue;
                if (hit.collider.TryGetComponent<GoldSrcActor>(out var actor) &&
                    (actor.IsTrain || actor.IsPlatform || actor.Kind == "func_rotating")) continue;
                RouteBlocker = hit.collider;
                return false;
            }
            RouteBlocker = null;
            return true;
        }

        private void MovePose(Vector3 position, Quaternion rotation)
        {
            if (!body)
            {
                transform.SetLocalPositionAndRotation(position, rotation);
                return;
            }
            var parent = transform.parent;
            body.MovePosition(parent ? parent.TransformPoint(position) : position);
            body.MoveRotation(parent ? parent.rotation * rotation : rotation);
        }

        private void AlignWithPath(GoldSrcActor waypoint, bool instant)
        {
            var position = PathPosition(waypoint);
            if (instant) transform.localPosition = position;
            else open = position;
        }

        private Vector3 PathPosition(GoldSrcActor waypoint)
        {
            if (!waypoint.Entity.TryGetOrigin(out var raw)) return transform.localPosition;
            var position = GoldSrcBsp.ToWorld(raw);
            if (Kind == "func_train")
            {
                var center = mesh ? mesh.sharedMesh.bounds.center : collision is BoxCollider box ? box.center : Vector3.zero;
                position -= rest * center;
            }
            if (Kind == "func_tracktrain") position += Vector3.up * Entity.Number("height") * GoldSrcBsp.UnitsToMetres;
            return position;
        }

        private IEnumerator FollowPath(GameObject activator)
        {
            while (IsOn && path)
            {
                var next = NextWaypoint(path);
                if (!next)
                {
                    IsOn = false;
                    motion = null;
                    StopMovingAudio();
                    if (IsTrackTrain) io.Send(path.Entity.Get("netname"), GoldSrcUse.Toggle, gameObject, this);
                    yield break;
                }
                AlignWithPath(next, false);
                if (IsTrackTrain) yield return TrackSegment(next);
                else if (next.Kind == "path_corner" && next.Entity.HasFlag(2))
                {
                    MovePose(open, WaypointRotation(path, next));
                    yield return new WaitForFixedUpdate();
                }
                else yield return StepTo(open, WaypointRotation(path, next));
                previousWaypoint = path;
                path = next;
                PassWaypoint(path, activator);
                float pause = path.Entity.Number("wait");
                if (pause < 0f || path.Kind == "path_corner" && path.Entity.HasFlag(1)) break;
                if (pause > 0f) yield return new WaitForSeconds(pause);
            }
            IsOn = false;
            motion = null;
            StopMovingAudio();
        }

        private GoldSrcActor NextWaypoint(GoldSrcActor node)
        {
            string alternate = node.Entity.Get("altpath");
            var next = io.Find(node.Kind == "path_track" && !node.IsOn && !node.Entity.HasFlag(4) && alternate.Length > 0
                ? alternate : node.Entity.Get("target"));
            return next && next.Kind == "path_track" && !next.IsOn && next.Entity.Get("altpath").Length == 0 ? null : next;
        }

        private IEnumerator TrackSegment(GoldSrcActor next)
        {
            float rate = (scriptedRailSpeed > 0f ? scriptedRailSpeed : speed) * GoldSrcBsp.UnitsToMetres;
            var parent = transform.parent;
            while (true)
            {
                yield return new WaitForFixedUpdate();
                var current = body && parent ? parent.InverseTransformPoint(body.position) : transform.localPosition;
                if ((current - open).sqrMagnitude <= .000004f) yield break;
                var position = Vector3.MoveTowards(current, open, rate * Time.fixedDeltaTime);
                var rotation = TrackFacing(position, next);
                if (CanMoveTrainTo(position, rotation)) MovePose(position, rotation);
            }
        }

        private Quaternion TrackFacing(Vector3 position, GoldSrcActor next)
        {
            float remaining = Mathf.Max(8f, Entity.Number("wheels", 100f)) * GoldSrcBsp.UnitsToMetres;
            Vector3 point = position;
            for (int i = 0; i < 16 && next; i++)
            {
                var waypoint = PathPosition(next);
                float length = Vector3.Distance(point, waypoint);
                if (length > remaining) { point = Vector3.MoveTowards(point, waypoint, remaining); break; }
                remaining -= length;
                point = waypoint;
                next = NextWaypoint(next);
            }
            var direction = point - position;
            if (Entity.HasFlag(1)) direction.y = 0f;
            if (direction.sqrMagnitude < .0001f || Vector3.Cross(direction, Vector3.up).sqrMagnitude < .0001f)
                return transform.localRotation;
            var target = Quaternion.LookRotation(direction) * Quaternion.AngleAxis(90f, Vector3.up);
            return Quaternion.Slerp(transform.localRotation, target, 1f - Mathf.Exp(-12f * Time.fixedDeltaTime));
        }

        internal void SetPlayerControlled(bool controlled)
        {
            playerControlled = controlled;
            if (UsesSteppedTrainControls)
            {
                if (!controlled || motion == null || !IsOn) return;
                StopCoroutine(motion);
                motion = null;
                float startSpeed = scriptedRailSpeed;
                railThrottle = startSpeed > 0f ? Mathf.Clamp01(startSpeed / speed) : 1f;
                moving = true;
                return;
            }
            if (!CanDrive) return;
            if (motion != null) StopCoroutine(motion);
            motion = null;
            IsOn = false;
            manualDestination = null;
            if (controlled) StopMovingAudio();
            else if (moving) StopMovingAudio();
            moving = false;
        }

        internal void Drive(Vector2 input, GameObject driver, float deltaTime)
        {
            if (!playerControlled || !body) return;
            float throttle = Mathf.Abs(input.y) >= .18f ? input.y : 0f;
            if (UsesSteppedTrainControls)
            {
                if (throttle == 0f || !CanDrive) return;
                railThrottle = Mathf.Clamp(railThrottle + Mathf.Sign(throttle) * .25f, Entity.HasFlag(4) ? 0f : -1f, 1f);
                railDriver = driver;
                IsOn = railThrottle != 0f;
                if (!IsOn && moving)
                {
                    StopMovingAudio();
                    moving = false;
                }
                return;
            }
            DriveAlongPath(input.x, throttle, driver, deltaTime);
        }

        private void DriveAlongPath(float steering, float throttle, GameObject driver, float deltaTime)
        {
            if ((throttle != 0f) != moving)
            {
                moving = throttle != 0f;
                if (moving) StartMovingAudio();
                else StopMovingAudio();
            }
            if (!path)
            {
                if (Kind != "func_vehicle") return;
                var turn = transform.localRotation * Quaternion.Euler(0f, steering * 55f * deltaTime, 0f);
                var vehiclePosition = transform.localPosition + turn * Vector3.forward * (throttle * speed * GoldSrcBsp.UnitsToMetres * deltaTime);
                if (CanMoveTrainTo(vehiclePosition, turn)) MovePose(vehiclePosition, turn);
                return;
            }
            if (throttle == 0f) return;
            bool backward = throttle < 0f;
            if (manualDestination && backward != reversing)
                (path, manualDestination) = (manualDestination, path);
            reversing = backward;
            if (!manualDestination)
            {
                if (!backward) manualDestination = NextWaypoint(path);
                else
                {
                    if (previousWaypoint && NextWaypoint(previousWaypoint) == path) manualDestination = previousWaypoint;
                    else foreach (var actor in io.Actors)
                        if (actor && !actor.Removed && actor.Entity.ClassName is "path_track" or "path_corner" &&
                            NextWaypoint(actor) == path) { manualDestination = actor; break; }
                }
            }
            if (!manualDestination)
            {
                if (UsesSteppedTrainControls)
                {
                    railThrottle = 0f;
                    IsOn = moving = false;
                    StopMovingAudio();
                    io.Send(path.Entity.Get("netname"), GoldSrcUse.Toggle, gameObject, this);
                }
                return;
            }
            AlignWithPath(manualDestination, false);
            var newPosition = Vector3.MoveTowards(transform.localPosition, open,
                speed * GoldSrcBsp.UnitsToMetres * Mathf.Abs(throttle) * deltaTime);
            var desired = !backward && IsTrackTrain ? TrackFacing(newPosition, manualDestination) :
                Quaternion.RotateTowards(transform.localRotation,
                    backward ? WaypointRotation(manualDestination, path) : WaypointRotation(path, manualDestination), 100f * deltaTime);
            if (!CanMoveTrainTo(newPosition, desired)) return;
            MovePose(newPosition, desired);
            if ((newPosition - open).sqrMagnitude > .000001f) return;
            var passed = backward && UsesSteppedTrainControls ? path : manualDestination;
            previousWaypoint = path;
            path = manualDestination;
            manualDestination = null;
            PassWaypoint(passed, driver);
        }

        private void PassWaypoint(GoldSrcActor waypoint, GameObject activator)
        {
            string target = waypoint.Entity.Get("message");
            bool track = waypoint.Entity.ClassName == "path_track";
            if (track && waypoint.Entity.HasFlag(8)) railControlsDisabled = true;
            if (track && !CanDrive && waypoint.Entity.Number("speed") > 0f) scriptedRailSpeed = waypoint.Entity.Number("speed");
            if (waypoint.Entity.HasFlag(track ? 2 : 4)) waypoint.Entity["message"] = "";
            io.Send(target, GoldSrcUse.Toggle, activator, this);
        }

        private Quaternion WaypointRotation(GoldSrcActor from, GoldSrcActor to)
        {
            if (!IsTrackTrain)
                return to.Entity.TryGetBrushRotation(out var rotation) ? rotation : transform.localRotation;
            if (!from.Entity.TryGetOrigin(out var start) || !to.Entity.TryGetOrigin(out var end)) return transform.localRotation;
            var direction = GoldSrcBsp.ToWorld(end - start);
            if (Entity.HasFlag(1)) direction.y = 0f;
            if (direction.sqrMagnitude < .000001f || Vector3.Cross(direction, Vector3.up).sqrMagnitude < .000001f)
                return transform.localRotation;
            return Quaternion.LookRotation(direction, Vector3.up) * Quaternion.AngleAxis(90f, Vector3.up);
        }

        private void FixedUpdate()
        {
            if (chargeSoundActive && Time.time - lastCharge > .22f)
            {
                chargeSoundActive = false;
                io.Audio?.StopLoop(gameObject);
            }
            if (Entity == null) return;
            if (railThrottle != 0f && body)
                DriveAlongPath(0f, railThrottle, railDriver ? railDriver : gameObject, Time.fixedDeltaTime);
            if (IsTank && (IsOn || playerControlled)) UpdateTank();
            if (!IsOn || playerControlled) return;
            if (hasNpc) CheckNpcCondition();
            if (!body) return;
            if (Kind == "func_rotating")
                body.MoveRotation(body.rotation * Quaternion.AngleAxis((Entity.HasFlag(2) ? speed : -speed) * Time.fixedDeltaTime, axis));
            if (Kind == "func_pendulum")
                body.MoveRotation(rest * Quaternion.AngleAxis(Mathf.Sin(Time.time * speed * .02f) * Entity.Number("distance", 90f), axis));
        }

        private void UpdateTank()
        {
            if (!GameBindings.TryTankAim(this, playerControlled, out var direction, out var driver, out bool fire)) return;
            var parent = transform.parent;
            var localDirection = parent ? parent.InverseTransformDirection(direction) : direction;
            var rotation = GoldSrcWeapons.Aim(Entity, rest, transform.localRotation, localDirection, Time.fixedDeltaTime);
            MovePose(transform.localPosition, rotation);
            if (!fire || Time.time < nextUse) return;
            var worldRotation = parent ? parent.rotation * rotation : rotation;
            if (GameBindings.FireTank(Entity, transform, worldRotation, driver))
            {
                nextUse = Time.time + 1f / Mathf.Clamp(Entity.Number("firerate", 1f), .1f, 20f);
                io.Fire(this, driver);
            }
        }

        private void OnCollisionEnter(Collision value)
        {
            if (Entity == null || Removed) return;
            var actor = value.collider.gameObject;
            if (!GameBindings.IsPlayer(actor)) return;
            if (CanUse && ((IsDoor && !Entity.HasFlag(256)) || (IsButton && Entity.HasFlag(256)))) TryUse(actor);
            if (IsPlatform) Receive(GoldSrcUse.On, actor, null);
            if (IsBreakable && Entity.HasFlag(2)) Break(actor);
        }

        private void OnCollisionStay(Collision value)
        {
            if (Entity == null || Removed) return;
            var obj = value.collider.gameObject;
            if (Kind == "func_conveyor" && IsOn)
                GameBindings.Push(obj, (Entity.Rotation * Vector3.forward) * speed * GoldSrcBsp.UnitsToMetres);
            if (IsDoor && !IsOn && moving && GameBindings.IsPlayer(obj) && wait >= 0)
                StartMove(true, obj);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (Entity == null || Removed || !io.IsUnlocked(Entity)) return;
            var activator = other.gameObject;
            bool player = GameBindings.IsPlayer(activator);
            if (player) return;
            var monster = other.GetComponentInParent<GNPC>();
            if (!monster || (!Entity.HasFlag(1) && Kind != "trigger_monsterjump")) return;
            EnterVolume(activator, false, monster);
        }

        internal void PlayerEnter(GameObject player)
        {
            if (Entity != null && !Removed && io.IsUnlocked(Entity)) EnterVolume(player, true, null);
        }

        private void EnterVolume(GameObject activator, bool player, GNPC monster)
        {
            switch (Kind)
            {
                case "trigger_once":
                    if (!player || !Entity.HasFlag(2)) FireOnce(activator);
                    break;
                case "trigger_multiple":
                    if (!player || !Entity.HasFlag(2)) FireMultiple(activator);
                    break;
                case "trigger_changelevel":
                    if (player && !Entity.HasFlag(2)) io.RequestLevelChange(this);
                    break;
                case "trigger_cdaudio":
                case "target_cdaudio":
                    if (player) PlayMusic();
                    break;
                case "trigger_teleport":
                    var destination = io.Find(Entity.Get("target"));
                    if (IsOn && destination && destination.Entity.TryGetOrigin(out var position))
                        GameBindings.Teleport(activator, GoldSrcBsp.ToWorld(position), destination.Entity.Rotation);
                    break;
                case "trigger_gravity":
                    if (IsOn) GameBindings.Gravity(activator, Entity.Number("gravity", 1f));
                    break;
                case "trigger_monsterjump":
                    if (monster) GameBindings.Push(activator, ((Entity.Rotation * Vector3.forward) * Entity.Number("speed", 200f) +
                        Vector3.up * Entity.Number("height", 150f)) * GoldSrcBsp.UnitsToMetres);
                    break;
                case "trigger_autosave": FireOnce(activator); break;
                default:
                    if (Kind.StartsWith("weapon_", StringComparison.Ordinal) || Kind.StartsWith("item_", StringComparison.Ordinal) ||
                        Kind.StartsWith("ammo_", StringComparison.Ordinal))
                        if (GameBindings.Pickup(Entity, transform, activator)) FireOnce(activator);
                    break;
            }
        }

        internal void PlayerStay(GameObject player)
        {
            if (!IsOn || Removed || !io.IsUnlocked(Entity)) return;
            if (Kind == "trigger_multiple" && !Entity.HasFlag(2)) FireMultiple(player);
            if (Kind == "trigger_hurt" && Time.time >= nextDamage)
            {
                nextDamage = Time.time + .5f;
                GameBindings.Hurt(player, Entity.Number("dmg") * .5f);
                io.Fire(this, player);
            }
            if (Kind == "trigger_push")
                GameBindings.Push(player, Entity.Rotation * Vector3.forward * Entity.Number("speed", 100f) * GoldSrcBsp.UnitsToMetres);
        }
    }
}
