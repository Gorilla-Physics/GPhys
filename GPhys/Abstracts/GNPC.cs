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
                        Debug.LogWarning($"Bone '{BoneConnected}' not found in model '{modelTransform.name}'.");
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
    /// Abstract base class for generic NPCs, providing health, ground checking, thinking, and coroutine management.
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

        /// <summary>
        /// The maximum health value for this NPC.
        /// </summary>
        public float maxHealth = 100f;

        /// <summary>
        /// The layer mask used for ground detection.
        /// </summary>
        public LayerMask groundLayer = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

        /// <summary>
        /// The distance to check for ground beneath the NPC.
        /// </summary>
        public float groundCheckDistance = 0.1f;

        /// <summary>
        /// The transform used as the origin for ground checking.
        /// </summary>
        public Transform groundCheckPoint;

        // Core properties

        /// <summary>
        /// The current health value of the NPC.
        /// </summary>
        protected float currentHealth;

        /// <summary>
        /// Indicates whether the NPC is currently grounded.
        /// </summary>
        protected bool isGrounded;

        /// <summary>
        /// Indicates whether the NPC is dead.
        /// </summary>
        protected bool isDead = false;

        /// <summary>
        /// Indicates whether the NPC is dangerous (can attack without reason).
        /// </summary>
        protected bool isDangerous = true;

        /// <summary>
        /// Indicates whether the NPC is combined with others (e.g., ManHacks, CityScanners, Striders, etc).
        /// </summary>
        protected bool isCombine = false;

        // Thinking system

        /// <summary>
        /// Reference to the main thinking coroutine.
        /// </summary>
        private Coroutine thinkingCoroutine;

        /// <summary>
        /// The next time the NPC should think.
        /// </summary>
        private float nextThinkTime = 0f;

        /// <summary>
        /// The interval between Think calls.
        /// </summary>
        private float thinkInterval = 0.1f;

        /// <summary>
        /// Queue of scheduled tasks to be executed.
        /// </summary>
        private Queue<System.Action> scheduledTasks = new Queue<System.Action>();

        /// <summary>
        /// Dictionary of named coroutines for management.
        /// </summary>
        private Dictionary<string, Coroutine> namedCoroutines = new Dictionary<string, Coroutine>();

        // Events

        /// <summary>
        /// Event invoked when the NPC dies.
        /// </summary>
        public System.Action<GNPC> OnDeath;

        /// <summary>
        /// Lets you control the minds of npcs, how fun! 
        /// </summary>
        public bool mindControl = false;

        /// <summary>
        /// A woman participating in a survey was asked how she felt about condoms. She said, "Depends on what's in it for me."
        /// </summary>
        public abstract string NpcClass { get; }

        public System.Action<GameObject> CustomRagdollManag;

        public bool isMachineryOrPowerful = false;

        public GameObject RagdollCounterpart;
        public bool deathCreatesRagdoll = true;

        public Mesh[] BakedMeshCache;

        public static bool globalDisableThinking = false;
        public bool disableThinking = false;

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

        public string lastAttacker = "";

        public enum FIELDS : UInt32
        {
            // string, float, int, void, etc.
            FIELD_STRING = 0x00000008,
            FIELD_FLOAT = 0x00000004,
            FIELD_INT = 0x00000002,
            FIELD_VOID = 0x00000001
        }
        // now, lets make sure people can use FIELD_STRING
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
                if (globalDisableThinking) return false;
                return !disableThinking;
            }
        }

        public SpawnFlags SpawnFlags;

        /// <summary>
        /// Unity Start method. Initializes the NPC and starts the thinking system.
        /// </summary>
        protected virtual void Start()
        {
            InitializeGNPC();
            StartThinking();

            if (!ModdingLockedMeasures.isInModdedLobby)
            {
                // spit, tape, and a prayer to god
                Plugin.Instance.IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, this.gameObject.GetComponent<Collider>());
                this.gameObject.layer = 18;
            }

            if (this.gameObject.TryGetComponent<Rigidbody>(out Rigidbody rb))
            {
                rb.interpolation = RigidbodyInterpolation.None; // now causes issues with physics, so disabling for now
            }

            // get all skinned mesh renderers for later use
            skinnedMeshRenderers = GetComponentsInChildren<SkinnedMeshRenderer>();

            Plugin.SpawnedGNPCs.Add(gameObject.name);
            Plugin.SpawnedGNPCs_GNPCType.Add(this);

            // if it fails, it doesnt break the whole fucking npc spawn
            try
            {
                Plugin.Instance.OnNetworkEventHappened();
            }
            catch
            {
                Debug.LogWarning("GNPC Start: Failed to notify network event.");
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
                Debug.LogWarning("GNPC Start: Failed to register input functions.");
            }
        }

        public void RegisterBodyGroup(string name, BodyGroup group)
        {
            if (BodyGroups.ContainsKey(name))
            {
                Debug.LogWarning($"Body group '{name}' is already registered. Overwriting.");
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
                Debug.LogWarning($"Body group '{name}' not found.");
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
                // If we hit the target directly or its root, we can see it
                if (hit.transform == pos || hit.transform.root == pos.root)
                    return true;
            }
            else
            {
                // we could see it
                return true;
            }
            return false;
        }


        public virtual void CreateMindControlCamera()
        {
            if (mindControlCameraObject != null)
                return;

            mindControlCameraObject = new GameObject("MindControlCamera");
            mindControlCamera = mindControlCameraObject.AddComponent<Camera>();

            mindControlCamera.fieldOfView = 75f;
            mindControlCamera.nearClipPlane = 0.1f;
            mindControlCamera.farClipPlane = 1000f;
            // set priority to as high as possible
            mindControlCamera.depth = 1000f;

            cameraYaw = transform.eulerAngles.y;
            cameraPitch = 15f;

            CalculateTargetCameraPosition();
            mindControlCamera.transform.position = targetCameraPosition;
            mindControlCamera.transform.LookAt(transform.position + Vector3.up * cameraHeight);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            cursorLocked = true;

            playerCamera = mindControlCamera;
        }

        public virtual void DestroyMindControlCamera()
        {
            if (mindControlCameraObject != null)
            {
                Destroy(mindControlCameraObject);
                mindControlCameraObject = null;
                mindControlCamera = null;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            cursorLocked = false;
        }

        protected bool HasFlag(SpawnFlags flag)
        {
            return (SpawnFlags & flag) != 0;
        }

        public virtual int GetTargetScore(Collider target)
        {
            if (target == GorillaTagger.Instance.headCollider || target == GorillaTagger.Instance.bodyCollider)
                return 1000;

            if (target.gameObject.TryGetComponent<Headcrab>(out _))
                return 300;
            if (target.gameObject.TryGetComponent<Houndeye>(out _))
                return 400;
            if (target.gameObject.TryGetComponent<ClassicBullSquid>(out _))
                return 500;
            if (target.gameObject.TryGetComponent<ClassicBarnacle>(out _))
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

            // Smoothly move camera to target position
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
            return 1f; // default step height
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
            return new Vector3(-0.5f, 0f, -0.5f); // default hull mins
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
            return Vector3.one; // default size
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
            return new Vector3(0.5f, 1f, 0.5f); // default hull maxs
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
                currentSquad.RemoveMember(new Squad.Member(Squad.Member.MemberType.Member, transform, this));
            }
            currentSquad = squad;
            squad.AddMember(new Squad.Member(Squad.Member.MemberType.Member, transform, this));
        }
        public virtual void LeaveSquad()
        {
            if (currentSquad != null)
            {
                currentSquad.RemoveMember(new Squad.Member(Squad.Member.MemberType.Member, transform, this));
                currentSquad = null;
            }
        }
        public virtual void SetSquadLeader(Squad squad)
        {
            if (currentSquad != null)
            {
                currentSquad.RemoveMember(new Squad.Member(Squad.Member.MemberType.Member, transform, this));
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

        /// <summary>
        /// Unity Update method. Handles ground checking and thinking updates.
        /// </summary>
        protected virtual void Update()
        {
            if (isDead) return;

            UpdateGrounded();
            UpdateThinking();
        }

        public virtual void Gib()
        {
            if (RagdollCounterpart == null)
            {
                BloodSystem.SplashBlood(transform.position, 1f);
                GibSystem.SpawnGibExplosion("GorillaGib", transform.position, Random.Range(3, 4), 15, 10);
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

        public virtual void FixedUpdate()
        {
            if (skinnedMeshRenderers != null)
            {
                for (int i = 0; i < skinnedMeshRenderers.Length; i++)
                {
                    var smr = skinnedMeshRenderers[i];
                    smr.transform.position += new Vector3(0, 00000.1f, 0); // tiny nudge to force update
                }
            }

            if (isDead) return;
            ManageLook();

            if(mindControl)
            {
                HandleMindControlCameraInput();
            }
        }

        /// <summary>
        /// Unity OnDestroy method. Cleans up coroutines and stops thinking.
        /// </summary>
        protected virtual void OnDestroy()
        {
            StopThinking();
            CleanupCoroutines();

            Plugin.SpawnedGNPCs.Remove(gameObject.name);
            Plugin.SpawnedGNPCs_GNPCType.Remove(this);
            Plugin.Instance.OnNetworkEventHappened();
        }

        #region Initialization

        /// <summary>
        /// Initializes the NPC's health and ground check point.
        /// </summary>
        protected virtual void InitializeGNPC()
        {
            currentHealth = maxHealth;

            if (groundCheckPoint == null)
                groundCheckPoint = transform;
        }

        #endregion Initialization

        #region Thinking System

        /// <summary>
        /// Starts the main thinking coroutine if not already running.
        /// </summary>
        protected void StartThinking()
        {
            if (thinkingCoroutine == null)
                thinkingCoroutine = StartCoroutine(ThinkingLoop());
        }

        /// <summary>
        /// Stops the main thinking coroutine if running.
        /// </summary>
        protected void StopThinking()
        {
            if (thinkingCoroutine != null)
            {
                StopCoroutine(thinkingCoroutine);
                thinkingCoroutine = null;
            }
        }

        /// <summary>
        /// The main thinking loop coroutine, periodically calls Think and processes scheduled tasks.
        /// </summary>
        /// <returns>IEnumerator for coroutine.</returns>
        private IEnumerator ThinkingLoop()
        {
            while (!isDead)
            {
                if (Time.time >= nextThinkTime)
                {
                    if (canThink)
                        Think();
                    nextThinkTime = Time.time + thinkInterval;
                }

                ProcessScheduledTasks();
                yield return null;
            }
        }

        /// <summary>
        /// Processes scheduled tasks if it's time to think.
        /// </summary>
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
            // find hints in the world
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

        /// <summary>
        /// Executes all scheduled tasks in the queue.
        /// </summary>
        private void ProcessScheduledTasks()
        {
            if (!canThink) return;
            while (scheduledTasks.Count > 0)
            {
                var task = scheduledTasks.Dequeue();
                task?.Invoke();
            }
        }

        /// <summary>
        /// Sets the next time the NPC should think.
        /// </summary>
        /// <param name="delay">Delay in seconds until the next think.</param>
        protected void SetNextThink(float delay)
        {
            if (!canThink) return;
            nextThinkTime = Time.time + delay;
        }

        /// <summary>
        /// Schedules a task to be executed on the next think.
        /// </summary>
        /// <param name="task">The action to schedule.</param>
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

        /// <summary>
        /// Schedules a task to be executed after a delay.
        /// </summary>
        /// <param name="task">The action to schedule.</param>
        /// <param name="delay">Delay in seconds before execution.</param>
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

        /// <summary>
        /// Coroutine to execute a task after a delay.
        /// </summary>
        /// <param name="task">The action to execute.</param>
        /// <param name="delay">Delay in seconds.</param>
        /// <returns>IEnumerator for coroutine.</returns>
        private IEnumerator DelayedTask(System.Action task, float delay)
        {
            if (!canThink) yield return null;
            yield return new WaitForSeconds(delay);
            if (!isDead)
                task?.Invoke();
        }

        /// <summary>
        /// Called periodically by the thinking system. Must be implemented by derived classes.
        /// </summary>
        protected abstract void Think();

        #endregion Thinking System

        #region Named Coroutines

        /// <summary>
        /// Starts a named coroutine, stopping any existing coroutine with the same name.
        /// </summary>
        /// <param name="name">The name of the coroutine.</param>
        /// <param name="routine">The coroutine routine.</param>
        /// <returns>The started Coroutine.</returns>
        protected Coroutine StartNamedCoroutine(string name, IEnumerator routine)
        {
            StopNamedCoroutine(name);
            var coroutine = StartCoroutine(routine);
            namedCoroutines[name] = coroutine;
            return coroutine;
        }

        /// <summary>
        /// Stops a named coroutine if it is running.
        /// </summary>
        /// <param name="name">The name of the coroutine.</param>
        protected void StopNamedCoroutine(string name)
        {
            if (namedCoroutines.TryGetValue(name, out var coroutine) && coroutine != null)
            {
                StopCoroutine(coroutine);
                namedCoroutines.Remove(name);
            }
        }

        /// <summary>
        /// Checks if a named coroutine is currently running.
        /// </summary>
        /// <param name="name">The name of the coroutine.</param>
        /// <returns>True if running, otherwise false.</returns>
        protected bool IsCoroutineRunning(string name)
        {
            return namedCoroutines.ContainsKey(name) && namedCoroutines[name] != null;
        }

        /// <summary>
        /// Stops and clears all named coroutines.
        /// </summary>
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

        /// <summary>
        /// Applies damage to the NPC. Triggers death if health falls below zero.
        /// </summary>
        /// <param name="damage">Amount of damage to apply.</param>
        public virtual void TakeDamage(float damage)
        {
            if (isDead) return;

            if (gameObject.TryGetComponent<NetworkedObject>(out var nobj))
            {
                Debug.Log("[NETW] " + damage + " damage detected for object " + this.name);
                PhysNetworking.SendNetwEvent("harm", this.name, damage.ToString(), lastAttacker);
            }

            currentHealth -= damage;
            OnTakeDamage(damage);

            if (currentHealth <= 0)
            {
                Die();
            }
        }

        public virtual void TakeDamage(float damage, string damager)
        {
            lastAttacker = damager;
            TakeDamage(damage);
        }

        public virtual void TakeDamage(float damage, GTHealth.DamageType type)
        {
            if (!CanTakeDamageOfType(type))
                return;

            if (isDead) return;

            if (gameObject.TryGetComponent<NetworkedObject>(out var nobj))
            {
                Debug.Log("[NETW] " + damage + " damage detected for object " + this.name);
                PhysNetworking.SendNetwEvent("harm", this.name, damage.ToString(), lastAttacker);
            }

            currentHealth -= damage;
            OnTakeDamage(damage);

            if (currentHealth <= 0)
            {
                Die();
            }
        }
        public virtual void TakeDamage(float damage, GTHealth.DamageType type, string damager)
        {
            lastAttacker = damager;
            TakeDamage(damage, type);
        }

        public virtual void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            if (!CanTakeDamageOfType(type))
                return;

            if (isDead) return;

            if (gameObject.TryGetComponent<NetworkedObject>(out var nobj))
            {
                Debug.Log("[NETW] " + damage + " damage detected for object " + this.name);
                PhysNetworking.SendNetwEvent("harm", this.name, damage.ToString(), lastAttacker);
            }

            currentHealth -= damage;
            OnTakeDamage(damage);

            if (currentHealth <= 0)
            {
                Die();
            }
        }

        public virtual void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit, string damager)
        {
            lastAttacker = damager;
            TakeDamage(damage, type, hitPoint, normalHit);
        }

        /// <summary>
        /// Sets the NPC's health to a specific value, clamping it between 0 and maxHealth.
        /// </summary>
        /// <param name="health"></param>
        public virtual void SetHealth(float health)
        {
            if (isDead) return;
            currentHealth = Mathf.Clamp(health, 0, maxHealth);
            if (currentHealth <= 0)
            {
                Die();
            }
        }

        /// <summary>
        /// Heals the NPC by a specified amount, up to maxHealth.
        /// </summary>
        /// <param name="amount">Amount to heal.</param>
        public virtual void Heal(float amount)
        {
            if (isDead) return;

            currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
        }

        /// <summary>
        /// Gets the current health as a percentage of maxHealth.
        /// </summary>
        /// <returns>Health percentage (0 to 1).</returns>
        public float GetHealthPercentage()
        {
            return currentHealth / maxHealth;
        }

        /// <summary>
        /// Called when the NPC takes damage. Can be overridden for custom reactions.
        /// </summary>
        /// <param name="damage">Amount of damage taken.</param>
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

        /// <summary>
        /// Handles NPC death, triggers OnDeath event and stops thinking.
        /// </summary>
        protected void Die()
        {
            if (isDead) return;

            isDead = true;
            OnDeath?.Invoke(this);
            StopThinking();

            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gib, transform.position, 2f, 17, true);

            Plugin.SpawnedGNPCs.Remove(gameObject.name);

            if(!diedToSkewer && deathCreatesRagdoll)
                CreateRagdoll(Vector3.zero, null, fizzleWhenDead);

            OnDie();
        }

        public GameObject CreateRagdoll(Vector3 velocity, Transform parent = null, bool didFizzle = false)
        {
            if (RagdollCounterpart != null)
            {
                if (destroyRagdoll)
                {
                    // get all colliders of this object and destroy them
                    foreach (Collider col in GetComponentsInChildren<Collider>())
                    {
                        Destroy(col);
                    }
                }

                GameObject ragdoll = Instantiate(RagdollCounterpart, parent != null ? parent.position : transform.position, transform.rotation);
                Ragdoll doll = ragdoll.AddComponent<Ragdoll>();
                doll.isStrider = GetType().Name.ToLower().Contains("strider");

                // find all of the bones and set their position/rotation to match the current npc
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

                // get all colliders and set their layer to all layers
                foreach (Collider col in ragdoll.GetComponentsInChildren<Collider>())
                {
                    col.includeLayers = ~0;
                }

                foreach (Rigidbody rig in ragdoll.GetComponentsInChildren<Rigidbody>())
                {
                    rig.interpolation = RigidbodyInterpolation.None;
                    rig.isKinematic = false;
                    // calculate the velocity based on the current velocity of the npc based off of the mass and center of mass
                    if (TryGetComponent<Rigidbody>(out Rigidbody npcRb))
                    {
                        Vector3 velocity2 = npcRb.GetPointVelocity(rig.worldCenterOfMass);
                        rig.velocity = velocity2 + velocity;
                    }
                }

                Plugin.Instance.createdObjects.Add(ragdoll);
                CustomRagdollManag.Invoke(ragdoll);

                // apply skin to ragdoll if we have one
                if (currentSkin != null && !fizzleWhenDead)
                {
                    try
                    {
                        currentSkin.ApplyTo(ragdoll);
                    }
                    catch
                    {
                        Debug.LogWarning("Failed to apply skin to ragdoll.");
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

        /// <summary>
        /// Called when the NPC dies. Must be implemented by derived classes.
        /// </summary>
        protected abstract void OnDie();

        #endregion Health System

        #region Utility Methods

        /// <summary>
        /// Updates the grounded state by performing a raycast.
        /// </summary>
        protected void UpdateGrounded()
        {
            isGrounded = Physics.Raycast(groundCheckPoint.position, Vector3.down, groundCheckDistance, groundLayer);
        }

        public Vector3 currentTargetLookAt;
        public float currentTargetLookAtSpeed = 5f;
        public float currentLookAtTime = 0f;

        /// <summary>
        /// Rotates the NPC to look at a target position, with optional turn speed.
        /// </summary>
        /// <param name="targetPosition">The position to look at.</param>
        /// <param name="turnSpeed">The speed of rotation.</param>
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

        /// <summary>
        /// Handles state changes for the NPC. Must be implemented by derived classes.
        /// </summary>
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

        /// <summary>
        /// Gets the current state of the NPC as a string.
        /// </summary>
        /// <returns>The current state.</returns>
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

        /// <summary>
        /// Gets whether the NPC is dead.
        /// </summary>
        public bool IsDead => isDead;

        public bool isBeingMindControlled => mindControl;

        /// <summary>
        /// Gets the current health value.
        /// </summary>
        public float CurrentHealth => currentHealth;

        /// <summary>
        /// Gets whether the NPC is grounded.
        /// </summary>
        public bool IsGrounded => isGrounded;

        /// <summary>
        /// the evil stuff
        /// </summary>
        public bool IsDangerous => isDangerous;

        /// <summary>
        /// combine yeah
        ///
        public bool IsCombine => isCombine;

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
