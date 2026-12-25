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
using System.Globalization;
using System.Linq;
using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO : MonoBehaviour
    {
        internal sealed class Actor
        {
            internal SourceBsp.Entity Entity;
            internal Objects.NpcPath Path;
            internal Actor PathSchedule;
            internal bool Stripped;
            internal MapSprite Sprite;
            internal Rope Cable;
            internal bool ShadowsDisabled;
            internal SourceSpotlight Spotlight;
            internal SourceFire Fire;
            internal SparkFx Spark;
            internal BeamFx Beam;
            internal GlowFx Glow;
            internal SteamFx Steam;
            internal AutoSaveFx AutoSave;
            internal SmokeFx Smoke;
            internal GunfireFx Gunfire;
            internal ControlFx Control;
            internal ConstraintFx Constraint;
            internal TeslaFx Tesla;
            internal Logic Logic;
            internal float LodDistance;
            internal float BreakHealth = -1f;
            internal MapEntity Pickup;
            internal GameObject Object;
            internal GNPC Npc;
            internal bool Enabled, Removed, Locked, Open, TemplateOnly;
            internal float Value, NextTick;
            internal bool WaitForScript, WaitForSight;
            internal int Sleep;
            internal Transform LastEnemy;
            internal bool EnemyInSight;
            internal float LastHealth;
            internal float SpawnHealth;
            internal Vector3 Home, Travel;
            internal Quaternion Rest, OpenRotation;
            internal Coroutine Motion;
            internal Coroutine MaterialMotion;
            internal int TextureFrame;
            internal float CompareValue;
            internal List<Actor> BranchListeners;
            internal List<Actor> Branches;
            internal string BranchResult;
            internal int OutputGeneration;
            internal float RelayReadyAt;
            internal Dictionary<object, int> CompareInputs;
            internal Coroutine PendingComparison;
            internal Actor Track;
            internal AudioSource Sound;
            internal SourceDynamicLighting.Emitter Light;
            internal int Spawned, Children;
            internal Actor DamageFilter;
            internal Vector3 BaseScale = Vector3.one;
            internal bool Broken, Ignited, Commandable = true, Patrolling;
            internal readonly HashSet<GameObject> Contacts = new();
            internal readonly List<Connection> Outputs = new();
        }

        internal sealed class Connection
        {
            internal string Event, Target, Input, Parameter;
            internal float Delay;
            internal int Times;
        }

        private readonly Dictionary<string, List<Actor>> targets = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<Actor> timers = new();
        private readonly List<Actor> hurters = new();
        private readonly Dictionary<string, int> globalCounters = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<Actor> rotators = new();
        private readonly List<Actor> actors = new();
        private readonly Dictionary<Collider, Actor> usable = new();
        private readonly List<(Collider[] Volumes, Actor Actor)> playerVolumes = new();
        private readonly HashSet<Actor> touching = new();
        private int depth, deliveries;
        internal int Count => actors.Count;
        internal SourceToneMap ToneMap { get; } = new();
        internal Func<SourceBsp.Entity, GNPC> CreateNpc;
        internal Action<Rigidbody> RegisterPhysicsObject;
        internal SourceWaterPhysics WaterPhysics;
        private Func<string, AudioClip> loadSound;
        private Action<SourceBsp.Entity, string> setLight;
        private Action<SourceBsp.Entity, int> setPropSkin;
        private Action<SourceBsp.Entity, string> setPropModel;
        private Func<SourceBsp.Entity, string, string, bool> setFog;
        private SourceDynamicLighting dynamicLights;
        private bool noBakedLighting;
        internal Func<SourceBsp.Entity, bool> ChangeLevel;

        // gordon stays a nobody when you walk through a level change.
        internal Dictionary<string, int> SaveGlobals() => new(globals);
        internal void CarryGlobals(Dictionary<string, int> saved)
        {
            foreach (var (name, state) in saved) globals[name] = state;
        }

        private SourceBsp vis;
        private bool InPlayerPvs(Vector3 position) =>
            Camera.main is var eye && eye && (vis == null || vis.InPvs(eye.transform.position, position));

        internal static bool IsMover(string kind) => kind is "func_door" or "func_door_rotating" or
            "func_movelinear" or "func_button" or "func_rot_button" or "func_rotating" or "func_tracktrain" or "func_tanktrain" or
            "prop_door_rotating" or "momentary_door" or "momentary_rot_button" or "func_plat" or "func_platrot" or "func_train";

        private Studio.StudioModelAnims mapAnims;

        internal void Bind(SourceBsp bsp, SourceGeometry geometry)
        {
            WaterPhysics = geometry.WaterPhysics;
            Studio.StudioAssets.MapAnims = mapAnims = new Studio.StudioModelAnims(geometry.VisualContent.Read);
            helicopterModels = bsp.Models;
            SourceMapSpeech.Map = bsp.MapName;
            SourceMapSpeech.Globals = globals;
            BindAudio(() => geometry.VisualContent.Soundscapes(bsp.MapName), geometry.LoadSound, geometry.SoundScript);
            loadScene = geometry.LoadScene;
            setLight = geometry.SetBakedLight;
            setPropSkin = geometry.SetPropSkin;
            setPropModel = geometry.SetPropModel;
            setTextureFrame = geometry.SetTextureFrame;
            setMaterialVar = geometry.SetMaterialVar;
            setFog = geometry.SetFog;
            noBakedLighting = bsp.Lighting.Length == 0;
            if (bsp.Entities.Any(entity => SourceDynamicLighting.Supports(entity.Kind, noBakedLighting)))
                dynamicLights = gameObject.AddComponent<SourceDynamicLighting>();
            foreach (var entity in bsp.Entities)
            {
                if (entity.Kind is "worldspawn" or "sky_camera") continue;
                geometry.Props.TryGetValue(entity, out var obj);
                if (entity.Keys.Get("model").StartsWith("*") &&
                    int.TryParse(entity.Keys.Get("model").Substring(1), out int model))
                    geometry.Brushes.TryGetValue(model, out obj);
                Add(entity, obj);
            }
            foreach (var actor in actors)
                BindParent(actor, actor.Entity.Keys.Get("parentname"));
            BindTracks();
            foreach (var actor in actors)
                if (IsTrackTrain(actor.Entity.Kind)) PlaceTrain(actor);
            BindTemplates();
            visualGeometry = geometry;
            vis = bsp;
            mapBsp = bsp;
            BindVisuals(actors);
            foreach (var actor in actors)
                if (!actor.TemplateOnly) ApplyMoverStart(actor);
            BindBranchListeners(actors);
            BindCollision();
            BindLadders();
            ActivateLogicNavigation(actors);
        }

        internal Actor Add(SourceBsp.Entity entity, GameObject obj = null)
        {
            if (!obj)
            {
                obj = new GameObject(entity.Kind);
                obj.transform.SetParent(transform, false);
                obj.transform.SetPositionAndRotation(entity.Position, entity.Keys.Rotation);
            }
            var actor = new Actor
            {
                Entity = entity, Object = obj, Enabled = entity.Keys.Number("StartDisabled") == 0,
                Locked = entity.Kind is "func_door" or "func_door_rotating" or "prop_door_rotating" && entity.Keys.HasFlag(2048),
                ShadowsDisabled = entity.Keys.Number("disableshadows") != 0,
                BaseScale = obj.transform.localScale,
                Home = obj.transform.localPosition, Rest = obj.transform.localRotation,
                Value = entity.Keys.Number("startvalue", entity.Keys.Number("InitialValue")), OpenRotation = obj.transform.localRotation,
                CompareValue = entity.Keys.Number("CompareValue")
            };
            if (IsNpcKind(entity.Kind) && entity.HasFlag(2048) && !IsMakerKind(entity.Kind))
                actor.TemplateOnly = true;
            actors.Add(actor);
            string name = entity.Keys.Get("targetname");
            if (name.Length > 0)
            {
                if (!targets.TryGetValue(name, out var list)) targets.Add(name, list = new List<Actor>());
                list.Add(actor);
            }
            foreach (var (output, text) in entity.Outputs)
            {
                string[] parts = text.Split(text.Contains('\x1b') ? '\x1b' : ',');
                if (parts.Length < 5 || string.IsNullOrWhiteSpace(parts[0]) || string.IsNullOrWhiteSpace(parts[1])) continue;
                float.TryParse(parts[^2], NumberStyles.Float, CultureInfo.InvariantCulture, out float delay);
                if (!int.TryParse(parts[^1], out int times)) times = -1;
                actor.Outputs.Add(new Connection
                {
                    Event = output, Target = parts[0], Input = parts[1], Parameter = string.Join(",", parts, 2, parts.Length - 4),
                    Delay = float.IsFinite(delay) ? Mathf.Clamp(delay, 0f, 3600f) : 0f, Times = times
                });
            }
            string kind = entity.Kind;
            if (dynamicLights && SourceDynamicLighting.Supports(kind, noBakedLighting)) actor.Light = dynamicLights.Add(entity, obj.transform);
            if (kind == "logic_timer") { timers.Add(actor); ResetTimer(actor); }
            if (kind == "func_rotating")
            {
                actor.Enabled = entity.Keys.HasFlag(1);
                rotators.Add(actor);
            }
            if (IsMover(kind)) ConfigureMover(actor);
            if (kind == "func_clip_vphysics" && obj.TryGetComponent<SourceCollision>(out var clip))
                clip.FilterName = entity.Keys.Get("filtername");
            if (kind is "func_brush" or "func_monitor" or "func_clip_vphysics" or "prop_dynamic" or "prop_dynamic_override" or "func_wall_toggle" or "func_breakable_surf")
                ApplyVisibility(actor);
            if ((kind is "prop_physics" or "prop_physics_multiplayer" or "prop_physics_override" or
                "prop_physics_respawnable" or "func_physbox" or "func_physbox_multiplayer" or
                "item_item_crate" or "item_ammo_crate") &&
                (obj.GetComponent<MeshFilter>() || obj.GetComponent<Collider>()))
            {
                if (!obj.TryGetComponent<Rigidbody>(out var body)) body = obj.AddComponent<Rigidbody>();
                body.isKinematic = entity.HasFlag(kind.StartsWith("func_", StringComparison.Ordinal) ? 32768u : 8u);
                float mass = entity.Keys.Number("massoverride");
                if (mass > 0f) body.mass = mass;
                WaterPhysics?.Configure(body, entity);
                Steady(body);
                RegisterPhysicsObject?.Invoke(body);
                ConfigureRest(actor, body);
            }
            WorldEntityInit(actor);
            AddPickup(actor);
            var collider = obj.GetComponent<Collider>();
            if (collider)
            {
                if (kind.StartsWith("trigger_", StringComparison.Ordinal) ||
                    (kind is "func_door" or "func_door_rotating") && !entity.Keys.HasFlag(256))
                {
                    var volumes = obj.GetComponents<Collider>();
                    playerVolumes.Add((volumes, actor));
                    if (IsTrigger(actor))
                    {
                        GoldSrcEntityIO.AssignPlayerTriggerLayer(obj);
                        foreach (var volume in volumes) { volume.isTrigger = true; volume.enabled = actor.Enabled; }
                        obj.AddComponent<SourceTriggerContact>().Bind(this, actor);
                    }
                }
                if (kind is "func_button" or "func_rot_button" or "func_door" or "func_door_rotating" or
                    "prop_door_rotating" or "momentary_door" or "momentary_rot_button")
                    foreach (var part in obj.GetComponents<Collider>()) usable[part] = actor;
            }
            ApplyNewNavigationTarget(actor);
            BindLogic(actor);
            return actor;
        }

        internal void StartMap()
        {
            ListenForWeapons(true);
            ActivateLogicNavigation(actors);
            BindDarknessSight();
            ActivateRagdolls(actors.ToArray());
            foreach (var actor in actors) IndexLinkNode(actor);
            ActivateNodeLinks(actors);
            BindPathCorners();
            var controller = actors.FirstOrDefault(actor => actor.Entity.Kind == "env_tonemap_controller" &&
                actor.Entity.Keys.HasFlag(1)) ?? actors.FirstOrDefault(actor => actor.Entity.Kind == "env_tonemap_controller");
            if (controller != null)
                ToneMap.Initialize(controller.Entity.Keys.Number("tonemapscale"));
            foreach (var actor in actors.ToArray())
            {
                if (!actor.TemplateOnly && (IsNpcKind(actor.Entity.Kind) || IsStoryActor(actor.Entity)) &&
                    !IsMakerKind(actor.Entity.Kind) && !actor.Entity.HasFlag(2048))
                    SpawnNpc(actor);
            }
            // first, or they'd miss everything that starts out noisy.
            ActivateMicrophones();
            ActivateLogic(actors);
            ConnectConstraints();
            ActivateShadows(actors, visualGeometry);
            ActivateSoundscapes(actors);
            StartMapScripts();
            StartGoalEntities();
            StartMakers();
            StartTrains();
            Unearth();
            RestAgain();
            foreach (var actor in actors.ToArray())
                if (!actor.TemplateOnly && !actor.Removed && actor.Fire != null) ActivateFire(actor);
            foreach (var actor in actors.ToArray()) StartRelay(actor);
            foreach (var actor in actors.ToArray())
                if (!actor.TemplateOnly && actor.Entity.Kind == "logic_auto" && actor.Enabled)
                {
                    Fire(actor, "OnMapSpawn", actor.Object);
                    Fire(actor, "OnNewGame", actor.Object);
                }
        }

        private void SpawnNpc(Actor actor)
        {
            if (IsEnemyFinder(actor.Entity.Kind))
            {
                BindEnemyFinder(actor);
                return;
            }
            if (actor.Npc || actor.Logic is Mob || CreateNpc == null || IsHelicopterZone(actor.Entity.Kind)) return;
            actor.Npc = CreateNpc(actor.Entity);
            if (!actor.Npc) return;
            if (IsStoryActor(actor.Entity)) ReplaceModel(actor);
            FilterContacts(actor.Npc.gameObject, SourceMask.Npc);
            BindNpc(actor);
            if (IsMineKind(actor.Entity.Kind)) SourceGameHooks.OnMinePulledUp(actor.Npc, () => Fire(actor, "OnPulledUp", actor.Object));
            if (shadowControls.Count > 0) casters.Add(new Caster { Actor = actor });
            actor.Npc.OnDeath += npc => Fire(actor, "OnDeath", npc.gameObject);
            Fire(actor, "OnSpawn", actor.Npc.gameObject);
        }

        internal IReadOnlyList<Actor> Actors => actors;

        internal Actor Find(string name) => targets.TryGetValue(name, out var found) ?
            found.FirstOrDefault(actor => !actor.Removed && !actor.TemplateOnly && actor.Object) : null;

        internal void Fire(Actor from, string output, GameObject activator, string value = "", GameObject caller = null)
        {
            if (depth == 0) deliveries = 0;
            if (depth >= 48 || deliveries >= 768) return;
            depth++;
            try
            {
                foreach (var connection in from.Outputs)
                {
                    if (!connection.Event.Equals(output, StringComparison.OrdinalIgnoreCase) || connection.Times == 0 || ++deliveries > 768)
                        continue;
                    if (connection.Times > 0) connection.Times--;
                    string parameter = connection.Parameter.Length == 0 ? value : connection.Parameter;
                    if (connection.Delay > 0) StartCoroutine(DeliverLater(connection, parameter, from, activator, caller, from.OutputGeneration));
                    else Deliver(connection, parameter, from, activator, caller);
                }
            }
            finally { depth--; }
        }

        private IEnumerator DeliverLater(Connection connection, string parameter, Actor from, GameObject activator, GameObject caller, int generation)
        {
            yield return new WaitForSeconds(connection.Delay);
            if (generation == from.OutputGeneration) Deliver(connection, parameter, from, activator, caller);
        }

        private void Deliver(Connection connection, string parameter, Actor from, GameObject activator, GameObject caller = null)
        {
            if (connection.Target.Equals("!self", StringComparison.OrdinalIgnoreCase))
                Input(from, connection.Input, parameter, activator, connection, caller ? caller : from.Object);
            else if (connection.Target.Equals("!caller", StringComparison.OrdinalIgnoreCase))
            {
                var target = caller ? actors.FirstOrDefault(actor => actor.Object == caller || actor.Npc && actor.Npc.gameObject == caller) : null;
                Input(target ?? from, connection.Input, parameter, activator, connection, caller ? caller : from.Object);
            }
            else if (connection.Target.Equals("!activator", StringComparison.OrdinalIgnoreCase))
            {
                var target = actors.FirstOrDefault(actor => actor.Object == activator || actor.Npc && actor.Npc.gameObject == activator);
                if (target != null) Input(target, connection.Input, parameter, activator, connection, caller ? caller : from.Object);
            }
            else if (targets.TryGetValue(connection.Target, out var named))
            {
                HashSet<int> lightStyles = connection.Input.Equals("Toggle", StringComparison.OrdinalIgnoreCase) ? new() : null;
                foreach (var actor in named.ToArray())
                {
                    if (lightStyles != null && (actor.Entity.Kind is "light" or "light_spot" or "light_environment") &&
                        !actor.Removed && actor.Entity.Keys.Number("style") is >= 32 and < 255 &&
                        !lightStyles.Add((int)actor.Entity.Keys.Number("style"))) continue;
                    Input(actor, connection.Input, parameter, activator, connection, caller ? caller : from.Object);
                }
            }
            else if (connection.Target.EndsWith("*"))
            {
                string prefix = connection.Target.Substring(0, connection.Target.Length - 1);
                foreach (var group in targets.ToArray())
                    if (group.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        foreach (var actor in group.Value.ToArray()) Input(actor, connection.Input, parameter, activator, connection, caller ? caller : from.Object);
            }
        }

        private Actor PropDoor(Collider hit) => !hit ? null : actors.Find(actor => actor.Entity.Kind == "prop_door_rotating" &&
            !actor.Removed && actor.Object && hit.transform.IsChildOf(actor.Object.transform));

        internal bool NpcDoor(Collider hit) => PropDoor(hit) is { Locked: false };

        internal bool NpcOpenDoor(Collider hit, GNPC npc)
        {
            if (PropDoor(hit) is not { Locked: false } door) return false;
            if (!door.Open) Input(door, "Open", "", npc.gameObject);
            return true;
        }

        // ent_fire, for the test robot.
        internal int FireNamed(string name, string input, string parameter)
        {
            int hits = 0;
            foreach (var actor in actors.ToArray())
                if (Match(name, actor.Entity.Keys.Get("targetname")) || Match(name, actor.Entity.Kind))
                {
                    Input(actor, input, parameter, null);
                    hits++;
                }
            return hits;
        }

        internal void Input(Actor actor, string command, string parameter, GameObject activator, Connection source = null, GameObject caller = null)
        {
            if (actor.Removed || actor.TemplateOnly || !actor.Object) return;
            string kind = actor.Entity.Kind;
            string input = command.Trim().ToLowerInvariant();
            if (actor.Logic?.Input(input, parameter, activator, caller) == true) return;
            if (IsTrigger(actor) && TriggerInput(actor, input, parameter, activator)) return;
            if (SceneInput(actor, input, parameter, activator)) return;
            if (GoalEntityInput(actor, input, parameter, activator)) return;
            if (TrainInput(actor, input, parameter)) return;
            if (RagdollInput(actor, input, parameter, activator)) return;
            if (PathInput(actor, input, parameter, activator)) return;
            if (ViewControlInput(actor, input, parameter, activator)) return;
            if (MakerInput(actor, input, parameter, activator)) return;
            if (MapScriptInput(actor, input, parameter, activator)) return;
            if (TemplateInput(actor, input, parameter, activator)) return;
            if (MaterialInput(actor, input, parameter)) return;
            if (ChargerInput(actor, input, activator)) return;
            if (BullseyeInput(actor, input, activator)) return;
            if (ExplosionInput(actor, input, activator)) return;
            if (PhysExplosionInput(actor, input, activator)) return;
            if (SparkInput(actor, input)) return;
            if (BeamInput(actor, input)) return;
            if (GlowInput(actor, input, parameter)) return;
            if (SteamInput(actor, input, parameter)) return;
            if (SmokeInput(actor, input, parameter)) return;
            if (GunfireInput(actor, input)) return;
            if (ControlInput(actor, input, parameter, activator)) return;
            if (ConstraintInput(actor, input, parameter)) return;
            if (TeslaInput(actor, input)) return;
            if (EnergyCoreInput(actor, input, parameter)) return;
            if (AutoSaveInput(actor, input, parameter, activator)) return;
            if (kind == "shadow_control" && ShadowInput(actor, input, parameter)) return;
            if (IsNodeLink(kind) && NodeLinkInput(actor, input, parameter)) return;
            if (IsEnemyFinder(kind) && EnemyFinderInput(actor, input, parameter)) return;
            if (LogicNavigationInput(actor, input)) return;
            if (AntlionPointInput(actor, input)) return;
            if (AiSoundInput(actor, input, parameter)) return;
            if (SoundscapeInput(actor, input)) return;
            if (MicrophoneInput(actor, input, parameter)) return;
            if (FireInput(actor, input, parameter, activator)) return;
            if (kind is "info_ladder" or "func_ladder" or "func_ladderendpoint" or "func_useableladder" && input is "enable" or "disable")
            {
                actor.Enabled = input == "enable";
                foreach (var pair in ladderOwners)
                    if (pair.Value == actor) pair.Key.enabled = actor.Enabled;
                return;
            }
            if (PropAnimationInput(actor, input, parameter)) return;
            if (VisualInput(actor, input, parameter)) return;
            if (GenericEntityInput(actor, input, parameter, activator, source)) return;
            if (kind == "logic_relay" && RelayInput(actor, input, activator)) return;
            if (kind == "logic_multicompare" && MultiCompareInput(actor, input, parameter, activator, source)) return;
            if (kind == "env_tonemap_controller" && ToneMap.Apply(input, parameter)) return;
            if (kind == "env_fog_controller" && setFog?.Invoke(actor.Entity, input, parameter) == true) return;
            if (actor.Light?.Input(input, parameter) == true) return;
            if (kind is "func_brush" or "func_monitor" or "func_clip_vphysics" or "func_wall_toggle" && (input is "enable" or "disable" or "turnon" or "turnoff" or "toggle"))
            {
                actor.Enabled = input == "toggle" ? !actor.Enabled : input is "enable" or "turnon";
                ApplyVisibility(actor);
                return;
            }
            if ((kind is "light" or "light_spot" or "light_environment") && (input is "turnon" or "turnoff" or "toggle"))
            {
                setLight?.Invoke(actor.Entity, input);
                return;
            }
            if (!TryNumber(parameter, out float number)) number = 0f;
            switch (input)
            {
                case "setcomparevalue" when kind == "logic_compare":
                    actor.CompareValue = number;
                    return;
                case "kill": case "killhierarchy":
                    StopMaterialMotion(actor);
                    CancelScript(actor, activator);
                    StopGoal(actor, false);
                    RemoveFollowGoal(actor);
                    StopScene(actor, activator, false);
                    actor.Removed = true;
                    NotifyBranchListeners(actor, activator);
                    if (actor.Npc) Destroy(actor.Npc.gameObject);
                    Destroy(actor.Object);
                    return;
                case "enable": case "disable":
                    actor.Enabled = input == "enable";
                    if (actor.Npc) actor.Npc.disableThinking = !actor.Enabled;
                    if (kind is "prop_dynamic" or "prop_dynamic_override" or "func_wall_toggle" or "func_breakable_surf") ApplyVisibility(actor);
                    if (actor.Enabled && kind == "logic_timer") ResetTimer(actor);
                    return;
                case "setparent":
                    BindParent(actor, parameter);
                    return;
                case "clearparent":
                    Reparent(actor, transform);
                    return;
                case "enablecollision": case "disablecollision":
                    SetCollision(actor, input == "enablecollision");
                    return;
                case "enablemotion": case "disablemotion":
                    if (actor.Object.TryGetComponent<Rigidbody>(out var motionBody) &&
                        (kind.StartsWith("prop_physics", StringComparison.Ordinal) || kind is "func_physbox" or "func_physbox_multiplayer"))
                    {
                        if (input == "enablemotion") EnableMotion(actor);
                        else motionBody.isKinematic = true;
                    }
                    return;
                case "skin":
                    if (int.TryParse(parameter, NumberStyles.Integer, CultureInfo.InvariantCulture, out int skin) && skin >= 0)
                        setPropSkin?.Invoke(actor.Entity, skin);
                    return;
                case "lock": case "unlock": actor.Locked = input == "lock"; return;
                case "spawn": case "forcespawn":
                    SpawnNpc(actor);
                    return;
                case "start" when kind == "func_rotating": actor.Enabled = true; return;
                case "stop" when kind == "func_rotating": actor.Enabled = false; return;
            }
            if (!actor.Enabled || LogicInput(actor, input, number, activator)) return;
            if (WorldEntityInput(actor, input, parameter, number, activator, source, caller)) return;
            switch (input)
            {
                case "trigger":
                    Fire(actor, "OnTrigger", activator);
                    break;
                case "open": case "close": case "toggle" when kind != "logic_branch": case "press": case "use":
                    if (IsMover(kind)) Move(actor, input == "open" || input != "close" && !actor.Open, activator, input is "press" or "use");
                    break;
                case "add": case "subtract": case "setvalue" when kind == "math_counter": case "setvaluenofire": case "getvalue":
                    if (kind != "math_counter") break;
                    float before = actor.Value;
                    actor.Value = input == "add" ? before + number : input == "subtract" ? before - number : input == "getvalue" ? before : number;
                    float min = actor.Entity.Keys.Number("min"), max = actor.Entity.Keys.Number("max");
                    if (max > min)
                    {
                        actor.Value = Mathf.Clamp(actor.Value, min, max);
                        if (actor.Value == min && before != min) Fire(actor, "OnHitMin", activator);
                        if (actor.Value == max && before != max) Fire(actor, "OnHitMax", activator);
                    }
                    if (input != "setvaluenofire") Fire(actor, input == "getvalue" ? "OnGetValue" : "OutValue", activator,
                        actor.Value.ToString(CultureInfo.InvariantCulture));
                    break;
                case "invalue" when kind == "logic_case":
                    for (int i = 1; i <= 16; i++)
                    {
                        string slot = i.ToString("00");
                        if (actor.Entity.Keys.Get("Case" + slot) != parameter) continue;
                        Fire(actor, "OnCase" + slot, activator, parameter);
                        return;
                    }
                    Fire(actor, "OnDefault", activator, parameter);
                    break;
                case "pickrandom": case "pickrandomshuffle":
                    if (kind != "logic_case") break;
                    var choices = actor.Outputs.Where(output => output.Times != 0 && output.Event.StartsWith("OnCase",
                        StringComparison.OrdinalIgnoreCase)).Select(output => output.Event).Distinct().ToArray();
                    if (choices.Length > 0) Fire(actor, choices[UnityEngine.Random.Range(0, choices.Length)], activator);
                    break;
                case "compare" when kind == "logic_compare":
                    string value = actor.Value.ToString(CultureInfo.InvariantCulture);
                    float compareValue = actor.CompareValue;
                    Fire(actor, actor.Value == compareValue ? "OnEqualTo" : "OnNotEqualTo", activator, value);
                    if (actor.Value != compareValue)
                        Fire(actor, actor.Value < compareValue ? "OnLessThan" : "OnGreaterThan", activator, value);
                    break;
                case "setvaluecompare" when kind == "logic_compare":
                    actor.Value = number;
                    Input(actor, "Compare", parameter, activator);
                    break;
                case "test" when kind == "logic_branch":
                    Fire(actor, actor.Value != 0 ? "OnTrue" : "OnFalse", activator);
                    break;
                case "setvalue" when kind == "logic_compare":
                    actor.Value = number;
                    break;
                case "setvalue" when kind == "logic_branch":
                case "setvaluetest" when kind == "logic_branch":
                case "setvalueandtest" when kind == "logic_branch":
                    SetBranch(actor, number == 0 ? 0 : 1, activator);
                    if (input != "setvalue") Input(actor, "Test", "", activator);
                    break;
                case "toggle" when kind == "logic_branch":
                case "toggleandtest" when kind == "logic_branch":
                    SetBranch(actor, actor.Value == 0 ? 1 : 0, activator);
                    if (input == "toggleandtest") Input(actor, "Test", "", activator);
                    break;
                case "firetimer":
                    Fire(actor, "OnTimer", activator);
                    ResetTimer(actor);
                    break;
                case "break" when IsBreakableKind(kind):
                    Fire(actor, "OnBreak", activator);
                    Input(actor, "kill", "", activator);
                    break;
                case "setanimation":
                    var animation = actor.Npc ? actor.Npc.GetComponentInChildren<Animator>() : actor.Object.GetComponentInChildren<Animator>();
                    if (animation && animation.HasState(0, Animator.StringToHash("Base Layer." + parameter))) animation.Play(parameter);
                    break;
            }
        }

        private void ConfigureMover(Actor actor)
        {
            var keys = actor.Entity.Keys;
            string kind = actor.Entity.Kind;
            if (actor.Object.GetComponent<Collider>()) GameBindings.MarkMovingSurface(actor.Object);
            if (kind is "func_door_rotating" or "func_rot_button" or "prop_door_rotating" or "momentary_rot_button" or "func_platrot")
            {
                var axis = keys.BrushAxis();
                actor.OpenRotation = actor.Rest * Quaternion.AngleAxis(keys.Number("distance", 90f) * (keys.HasFlag(2) ? 1f : -1f), axis);
                return;
            }
            if (kind == "func_plat")
            {
                actor.Travel = Vector3.up * (keys.Number("height", 100f) - keys.Number("lip", 0f)) * SourceBsp.Units;
                return;
            }
            keys.TryGetVector("movedir", out var direction);
            Vector3 axisOfMotion = MoveDirection(direction);
            float distance = keys.Number("movedistance") * SourceBsp.Units;
            if (distance == 0f && actor.Object.TryGetComponent<Collider>(out var collider))
            {
                var projection = new Vector3(Mathf.Abs(axisOfMotion.x), Mathf.Abs(axisOfMotion.y), Mathf.Abs(axisOfMotion.z));
                var bounds = collider.bounds;
                foreach (var part in actor.Object.GetComponents<Collider>())
                    if (!part.isTrigger) bounds.Encapsulate(part.bounds);
                if (bounds.size == Vector3.zero && actor.Object.TryGetComponent<Renderer>(out var renderer)) bounds = renderer.bounds;
                distance = Mathf.Max(0f, Vector3.Dot(projection, bounds.size) - keys.Number("lip", 8f) * SourceBsp.Units);
            }
            actor.Travel = axisOfMotion * distance;
        }

        private static void ApplyMoverStart(Actor actor)
        {
            string kind = actor.Entity.Kind;
            if (kind is not ("func_door" or "func_door_rotating")) return;
            var keys = actor.Entity.Keys;
            if (keys.Number("spawnpos") != 1 && !(kind == "func_door" && keys.HasFlag(1))) return;
            actor.Open = true;
            actor.Object.transform.SetLocalPositionAndRotation(actor.Home + actor.Travel, actor.OpenRotation);
        }

        private void BindParent(Actor actor, string name)
        {
            if (name.Length == 0) return;
            int separator = name.IndexOf(',');
            if (separator >= 0) name = name.Substring(0, separator);
            if (Find(name) is { } parent && parent.Object)
                Reparent(actor, mapDolls.TryGetValue(parent, out var doll) && doll[0] ? doll[0].transform : parent.Object.transform);
        }

        private static void Reparent(Actor actor, Transform parent)
        {
            var pose = actor.Object.transform;
            if (pose.parent == parent || pose == parent || parent.IsChildOf(pose)) return;
            var previous = pose.parent;
            Vector3 home = previous ? previous.TransformPoint(actor.Home) : actor.Home;
            Vector3 travel = previous ? previous.TransformVector(actor.Travel) : actor.Travel;
            Quaternion previousRotation = previous ? previous.rotation : Quaternion.identity;
            Quaternion relative = Quaternion.Inverse(parent.rotation) * previousRotation;
            pose.SetParent(parent, true);
            if (actor.Npc is ISourceScriptBody rider) rider.ScriptHold(pose.position);
            actor.Home = parent.InverseTransformPoint(home);
            actor.Travel = parent.InverseTransformVector(travel);
            actor.Rest = relative * actor.Rest;
            actor.OpenRotation = relative * actor.OpenRotation;
        }

        private static void ApplyVisibility(Actor actor)
        {
            if (actor.Object.TryGetComponent<Renderer>(out var renderer))
                renderer.enabled = actor.Enabled && actor.Entity.Keys.Number("rendermode") != 10;
            if (actor.Entity.Kind is "func_brush" or "func_monitor" or "func_wall_toggle" or "func_clip_vphysics")
            {
                float solidity = actor.Entity.Keys.Number("Solidity");
                foreach (var collider in actor.Object.GetComponentsInChildren<Collider>())
                    // things parented to a brush make up their own minds.
                    if (!collider.isTrigger && (collider.gameObject == actor.Object || collider.transform.parent == actor.Object.transform && collider.name.Contains("collision "))) collider.enabled = solidity == 2 || solidity == 0 && actor.Enabled;
            }
        }

        private void Move(Actor actor, bool open, GameObject activator, bool playerUse)
        {
            if (actor.Locked)
            {
                if (playerUse) Fire(actor, "OnLockedUse", activator);
                return;
            }
            if (actor.Open == open) return;
            if (actor.Motion != null) StopCoroutine(actor.Motion);
            actor.Open = open;
            Fire(actor, open ? "OnOpen" : "OnClose", activator);
            if (open && actor.Entity.Kind is ("func_button" or "func_rot_button")) Fire(actor, "OnPressed", activator);
            if (!actor.Removed) actor.Motion = StartCoroutine(MoveTo(actor, open, activator));
        }

        private IEnumerator MoveTo(Actor actor, bool open, GameObject activator)
        {
            var pose = actor.Object.transform;
            Vector3 destination = actor.Home + (open ? actor.Travel : Vector3.zero);
            Quaternion rotation = open ? actor.OpenRotation : actor.Rest;
            float speed = Mathf.Max(1f, actor.Entity.Keys.Number("speed", 100f));
            bool door = actor.Entity.Kind is "func_door" or "func_door_rotating";
            var parts = door ? actor.Object.GetComponents<Collider>() : null;
            var step = door ? new WaitForFixedUpdate() : null;
            GameObject blocked = null;
            if (door) yield return step;
            while (pose && (Vector3.Distance(pose.localPosition, destination) > .001f || Quaternion.Angle(pose.localRotation, rotation) > .1f))
            {
                float dt = door ? Time.fixedDeltaTime : Time.deltaTime;
                var position = Vector3.MoveTowards(pose.localPosition, destination, speed * SourceBsp.Units * dt);
                var facing = Quaternion.RotateTowards(pose.localRotation, rotation, speed * dt);
                if (door)
                {
                    var other = DoorBlocker(actor, parts, position, facing);
                    if (blocked != other)
                    {
                        if (blocked) Fire(actor, open ? "OnUnblockedOpening" : "OnUnblockedClosing", actor.Object);
                        blocked = other;
                        if (other)
                        {
                            Blocked(actor, other, open);
                            if (actor.Removed || actor.Open != open) yield break;
                            if (actor.Entity.Keys.Number("forceclosed") == 0 && actor.Entity.Keys.Number("wait", -1) >= 0)
                            {
                                Fire(actor, open ? "OnUnblockedOpening" : "OnUnblockedClosing", actor.Object);
                                actor.Motion = null;
                                Move(actor, !open, activator, false);
                                yield break;
                            }
                        }
                    }
                }
                pose.SetLocalPositionAndRotation(position, facing);
                yield return step;
            }
            if (!pose) yield break;
            if (blocked) Fire(actor, open ? "OnUnblockedOpening" : "OnUnblockedClosing", actor.Object);
            bool reportOpen = open != (actor.Entity.Kind == "func_door" && actor.Entity.HasFlag(1));
            Fire(actor, reportOpen ? "OnFullyOpen" : "OnFullyClosed", activator);
            float wait = actor.Entity.Keys.Number("wait", -1f);
            if (!open || wait < 0f) yield break;
            yield return new WaitForSeconds(wait);
            if (actor.Open && !actor.Removed) Input(actor, "Close", "", activator);
        }

        internal void UseRay(Vector3 origin, Vector3 direction, GameObject player)
        {
            foreach (var hit in Physics.RaycastAll(origin, direction, 3f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide).OrderBy(h => h.distance))
            {
                if (hit.collider.isTrigger && !usable.ContainsKey(hit.collider)) continue;
                TryUse(hit.collider, player);
                return;
            }
        }

        internal void TryUse(Collider collider, GameObject player)
        {
            if (!collider) return;
            if (usable.TryGetValue(collider, out var actor)) { Input(actor, "Use", "", player); return; }
            var npc = collider.GetComponentInParent<GNPC>();
            if (!npc || npc.IsDead || Time.frameCount == lastNpcUseFrame && npc == lastNpcUse) return;
            var owner = mapNpcs.Find(candidate => candidate.Npc == npc);
            if (owner == null) return;
            lastNpcUse = npc;
            lastNpcUseFrame = Time.frameCount;
            Fire(owner, "OnPlayerUse", player);
        }

        private GNPC lastNpcUse;
        private int lastNpcUseFrame = -1;

        private void ResetTimer(Actor actor)
        {
            var keys = actor.Entity.Keys;
            float interval = keys.Number("UseRandomTime") == 1f ?
                UnityEngine.Random.Range(keys.Number("LowerRandomBound", 1f), keys.Number("UpperRandomBound", 1f)) :
                keys.Number("RefireTime", 1f);
            actor.NextTick = Time.time + Mathf.Max(.05f, interval);
        }

        private void FixedUpdate()
        {
            UpdateNodeLinks(Time.time);
            UpdateEnemyFinders(Time.time);
            UpdateAiSounds(Time.time);
            TickLogic(true);
            MoveTrains(Time.fixedDeltaTime);
            if (soundBank == null && !shadowMaterial) return;
            var listener = SoundListener;
            if (!listener) return;
            if (soundBank != null) SelectSoundscape(listener.position);
            UpdateShadows(listener.position);
        }

        private void Update()
        {
            AnimateSprites();
            UpdateSoundscapes();
            UpdateSparks();
            UpdateBeams();
            UpdateSteam();
            UpdateSmoke();
            UpdateGunfire();
            UpdateControls();
            UpdateConstraints();
            UpdateTeslas();
            UpdateAutoSaves();
            var view = SoundListener;
            if (view)
            {
                UpdateGlows(view.position);
                UpdateSprites(view.position);
                UpdateLods(view.position);
            }
            UpdateCameras(Camera.main);
            UpdateMicrophones(Time.time);
            UpdateMapNpcs();
            UpdateConditions();
            UpdateMakers();
            TickLogic(false);
            foreach (var actor in timers)
            {
                if (actor.Removed || actor.TemplateOnly || !actor.Enabled || Time.time < actor.NextTick) continue;
                ResetTimer(actor);
                Fire(actor, "OnTimer", actor.Object);
            }
            foreach (var actor in hurters)
            {
                if (actor.Removed || actor.TemplateOnly || !actor.Enabled || Time.time < actor.NextTick) continue;
                actor.NextTick = Time.time + Mathf.Max(.05f, actor.Entity.Keys.Number("DamageDelay", 1f));
                HurtPoint(actor, actor.Object);
            }
            foreach (var actor in rotators)
                if (actor.Enabled && !actor.Removed && !actor.TemplateOnly && actor.Object)
                    actor.Object.transform.Rotate(Vector3.up, actor.Entity.Keys.Number("maxspeed", 100f) * Time.deltaTime);
        }
    }
}
