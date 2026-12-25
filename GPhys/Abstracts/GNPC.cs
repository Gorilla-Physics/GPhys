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

using GorillaLocomotion;
using GPhys;
using GPhys.Abstracts;

using GPhys.Abstracts;

using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Objects;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using static OVRPlugin;
using Mesh = UnityEngine.Mesh;
using Random = UnityEngine.Random;

namespace GPhys.Abstracts
{
    [Flags]
    public enum SpawnFlags : ulong
    {
        None = 0
    }
    public class InputFunc
    {
        public Type InputType { get; }
        public GNPC.FIELDS FieldType { get; }
        public string Name { get; }
        public Action<string> Action { get; }

        public InputFunc(Type inputType, GNPC.FIELDS fieldType, string name, Action<string> action)
        {
            InputType = inputType;
            FieldType = fieldType;
            Name = name;
            Action = action;
        }
    }

    public class NPCModelData
    {
        public class AttachPoint
        {
            public string Name { get; }
            public string BoneConnected { get; }
            public Vector3 LocalPosition { get; }
            public Vector3 LocalRotation { get; }
            private Transform boneConnectedTransform;

            public AttachPoint(string name, string bone, Vector3 pos, Vector3 rot)
            {
                Name = name;
                BoneConnected = bone;
                LocalPosition = pos;
                LocalRotation = rot;
            }

            public Quaternion GetLocalRotationQuaternion()
            {
                return Quaternion.Euler(LocalRotation);
            }

            public Vector3 GetGlobalPosition(Transform modelTransform)
            {
                if (boneConnectedTransform == null && modelTransform != null)
                {
                    boneConnectedTransform = modelTransform.FindBone(BoneConnected);
                    if (boneConnectedTransform == null)
                    {
                        Log.Warn($"Bone '{BoneConnected}' not found in model '{modelTransform.name}'.");
                        return modelTransform.position + LocalPosition;
                    }
                }
                return boneConnectedTransform.position + LocalPosition;
            }
        }

        public string ModelName { get; }
        public AttachPoint[] AttachPoints { get; }
        public Transform ModelTransform { get; set; }

        public NPCModelData(string name, AttachPoint[] points, Transform modelTransform)
        {
            ModelName = name;
            AttachPoints = points;
            this.ModelTransform = modelTransform;
        }

        public AttachPoint GetPoint(string name)
        {
            if (AttachPoints == null) return null;
            for (int i = 0; i < AttachPoints.Length; i++)
            {
                if (AttachPoints[i].Name == name)
                    return AttachPoints[i];
            }
            return null;
        }

        public Vector3 GetPointPosition(string name)
        {
            var point = GetPoint(name);
            if (point != null && ModelTransform != null)
                return point.GetGlobalPosition(ModelTransform);
            return Vector3.zero;
        }
    }

    /// <summary>
    /// every npc comes from this thing. it does health, ground checks, thinking and coroutines, and it is 1900 lines of pure love <3
    /// </summary>
    public abstract class GNPC : MonoBehaviour
    {
        public class BodyGroup
        {
            public Renderer[] Renderers { get; }
            public Collider[] Colliders { get; }

            public static BodyGroup GenerateFromGameObject(GameObject obj)
            {
                Renderer[] renderers = obj.GetComponents<Renderer>();
                Collider[] colliders = obj.GetComponents<Collider>();
                return new BodyGroup(renderers, colliders);
            }

            public static BodyGroup GenerateFromGameObjectRecursive(GameObject obj)
            {
                Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
                Collider[] colliders = obj.GetComponentsInChildren<Collider>();
                return new BodyGroup(renderers, colliders);
            }

            public BodyGroup(Renderer[] renderers, Collider[] colliders)
            {
                Renderers = renderers;
                Colliders = colliders;
            }
        }
        public enum NPCTypeSafety
        {
            Friendly,
            Hostile,
            Neutral
        }

        public interface INPCSkin
        {
            string Name { get; }
            void ApplyTo(GameObject npc);
            void RemoveFrom(GameObject npc);
        }

        public float maxHealth = 100f;

        public LayerMask groundLayer = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

        public float groundCheckDistance = 0.1f;

        public Transform groundCheckPoint;

        // the basics

        protected float currentHealth;

        protected bool isGrounded;

        protected bool isDead = false;

        protected bool isDangerous = true;

        protected bool isCombine = false;


        private Coroutine thinkingCoroutine;

        private float nextThinkTime = 0f;

        protected float thinkInterval = 0.1f;

        private Queue<System.Action> scheduledTasks = new Queue<System.Action>();

        private Dictionary<string, Coroutine> namedCoroutines = new Dictionary<string, Coroutine>();

        // events

        public System.Action<GNPC> OnDeath;
        public System.Action<GNPC, float> OnDamaged;
        public System.Action<GNPC> OnHalfHealth;
        bool halfHealthNotified;

        /// <summary>
        /// Lets you control the minds of npcs, how fun!
        /// </summary>
        // not a valve thing, old behaviour i wanted kept in
        public bool mindControl = false;

        /// <summary>
        /// A woman participating in a survey was asked how she felt about condoms. She said, "Depends on what's in it for me."
        /// </summary>
        public abstract string NpcClass { get; }

        public System.Action<GameObject> CustomRagdollManag;

        public bool isMachineryOrPowerful = false;

        public GameObject RagdollCounterpart;
        public bool deathCreatesRagdoll = true;
        internal System.Action<GameObject> RagdollClaim;

        public Mesh[] BakedMeshCache;

        public static bool globalDisableThinking = false;
        public bool disableThinking = false;

        // enemy searches go through this list, Plugin.SpawnedGNPCs_GNPCType is still everyone
        public static readonly List<GNPC> TargetableNPCs = new List<GNPC>();
        public virtual bool CanBeTargeted => true;

        public static GNPC[] FindTargets()
        {
            TargetableNPCs.RemoveAll(npc => npc == null);
            return TargetableNPCs.ToArray();
        }

        protected internal bool IsNetworkReplica => PhysNetworking.IsSpawningReplica ||
            (TryGetComponent<NetworkedObject>(out var ownership) && !ownership.isMine);
        internal bool IsBarnacleCaptive { get; set; }
        internal bool SourceMapBlocksThinking { get; set; }
        internal bool SourceMapInScene { get; set; }
        internal Func<Transform, bool?> SourceMapCanTarget { get; set; }
        protected bool SuppressSourceIdleVoice => SourceMapCanTarget != null &&
            (SourceMapBlocksThinking || SourceMapInScene || ((ulong)SpawnFlags & 2u) != 0);

        public Dictionary<Type, string> gnpcNpcClass = new Dictionary<Type, string>();

        public SkinnedMeshRenderer[] skinnedMeshRenderers;

        // Mind Control Camera System
        protected Camera mindControlCamera;
        protected GameObject mindControlCameraObject;
        protected float cameraDistance = 15f;
        protected float cameraHeight = 5f;
        protected float mouseSensitivity = 2f;
        protected float cameraYaw = 0f;
        protected float cameraPitch = 0f;
        protected float minPitch = -30f;
        protected float maxPitch = 80f;
        protected bool cursorLocked = false;
        protected Vector3 targetCameraPosition;
        protected float cameraFollowSpeed = 5f;
        protected Camera playerCamera;

        protected INPCSkin currentSkin;
        protected List<INPCSkin> availableSkins = new List<INPCSkin>();

        private bool diedToSkewer = false;
        private List<Hint> activeHints = new List<Hint>();

        public static GConsole.ConVar noTarget = new GConsole.ConVar("notarget", "Prevents NPCs from targeting the local player");

        public PathTrack pathTrack;
        public PathCorner pathCorner;
        internal NpcPath MapPath { get; private set; }
        private NpcPathMotor pathMotor;
        internal Vector3? SourcePathGoal => MapPath is { Steering: true, Waiting: false } ? MapPath.Goal : null;
        internal bool SourcePathRun => MapPath?.Run == true;
        internal float SourcePathSpeed => MapPath is { Steering: true } ? MapPath.Speed : 0f;

        internal void FollowMapPath(NpcPath path)
        {
            MapPath = path;
            pathMotor = new NpcPathMotor(this, path, PossessedAgent);
        }

        public string lastAttacker = "";

        Vector3 lastHitPoint, lastHitNormal;
        float lastHitDamage;
        bool hasLastHit;

        public enum FIELDS : UInt32
        {
            // string, float, int, void, etc.
            FIELD_STRING = 0x00000008,
            FIELD_FLOAT = 0x00000004,
            FIELD_INT = 0x00000002,
            FIELD_VOID = 0x00000001
        }
        public const FIELDS FIELD_STRING = FIELDS.FIELD_STRING;
        public const FIELDS FIELD_FLOAT = FIELDS.FIELD_FLOAT;
        public const FIELDS FIELD_INT = FIELDS.FIELD_INT;
        public const FIELDS FIELD_VOID = FIELDS.FIELD_VOID;
        // dictionary of FIELD_*, "InputFuncName", Action
        public static Dictionary<Type, Dictionary<string, InputFunc>> inputFuncRegistry = new();

        public NPCModelData NPCModelData = null;

        public Dictionary<string, BodyGroup> BodyGroups = new Dictionary<string, BodyGroup>();

        public Squad currentSquad = null;

        public bool canThink
        {
            get
            {
                if (globalDisableThinking || IsNetworkReplica || NpcPossession.Controls(this) || ExternalDriver) return false;
                return !disableThinking && !IsBarnacleCaptive && !SourceMapBlocksThinking;
            }
        }

        public SpawnFlags SpawnFlags;

        protected virtual void Start()
        {
            InitializeGNPC();
            PlaceNavMeshAgent();
            StartThinking();

            if (!ModdingLockedMeasures.isInModdedLobby)
            {
                // spit, tape, and a prayer to god
                Plugin.Instance.IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, this.gameObject.GetComponent<Collider>());
                this.gameObject.layer = 18;
            }

            if (this.gameObject.TryGetComponent<Rigidbody>(out Rigidbody rb))
            {
                rb.interpolation = RigidbodyInterpolation.None;
            }

            // grab every skinned mesh for later
            skinnedMeshRenderers = GetComponentsInChildren<SkinnedMeshRenderer>();
            for (int i = 0; i < skinnedMeshRenderers.Length; i++)
            {
                skinnedMeshRenderers[i].AddComponent<SkinnedMeshRendererFixer>();
            }

            if (transform.FindBone("Icosphere") != null)
            {
                transform.FindBone("Icosphere").gameObject.SetActive(false);
            }

            Plugin.SpawnedGNPCs.Add(gameObject.name);
            Plugin.SpawnedGNPCs_GNPCType.Add(this);
            if (CanBeTargeted) TargetableNPCs.Add(this);


            // if it fails, it doesnt break the whole fucking npc spawn
            try
            {
                Plugin.Instance.OnNetworkEventHappened();
            }
            catch
            {
               // Log.Warn("GNPC Start: Failed to notify network event."); has never really been an issue
            }

            List<AudioSource> sourcesInMe = new List<AudioSource>();
            sourcesInMe.AddRange(GetComponentsInChildren<AudioSource>());
            for(int i = 0; i < sourcesInMe.Count; i++)
            {
                sourcesInMe[i].outputAudioMixerGroup = Plugin.Instance.mainMixer.FindMatchingGroups("Sounds")[0];
            }

            try
            {
                RegisterInputFuncs();
            }
            catch
            {
                Log.Warn("GNPC Start: Failed to register input functions.");
            }
        }

        private float nextNavMeshCheck;

        internal void PlaceNavMeshAgent(bool reportFailure = true)
        {
            nextNavMeshCheck = Time.time + .5f;
            var agent = PossessedAgent;
            if (!agent || !agent.isActiveAndEnabled || agent.isOnNavMesh || !agent.updatePosition ||
                IsNetworkReplica || IsBarnacleCaptive || isBeingMindControlled || SourceMapBlocksThinking) return;

            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, Vector3.Distance(PathFinder.GetClosestNode(transform.position, PathFinder.PathNode.NodeType.Ground).Position, transform.position), NavMesh.AllAreas))
            {
                agent.Warp(hit.position);
            }
            else if (reportFailure)
            {
                Log.Warn($"GNPC '{name}' could not find a valid position on the navmesh. Please ensure the NPC is spawned on a valid navmesh surface.");
            }
        }

        public void RegisterBodyGroup(string name, BodyGroup group)
        {
            if (BodyGroups.ContainsKey(name))
            {
                Log.Warn($"Body group '{name}' is already registered. Overwriting.");
                BodyGroups[name] = group;
            }
            else
            {
                BodyGroups.Add(name, group);
            }
        }

        public void SetBodyGroup(string name, bool enable)
        {
            if (BodyGroups.TryGetValue(name, out BodyGroup group))
            {
                for(int i = 0; i < group.Renderers.Length; i++)
                {
                    group.Renderers[i].enabled = enable;
                }
                for (int i = 0; i < group.Colliders.Length; i++)
                {
                    group.Colliders[i].enabled = enable;
                }
            }
            else
            {
                Log.Warn($"Body group '{name}' not found.");
            }
        }

        public NPCModelData CreateData(NPCModelData data)
        {
            NPCModelData = data;
            return NPCModelData;
        }

        protected void RegisterInputFuncs()
        {
            var type = GetType();
            if (!inputFuncRegistry.ContainsKey(type))
                inputFuncRegistry[type] = new Dictionary<string, InputFunc>();

            var fields = type.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            foreach (var field in fields)
            {
                if (field.FieldType == typeof(InputFunc))
                {
                    var inputFunc = field.GetValue(this) as InputFunc;
                    if (inputFunc != null)
                    {
                        inputFuncRegistry[type][inputFunc.Name] = inputFunc;
                    }
                }
            }
        }

        public virtual bool CanSee(Transform pos)
        {
            RaycastHit hit;
            Vector3 eyePos = EyePosition();
            Vector3 targetPos = pos.position;
            if (Physics.Raycast(eyePos, (targetPos - eyePos).normalized, out hit, Vector3.Distance(eyePos, targetPos), groundLayer))
            {
                // hit them, or the root of them? then yeah we can see them
                if (hit.transform == pos || hit.transform.root == pos.root)
                    return true;
            }
            else
            {
                // yep, saw them
                return true;
            }
            return false;
        }


        public virtual void CreateMindControlCamera()
        {
            mindControl = false;
            TryPossess();
        }

        public virtual void DestroyMindControlCamera()
        {
            if (NpcPossession.Controls(this)) NpcPossession.Active.Release();
        }

        protected bool HasFlag(SpawnFlags flag)
        {
            return (SpawnFlags & flag) != 0;
        }

        protected bool IsCombineEnemy(Transform target, bool excludeCombineFlag = false)
        {
            if (!target || target == transform || target.GetComponentInParent<GNPC>() is { CanBeTargeted: false }) return false;
            if (SourceMapCanTarget?.Invoke(target) is bool hostile) return hostile;
            return !target.TryGetComponent<GNPC>(out var npc) ||
                (npc.NpcClass != "Combine" && (!excludeCombineFlag || !npc.IsCombine));
        }

        public virtual int GetTargetScore(Collider target)
        {
            if (!target || target.GetComponentInParent<GNPC>() is { CanBeTargeted: false }) return 0;
            if (SourceMapCanTarget?.Invoke(target.transform) is bool hostile)
                return hostile ? (target.GetComponentInParent<GNPC>() ? 250 : 1000) : 0;
            if (target == GorillaTagger.Instance.headCollider || target == GorillaTagger.Instance.bodyCollider)
                return 1000;

            if (target.gameObject.TryGetComponent<Headcrab>(out _))
                return 300;
            if (target.gameObject.TryGetComponent<Houndeye>(out _))
                return 400;
            if (target.gameObject.TryGetComponent<ClassicBullSquid>(out _))
                return 500;
            if (target.gameObject.TryGetComponent<Barnacle>(out _))
                return 200;

            if (target.gameObject.TryGetComponent<GNPC>(out GNPC npc))
            {
                if (npc.NpcClass == this.NpcClass)
                {
                    return 0;
                }
                if(npc.isNPCTypeThis(npc.NpcClass))
                {
                    return 0;
                }
                return 250;
            }

            var rb = target.attachedRigidbody;
            if (rb != null && !rb.isKinematic && rb.gameObject.activeInHierarchy)
                return 100;

            return 0;
        }

        public virtual void CalculateTargetCameraPosition()
        {
            if (mindControlCamera == null)
                return;

            float yawRad = cameraYaw * Mathf.Deg2Rad;
            float pitchRad = cameraPitch * Mathf.Deg2Rad;

            Vector3 offset = new Vector3(
                Mathf.Sin(yawRad) * Mathf.Cos(pitchRad) * cameraDistance,
                Mathf.Sin(pitchRad) * cameraDistance + cameraHeight,
                Mathf.Cos(yawRad) * Mathf.Cos(pitchRad) * cameraDistance
            );

            targetCameraPosition = transform.position + offset;
        }

        public virtual void UpdateMindControlCameraPosition()
        {
            if (mindControlCamera == null)
                return;

            // slide the camera over nice and smooth
            mindControlCamera.transform.position = Vector3.Lerp(
                mindControlCamera.transform.position,
                targetCameraPosition,
                Time.fixedDeltaTime * cameraFollowSpeed
            );

            mindControlCamera.transform.LookAt(transform.position + Vector3.up * cameraHeight);
        }

        public virtual Vector3 WorldSpaceCenter()
        {
            if (TryGetComponent<Collider>(out Collider col))
            {
                return col.bounds.center;
            }
            if(TryGetComponent<NavMeshAgent>(out NavMeshAgent agent))
            {
                return agent.nextPosition;
            }
            return transform.position;
        }

        public virtual void OnHitByObject(float mass, Vector3 basePos)
        {
            if(maxHealth > 50)
            {
                float damage = mass * 5f; // simple damage formula based on mass
                TakeDamage(damage);
            }
            else if (mass > 10f)
            {
                Gib();
            }
        }

        public void SetPathTrack(PathTrack t)
        {
            pathTrack = t;
        }

        public void RemovePathTrack()
        {
            pathTrack = null;
        }

        public void SetPathCorner(PathCorner c)
        {
            pathCorner = c;
        }

        public void RemovePathCorner()
        {
            pathCorner = null;
        }

        public virtual bool CanBleed => true;

        public virtual void OnBleedEffect(Vector3 hit, float size = 1f) // mainly just when projectiles hit
        {
            BloodSystem.SplashBlood(hit, size * GetBleedEffectSize(), GetBloodColor() == Color.clear ? null : new float[] { GetBloodColor().r, GetBloodColor().g, GetBloodColor().b }, GetBloodAlpha());
        }

        // true means it put its own marks on the walls and nobody else has to.
        internal virtual bool PaintBlood(Vector3 point, Vector3 direction) => false;

        internal virtual bool HasAntlionBlood => false;

        public virtual Color GetBloodColor()
        {
            return Color.clear;
        }

        public virtual float GetBleedEffectSize()
        {
            return 1f;
        }

        public virtual float GetBloodAlpha()
        {
            return -999f;
        }

        public virtual bool DeflectProjectiles()
        {
            return false;
        }

        public virtual Vector3 GetAbsOrigin()
        {
            // lets check if we have a rigidbody or a navmeshagent
            if (TryGetComponent<Rigidbody>(out Rigidbody rb))
            {
                return rb.worldCenterOfMass;
            }
            if (TryGetComponent<NavMeshAgent>(out NavMeshAgent agent))
            {
                return agent.nextPosition;
            }
            if (TryGetComponent<Collider>(out Collider col))
            {
                return col.bounds.center;
            }
            return transform.position;
        }

        public virtual float StepHeight()
        {
            if (TryGetComponent<Rigidbody>(out Rigidbody rb))
            {
                return rb.centerOfMass.y + 0.1f;
            }
            if (TryGetComponent<NavMeshAgent>(out NavMeshAgent agent))
            {
                return agent.baseOffset + 0.1f;
            }
            if (TryGetComponent<Collider>(out Collider col))
            {
                return col.bounds.extents.y + 0.1f;
            }
            return 1f; // how tall a step it can climb
        }

        public virtual Vector3 GetHullMins()
        {
            if (TryGetComponent<Rigidbody>(out Rigidbody rb))
            {
                return rb.worldCenterOfMass - transform.position - new Vector3(0.5f, 0f, 0.5f);
            }
            if (TryGetComponent<NavMeshAgent>(out NavMeshAgent agent))
            {
                return new Vector3(-agent.radius, 0f, -agent.radius);
            }
            if (TryGetComponent<Collider>(out Collider col))
            {
                return col.bounds.min - transform.position;
            }
            return new Vector3(-0.5f, 0f, -0.5f);
        }

        public virtual Vector3 WorldAlignSize()
        {
            if (TryGetComponent<Rigidbody>(out Rigidbody rb))
            {
                return Vector3.Scale(rb.GetComponent<Collider>().bounds.size, transform.lossyScale);
            }
            if (TryGetComponent<NavMeshAgent>(out NavMeshAgent agent))
            {
                return new Vector3(agent.radius * 2f, agent.height, agent.radius * 2f);
            }
            if (TryGetComponent<Collider>(out Collider col))
            {
                return Vector3.Scale(col.bounds.size, transform.lossyScale);
            }
            return Vector3.one; // normal sized
        }

        // GetHullMaxs is an API function used in Valve's Source Engine games to retrieve the maximum bounds coordinate vector of an entity's or Non-Player Character's (NPC) collision hull.
        public virtual Vector3 GetHullMaxs()
        {
            if (TryGetComponent<Rigidbody>(out Rigidbody rb))
            {
                return rb.worldCenterOfMass - transform.position + new Vector3(0.5f, 0f, 0.5f);
            }
            if (TryGetComponent<NavMeshAgent>(out NavMeshAgent agent))
            {
                return new Vector3(agent.radius, agent.height, agent.radius);
            }
            if (TryGetComponent<Collider>(out Collider col))
            {
                return col.bounds.max - transform.position;
            }
            return new Vector3(0.5f, 1f, 0.5f);
        }

        public virtual Vector2 BodyDirection2D()
        {
            Vector3 forward = transform.forward;
            return new Vector2(forward.x, forward.z).normalized;
        }

        public virtual Vector3 EyePosition()
        {
            return WorldSpaceCenter() + Vector3.up * 2f;
        }

        public virtual void HandleMindControlCameraInput()
        {
            if (!mindControl || mindControlCamera == null)
                return;

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null)
                return;

            Vector2 mouseDelta = mouse.delta.ReadValue();

            cameraYaw += mouseDelta.x * mouseSensitivity * Time.deltaTime * 10f;
            cameraPitch -= mouseDelta.y * mouseSensitivity * Time.deltaTime * 10f;

            cameraPitch = Mathf.Clamp(cameraPitch, minPitch, maxPitch);

            CalculateTargetCameraPosition();

            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f)
            {
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 2f, 5f, 50f);
            }
        }

        public void MakeNotKillable()
        {
            maxHealth = float.MaxValue;
            currentHealth = float.MaxValue;
        }

        public virtual void JoinSquad(Squad squad)
        {
            if (currentSquad != null)
            {
                currentSquad.RemoveMember(this);
            }
            currentSquad = squad;
            if (squad != null && !squad.Contains(this))
                squad.AddMember(new Squad.Member(Squad.Member.MemberType.Member, transform, this));
        }
        public virtual void LeaveSquad()
        {
            if (currentSquad != null)
            {
                currentSquad.RemoveMember(this);
                currentSquad = null;
            }
        }
        public virtual void SetSquadLeader(Squad squad)
        {
            if (currentSquad != null)
            {
                currentSquad.RemoveMember(this);
            }
            currentSquad = squad;
            squad.SetLeader(new Squad.Member(Squad.Member.MemberType.Leader, transform, this));
        }

        public virtual void FollowCommand(string action, string[] param)
        {
            // we implement this ourselves :3
        }

        public virtual void HandleFindSquad()
        {
            // we implement this ourselves :3
        }

        public virtual Transform Look()
        {
            // we implement this ourselves :3
            return null;
        }

        public static bool IsFriendlyAlliance(GNPC npc) => npc != null &&
            (string.Equals(npc.NpcClass, "Friendly", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(npc.NpcClass, "Bug", StringComparison.OrdinalIgnoreCase));

        public static bool AreFriendlyAllies(GNPC a, GNPC b) => a != null && b != null && a != b &&
            IsFriendlyAlliance(a) && IsFriendlyAlliance(b);

        bool DamagedByFriendlyAlly(string damager)
        {
            if (!IsFriendlyAlliance(this) || string.IsNullOrEmpty(damager)) return false;
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
            {
                if (npc == null || npc == this || !IsFriendlyAlliance(npc)) continue;
                if (string.Equals(npc.name, damager, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(npc.GetType().Name, damager, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public bool isNPCTypeThis(string npcType)
        {
            string thisNpcType = NpcClass.ToLower();
            string checkType = npcType.ToLower();

            if (thisNpcType == "friendly" || thisNpcType == "bug")
                return checkType == "friendly" || checkType == "bug";

            if (thisNpcType == "friendlybuthostile")
                return checkType != "hostile" && checkType != "xen-dangerousall" && checkType != "xen-dangerousplayer";

            if (thisNpcType == "hostile" || thisNpcType == "machine" || thisNpcType == "xen-headcrab")
                return true;

            if (thisNpcType == "combine" || thisNpcType == "race-x")
                return checkType == "hostile" || checkType.StartsWith("xen-dangerous");

            if (thisNpcType.StartsWith("xen"))
            {
                if (thisNpcType == "xen-alienforces")
                    return false;

                return !checkType.StartsWith("xen-alienforces") && checkType != thisNpcType;
            }

            if (thisNpcType == "xen-social")
                return checkType.StartsWith("xen") && checkType != "xen-social";

            return false;
        }

        protected virtual void Update()
        {
            if (IsNetworkReplica) return;
            if (mindControl)
            {
                mindControl = false;
                TryPossess();
            }
            if (isDead) return;

            UpdateGrounded();
            UpdateThinking();
        }

        public string GibType = "GorillaGib";

        public virtual void Gib()
        {
            PhysNetworking.MarkObjectGibbed(gameObject);
            if (RagdollCounterpart == null)
            {
                if(Physics.Raycast(EyePosition(), Vector3.down, out RaycastHit hit, int.MaxValue, groundLayer))
                {
                    DecalSystem.ProjectBlood(hit, GetBloodColor(), 1.5f);
                }
                BloodSystem.SplashBlood(transform.position, 6f);
                GibSystem.SpawnGibExplosion(GibType, transform.position, Random.Range(3, 4), 15, 10);
            }
            else
            {
                Vector3 velocity = Vector3.zero;
                if (TryGetComponent<Rigidbody>(out Rigidbody rb))
                {
                    velocity = rb.velocity;
                }
                if (TryGetComponent<NavMeshAgent>(out NavMeshAgent agent))
                {
                    velocity = agent.velocity;
                }
                CreateRagdoll(velocity);
            }
            GameObject.Destroy(gameObject, 0.001f);
        }

        public void KillWithVelocity(Vector3 velocity)
        {
            deathCreatesRagdoll = false;
            if (RagdollCounterpart != null)
            {
                GameObject rag = CreateRagdoll(velocity);
                this.DelayedActionFrames(3, () => {
                    Rigidbody[] rigidbodies = rag.GetComponentsInChildren<Rigidbody>();
                    for(int i = 0; i < rigidbodies.Length; i++)
                    {
                        rigidbodies[i].velocity = velocity;
                    }
                });
            }
            ForceKill();
        }

        public virtual void ManageLook()
        {
            if (isDead) return;
            if (currentTargetLookAt != Vector3.zero)
            {
                currentLookAtTime += Time.deltaTime * currentTargetLookAtSpeed;
                Quaternion targetRotation = Quaternion.LookRotation(currentTargetLookAt);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, currentLookAtTime);
            }
        }

        protected bool HoldsNetworkedFlight(Rigidbody body)
        {
            if (!IsNetworkReplica) return false;
            if (body)
            {
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                    body.isKinematic = true;
                }
                body.interpolation = RigidbodyInterpolation.None;
            }
            return true;
        }

        public virtual void FixedUpdate()
        {
            if (isDead || IsNetworkReplica || NpcPossession.Controls(this)) return;

            if (skinnedMeshRenderers != null)
            {
                for (int i = 0; i < skinnedMeshRenderers.Length; i++)
                {
                    var smr = skinnedMeshRenderers[i];
                    smr.transform.position += new Vector3(0, 00000.1f, 0); // tiny nudge to force update
                }
            }

            ManageLook();

            if(mindControl)
            {
                HandleMindControlCameraInput();
            }
        }

        protected virtual void OnDestroy()
        {
            StopThinking();
            CleanupCoroutines();

            Plugin.SpawnedGNPCs.Remove(gameObject.name);
            Plugin.SpawnedGNPCs_GNPCType.Remove(this);
            TargetableNPCs.Remove(this);
            Plugin.Instance.OnNetworkEventHappened();
        }


        #region Initialization

        protected virtual void InitializeGNPC()
        {
            currentHealth = maxHealth;
            halfHealthNotified = false;

            if (groundCheckPoint == null)
                groundCheckPoint = transform;
        }

        #endregion Initialization

        #region Thinking System

        protected void StartThinking()
        {
            if (thinkingCoroutine == null)
                thinkingCoroutine = StartCoroutine(ThinkingLoop());
        }

        protected void StopThinking()
        {
            if (thinkingCoroutine != null)
            {
                StopCoroutine(thinkingCoroutine);
                thinkingCoroutine = null;
            }
        }

        private IEnumerator ThinkingLoop()
        {
            while (!isDead)
            {
                if (Time.time >= nextThinkTime)
                {
                    if (canThink)
                    {
                        if (Time.time >= nextNavMeshCheck) PlaceNavMeshAgent(reportFailure: false);
                        if (pathMotor == null || !pathMotor.Step()) Think();
                    }
                    else if (pathMotor != null) pathMotor.Suspend();
                    nextThinkTime = Time.time + thinkInterval;
                }

                if (!IsNetworkReplica) ProcessScheduledTasks();
                yield return null;
            }
        }

        private void UpdateThinking()
        {
            if (!canThink) return;
            if (Time.time >= nextThinkTime)
            {
                ProcessScheduledTasks();
            }
        }

        private void UpdateHints()
        {
            // sniff around the world for hints
            for (int i = 0; i < Hint.activeHints.Count; i++)
            {
                Hint hint = Hint.activeHints[i];
                if (hint == null)
                {
                    Hint.activeHints.RemoveAt(i);
                    i--;
                    continue;
                }
                if (!activeHints.Contains(hint) && Vector3.Distance(transform.position, hint.transform.position) < hint.noticeRange)
                {
                    activeHints.Add(hint);
                }
                else if (activeHints.Contains(hint) && Vector3.Distance(transform.position, hint.transform.position) >= hint.noticeRange)
                {
                    activeHints.Remove(hint);
                }
            }
        }

        private void ProcessScheduledTasks()
        {
            if (!canThink) return;
            while (scheduledTasks.Count > 0)
            {
                var task = scheduledTasks.Dequeue();
                task?.Invoke();
            }
        }

        protected void SetNextThink(float delay)
        {
            if (!canThink) return;
            nextThinkTime = Time.time + delay;
        }

        protected void ScheduleTask(System.Action task)
        {
            if (!canThink) return;
            scheduledTasks.Enqueue(task);
        }

        public void ScheduleTaskPublic(System.Action task)
        {
            if (!canThink) return;
            scheduledTasks.Enqueue(task);
        }

        protected void ScheduleTask(System.Action task, float delay)
        {
            if (!canThink) return;
            StartCoroutine(DelayedTask(task, delay));
        }

        public void ScheduleTaskPublic(System.Action task, float delay)
        {
            if (!canThink) return;
            StartCoroutine(DelayedTask(task, delay));
        }

        private IEnumerator DelayedTask(System.Action task, float delay)
        {
            if (!canThink) yield return null;
            yield return new WaitForSeconds(delay);
            if (!isDead)
                task?.Invoke();
        }

        protected abstract void Think();

        #endregion Thinking System

        #region Named Coroutines

        protected Coroutine StartNamedCoroutine(string name, IEnumerator routine)
        {
            StopNamedCoroutine(name);
            var coroutine = StartCoroutine(routine);
            namedCoroutines[name] = coroutine;
            return coroutine;
        }

        protected void StopNamedCoroutine(string name)
        {
            if (namedCoroutines.TryGetValue(name, out var coroutine) && coroutine != null)
            {
                StopCoroutine(coroutine);
                namedCoroutines.Remove(name);
            }
        }

        protected bool IsCoroutineRunning(string name)
        {
            return namedCoroutines.ContainsKey(name) && namedCoroutines[name] != null;
        }

        private void CleanupCoroutines()
        {
            foreach (var kvp in namedCoroutines)
            {
                if (kvp.Value != null)
                    StopCoroutine(kvp.Value);
            }
            namedCoroutines.Clear();
        }

        #endregion Named Coroutines

        #region Health System

        public bool fizzleWhenDead = false;
        public Vector3 fizzleVelocity;
        public int hitsAfterDeath = 0;

        public virtual void TakeDamage(float damage)
        {
            if (PhysNetworking.RouteDamageToPossession(this, damage, GTHealth.DamageType.Normal, lastAttacker)) return;
            hasLastHit = false;
            ApplyDamageAmount(damage, null);
        }

        public virtual void TakeDamage(float damage, string damager)
        {
            if (DamagedByFriendlyAlly(damager)) return;
            lastAttacker = damager;
            TakeDamage(damage);
        }

        public virtual void TakeDamage(float damage, GTHealth.DamageType type)
        {
            if (isDead || !CanTakeDamageOfType(type) || PhysNetworking.RouteDamageToPossession(this, damage, type, lastAttacker)) return;
            hasLastHit = false;
            ApplyDamageAmount(damage, null);
        }

        public virtual void TakeDamage(float damage, GTHealth.DamageType type, string damager)
        {
            if (DamagedByFriendlyAlly(damager)) return;
            lastAttacker = damager;
            TakeDamage(damage, type);
        }

        public virtual void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            if (isDead || !CanTakeDamageOfType(type) || PhysNetworking.RouteDamageToPossession(this, damage, type, lastAttacker)) return;
            lastHitPoint = hitPoint;
            lastHitNormal = normalHit;
            lastHitDamage = damage;
            hasLastHit = true;
            ApplyDamageAmount(damage, null);
        }

        public virtual void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit, string damager)
        {
            if (DamagedByFriendlyAlly(damager)) return;
            lastAttacker = damager;
            TakeDamage(damage, type, hitPoint, normalHit);
        }

        internal void ApplyNetworkDamage(float amount, GTHealth.DamageType type, string damager, string context = null)
        {
            if (!(amount > 0f) || float.IsInfinity(amount) || DamagedByFriendlyAlly(damager)) return;
            lastAttacker = damager;
            hasLastHit = false;
            ApplyDamageAmount(amount, context);
        }

        protected Vector3 TakeRagdollHit(out Vector3 point, out bool hasHit)
        {
            point = lastHitPoint;
            hasHit = hasLastHit && lastHitDamage > 0f;
            Vector3 velocity = hasHit ? GPhys.Types.Objects.Ragdoll.HitVelocity(lastHitNormal, lastHitDamage) : Vector3.zero;
            hasLastHit = false;
            lastHitDamage = 0f;
            return velocity;
        }

        protected virtual void ApplyDamageAmount(float amount, string context)
        {
            // find another place to put this (for now leave it here)
        /*if (isDead)
            {
                if (hitsAfterDeath > 5) Gib();
                else hitsAfterDeath++;
                return;
            }*/
            amount = Types.Lua.GLua.FilterDamage("NPCTakeDamage", amount, this, amount, lastAttacker);
            if (amount <= 0f) return;
            currentHealth -= amount;
            OnTakeDamage(amount);
            OnDamaged?.Invoke(this, amount);
            if (!halfHealthNotified && maxHealth > 0f && currentHealth > 0f && currentHealth <= maxHealth * .5f)
            {
                halfHealthNotified = true;
                OnHalfHealth?.Invoke(this);
            }
            if (currentHealth <= 0 && !isDead) Die();
        }

        public virtual void SetHealth(float health)
        {
            if (isDead) return;
            currentHealth = Mathf.Clamp(health, 0, maxHealth);
            if (currentHealth <= 0)
            {
                Die();
            }
        }

        public virtual void Heal(float amount)
        {
            if (isDead) return;

            currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
        }

        public float GetHealthPercentage()
        {
            return currentHealth / maxHealth;
        }

        protected virtual void OnTakeDamage(float damage)
        {
        }

        public bool destroyRagdoll = true;

        public virtual bool CanTakeDamageOfType(GTHealth.DamageType type)
        {
            return true;
        }

        public void ForceKill(string damager = "")
        {
            lastAttacker = damager;
            currentHealth = 0;
            Die();
        }

        protected void Die()
        {
            if (isDead) return;

            isDead = true;
            StopThinking();
            Types.Lua.GLua.RunHook("OnNPCKilled", this, lastAttacker);
            if (!IsNetworkReplica)
            {
                PhysNetworking.PublishNpcDeath(this);
                OnDeath?.Invoke(this);
                ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gib, transform.position, 2f, 17, true);
            }

            Plugin.SpawnedGNPCs.Remove(gameObject.name);

            GameObject body = null;
            if (!diedToSkewer && deathCreatesRagdoll)
                body = CreateRagdoll(Vector3.zero, null, fizzleWhenDead);

            OnDie();
            if (this is GActor actor) body = actor.DeathBody;
            if (body && (this is GActor || this is Headcrab))
                PhysNetworking.TrackNpcBody(this, body);
        }

        public GameObject CreateRagdoll(Vector3 velocity, Transform parent = null, bool didFizzle = false)
        {
            if (RagdollCounterpart != null)
            {
                if (destroyRagdoll)
                {
                    // off with all the colliders
                    foreach (Collider col in GetComponentsInChildren<Collider>())
                    {
                        Destroy(col);
                    }
                }

                GameObject ragdoll = Instantiate(RagdollCounterpart, parent != null ? parent.position : transform.position, transform.rotation);
                GPhys.Types.Objects.Ragdoll doll = ragdoll.GetComponent<GPhys.Types.Objects.Ragdoll>() ?? ragdoll.AddComponent<GPhys.Types.Objects.Ragdoll>();
                doll.isStrider = GetType().Name.ToLower().Contains("strider");

                // line every bone up with whatever pose it died in
                foreach (Transform bone in ragdoll.GetComponentsInChildren<Transform>())
                {
                    Transform correspondingBone = transform.Find(bone.name);
                    if (correspondingBone != null)
                    {
                        if(correspondingBone.gameObject.name == "classicstrider" || correspondingBone.gameObject.name == "Hunter")
                        {
                            continue;
                        }

                        bone.localPosition = correspondingBone.localPosition;
                        bone.localRotation = correspondingBone.localRotation;
                    }
                }

                foreach (Collider col in ragdoll.GetComponentsInChildren<Collider>())
                {
                    col.includeLayers = ~0;
                }

                foreach (Rigidbody rig in ragdoll.GetComponentsInChildren<Rigidbody>())
                {
                    if (GPhys.Types.Objects.Ragdoll.IsHelperBody(ragdoll.transform, rig)) continue;
                    rig.interpolation = RigidbodyInterpolation.None;
                    rig.isKinematic = false;
                    if (TryGetComponent<Rigidbody>(out Rigidbody npcRb))
                    {
                        Vector3 velocity2 = npcRb.GetPointVelocity(rig.worldCenterOfMass);
                        rig.linearVelocity = velocity2 + velocity;
                    }
                }

                PhysNetworking.MarkLocalOnly(ragdoll);
                Plugin.Instance.createdObjects.Add(ragdoll);
                CustomRagdollManag.Invoke(ragdoll);

                if (currentSkin != null && !fizzleWhenDead)
                {
                    try
                    {
                        currentSkin.ApplyTo(ragdoll);
                    }
                    catch
                    {
                        Log.Warn("Failed to apply skin to ragdoll.");
                    }
                }

                if(fizzleWhenDead)
                {
                    Rigidbody[] rbs = ragdoll.GetComponentsInChildren<Rigidbody>();
                    for (int i = 0; i < rbs.Length; i++)
                    {
                        Rigidbody bone = rbs[i];
                        bone.useGravity = false;
                        bone.velocity = fizzleVelocity * 0.5f + Vector3.up * 5f;
                    }

                    FizzleManager.Instance.FizzleObject(ragdoll, 1.5f);
                }

                // if parent is not null, lets set every bone to that parents but calculate a position and rotation that keeps the ragdoll in the same place (excluding the, yk, global position?)
                if (parent != null)
                {
                    Rigidbody parentRb = parent.GetComponent<Rigidbody>();
                    bool createdTempRb = false;
                    if (parentRb == null)
                    {
                        parentRb = parent.gameObject.AddComponent<Rigidbody>();
                        parentRb.isKinematic = true;
                        createdTempRb = true;
                    }

                    FixedJoint joint = TryFindTorsoOrPelvisFromRagdoll_RB(ragdoll.transform).gameObject.AddComponent<FixedJoint>();
                    joint.connectedBody = parentRb;
                    joint.breakForce = int.MaxValue;
                    joint.breakTorque = int.MaxValue;
                    joint.enableCollision = false;
                }

                doll.Initialize();
                Vector3 hitVelocity = TakeRagdollHit(out Vector3 hitPoint, out bool hasHit);
                if (hasHit && parent == null && !didFizzle && !fizzleWhenDead)
                    GPhys.Types.Objects.Ragdoll.ApplyHitImpulse(ragdoll, hitVelocity, hitPoint);

                var claim = RagdollClaim;
                RagdollClaim = null;
                claim?.Invoke(ragdoll);

                return ragdoll;
            }
            return null;
        }

        public Transform TryFindTorsoOrPelvisFromRagdoll(Transform root)
        {
            Rigidbody[] rbs = root.GetComponentsInChildren<Rigidbody>();
            if (rbs.Length == 0) return null;

            Transform bestCandidate = null;
            float bestScore = float.MinValue;

            for (int i = 0; i < rbs.Length; i++)
            {
                Rigidbody rb = rbs[i];
                if (rb.transform == root) continue;

                int childCount = rb.transform.childCount;
                if (childCount < 2) continue;

                int jointConnections = 0;
                CharacterJoint[] allJoints = root.GetComponentsInChildren<CharacterJoint>();
                for (int j = 0; j < allJoints.Length; j++)
                {
                    if (allJoints[j].connectedBody == rb)
                        jointConnections++;
                }

                int depth = 0;
                Transform current = rb.transform;
                while (current != null && current != root)
                {
                    depth++;
                    current = current.parent;
                }

                float score = (jointConnections * 10f) + (childCount * 3f) - (depth * 5f);

                Collider col = rb.GetComponent<Collider>();
                if (col != null)
                {
                    float volume = col.bounds.size.x * col.bounds.size.y * col.bounds.size.z;
                    score += volume * 2f;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestCandidate = rb.transform;
                }
            }

            return bestCandidate;
        }

        public Rigidbody TryFindTorsoOrPelvisFromRagdoll_RB(Transform root)
        {
            // just find the rigidbody that atleast one character joint is connected to

            Rigidbody[] rbs = root.GetComponentsInChildren<Rigidbody>();
            Rigidbody bestCandidate = null;
            for (int i = 0; i < rbs.Length; i++)
            {
                Rigidbody rb = rbs[i];
                if (rb.transform == root) continue;
                CharacterJoint[] allJoints = root.GetComponentsInChildren<CharacterJoint>();
                for (int j = 0; j < allJoints.Length; j++)
                {
                    if (allJoints[j].connectedBody == rb)
                    {
                        bestCandidate = rb;
                        break;
                    }
                }
                if (bestCandidate != null)
                    break;
            }
            return bestCandidate;
        }

        public Transform SkewerNPC(Transform skewerFoot)
        {
            GameObject ragdoll = RagdollCounterpart;
            if (ragdoll == null)
            {
                Gib(); // simple gib mate
                return null;
            }
            diedToSkewer = true;
            Destroy(this.gameObject, 0.001f);
            return CreateRagdoll(Vector3.zero, skewerFoot).transform;
        }

        public void ReleaseSkewer(Vector3 velocity)
        {
            FixedJoint[] fixedJoints = GetComponentsInChildren<FixedJoint>();
            for(int i = 0; i < fixedJoints.Length; i++)
            {
                fixedJoints[i].connectedBody.AddForce(velocity, ForceMode.VelocityChange);
                Destroy(fixedJoints[i], 0.001f);
            }
        }

        protected abstract void OnDie();

        #endregion Health System

        #region Utility Methods

        protected void UpdateGrounded()
        {
            isGrounded = Physics.Raycast(groundCheckPoint.position, Vector3.down, groundCheckDistance, groundLayer);
        }

        public Vector3 currentTargetLookAt;
        public float currentTargetLookAtSpeed = 5f;
        public float currentLookAtTime = 0f;

        protected void LookAt(Vector3 targetPosition, float turnSpeed = 5f)
        {
            /*Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0;

            if (direction != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }*/
            Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0;
            currentTargetLookAt = direction;
            currentTargetLookAtSpeed = turnSpeed;
            currentLookAtTime = 0f;
        }

        public void ForceChangeState(string newState) => HandleForceChangeState(newState);

        #endregion Utility Methods

        #region Abstract Methods

        protected abstract void HandleStateChange();

        public virtual void HandleHint(Hint hint)
        {

        }

        public virtual bool CanHintUseUse(Hint hint)
        {
            for (int i = 0; i < hint.hintTypeTargets.Length; i++)
            {
                if (hint.hintTypeTargets[i].IsAssignableFrom(this.GetType()))
                {
                    return true;
                }
            }
            return false;
        }

        public abstract string GetCurrentState();

        public abstract void HandleForceChangeState(string newState);

        #endregion Abstract Methods

        #region Skins

        #endregion
        public virtual void AddSkin(INPCSkin skin)
        {
            if (!availableSkins.Contains(skin))
                availableSkins.Add(skin);
        }

        public virtual void ApplySkin(INPCSkin skin)
        {
            skin.ApplyTo(this.gameObject);
            currentSkin = skin;
        }

        public virtual INPCSkin GetCurrentSkin() => currentSkin;
        public virtual IEnumerable<INPCSkin> GetAvailableSkins() => availableSkins;
        #region Properties

        public bool IsDead => isDead;

        public bool isBeingMindControlled => NpcPossession.Controls(this) || ExternalDriver;

        internal UnityEngine.Object ExternalDriver;
        public bool TryPossess() => NpcPossession.TryBegin(this);

        protected internal virtual bool UsePossessedAbility(Vector3 aim, bool reload) => false;
        protected internal virtual bool UsePossessedSecondary(Vector3 aim) => false;
        // valve never let you climb inside their npcs. striders, gunships, scanners, all of them. little treat from me :3
        // every frame, with the buttons that are down. nothing is down while a menu is open.
        internal virtual void PossessedInput(PossessionKeys keys) { }
        // last say on where the desktop camera goes. vr heads stay where they are.
        internal virtual void AdjustPossessedView(ref Vector3 origin, ref Quaternion turn) { }
        internal virtual bool PossessedFlies => false;
        internal virtual void ReplayPossessionHornet(Vector3 origin, Vector3 direction) { }
        internal virtual void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra) =>
            GPhys.PhysNetwork.NpcParticleRelay.Replay(this, effect, point, direction, extra);
        internal virtual void ReplayNpcVoice(string token, float value) { }
        protected internal virtual float PossessedAttackInterval => .4f;
        protected internal virtual float PossessedCameraDistance => 0f;
        protected internal virtual bool PossessedMoveExternally => false;
        protected internal virtual bool TryPossessedJump(Vector3 direction) => false;
        protected internal virtual bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint) => false;
        protected internal virtual NavMeshAgent PossessedAgent => GetComponent<NavMeshAgent>();
        protected internal virtual bool UsesNativePossessedGait => false;
        protected internal virtual bool PossessedMovementLocked => false;
        protected internal virtual float PossessedGroundSpeed(float speed, bool sprint) => speed;
        protected internal virtual void UpdatePossessedMotion(Vector3 localVelocity) { }
        // someone climbed in / climbed back out. drop whatever the ai was halfway through.
        protected internal virtual void OnPossessed() { }
        protected internal virtual void OnPossessionEnded() { }
        protected internal virtual bool PossessedCanMelee => IsDangerous;
        // for things that get around on their own physics. return true and nothing else touches the body.
        protected internal virtual bool DrivePossessedGround(Vector3 input, bool sprint, bool jump) => false;
        // only needed when the body rolls or has no head to look out of.
        protected internal virtual Vector3? PossessedEyePosition => null;
        // for legs that aren't a navmesh agent. true means "i've got this", moved is how far it really went.
        protected internal virtual bool TryPossessedStep(Vector3 step, out Vector3 moved)
        {
            moved = Vector3.zero;
            return false;
        }

        protected Vector3 PossessionViewDirection => NpcPossession.Controls(this) ? NpcPossession.Active.ViewDirection : transform.forward;

        // where the hand (or the mouse) points, not where the head does.
        protected Vector3 PossessionAimDirection => NpcPossession.Controls(this) ? NpcPossession.Active.PrimaryAimDirection : transform.forward;

        protected Vector3 PossessionAimPoint(Vector3 aim, float range) => NpcPossession.Controls(this)
            ? NpcPossession.Active.AimPoint(aim, range)
            : ExternalDriver is GPhys.Types.Networking.GhostMonsterDriver driver && driver.AimVictim(aim, range) is { } victim
                ? victim.position : EyePosition() + aim * range;

        protected Transform PossessionAimVictim(Vector3 aim, float range) => NpcPossession.Controls(this)
            ? NpcPossession.Active.AimVictim(aim, range)
            : (ExternalDriver as GPhys.Types.Networking.GhostMonsterDriver)?.AimVictim(aim, range);

        protected GNPC PossessionAimTarget(Vector3 aim, float range) => NpcPossession.Controls(this)
            ? NpcPossession.Active.AimTarget(aim, range)
            : PossessionAimVictim(aim, range)?.GetComponentInParent<GNPC>();

        // the old npcs only know how to hurt the local player and other npcs. this covers everybody else.
        protected bool DamageWhilePossessed(Transform victim, float damage, GTHealth.DamageType type)
        {
            if (!isBeingMindControlled) return false;
            if (victim) GPhys.Types.Objects.RetroPlayerTargets.DamageTarget(victim, damage, type, name, this);
            return true;
        }

        protected internal virtual void HitWithPossessedMelee(GNPC target, Vector3 point, Vector3 direction)
        {
            target.TakeDamage(15f, GTHealth.DamageType.Slash, point, -direction, GetType().Name);
        }

        public float CurrentHealth => currentHealth;

        public bool IsGrounded => isGrounded;

        /// <summary>
        /// the evil stuff
        /// </summary>
        public bool IsDangerous => isDangerous;

        /// <summary>
        /// combine yeah
        ///
        public bool IsCombine => isCombine; // this is old fyi, this was before the npctype or wtv existed

        public GameObject Ragdoll => RagdollCounterpart;

        public static Transform GlobalGorillaTransform {
            get
            {
                if (noTarget.GetInt() == 0)
                {
                    if (Camera.main != null)
                        return Camera.main.transform;
                    return null;
                }
                else
                {
                    return null;
                }
            }
        }

        #endregion Properties
    }
}
