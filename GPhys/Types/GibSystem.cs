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
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using GPhys.PhysNetwork;
using GPhys.Types.Gore;
using GPhys.Types.Networking;
using GPhys.Types.Objects;
using GPhys.Types.Patches;
using GorillaLocomotion;
using GorillaNetworking;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace GPhys.Types
{
    public static class GibSystem
    {
        public class GibCollider : MonoBehaviour
        {
            public bool alien;
            private float nextContact;

            private void OnCollisionEnter(Collision collision)
            {
                if (Time.time < nextContact || collision.contactCount == 0 || collision.relativeVelocity.sqrMagnitude < 1f)
                    return;
                var contact = collision.GetContact(0);
                GoreFX.QueueContact(collision.collider, contact.point, contact.normal, .45f, alien);
                nextContact = Time.time + .2f;
            }
        }
        private static float defaultGibLifetime = 5f;
        private static int maxActiveGibs = 100;
        private static bool initialized;
        private static Transform containerTransform;
        private static readonly Dictionary<PhysicsMaterial, PhysicsMaterial> nonBouncyMaterials = new();
        private static PhysicsMaterial defaultNonBouncyMaterial;

        private static Dictionary<string, List<GameObject>> gibPrefabs = new Dictionary<string, List<GameObject>>();
        public static List<GibData> activeGibs = new List<GibData>();

        public struct GibData
        {
            public GameObject instance;
            public float expireTime;
            internal Collider[] Colliders;
        }

        public static void Init()
        {
            if (initialized) return;

            GameObject container = new GameObject("_GibSystemContainer");
            containerTransform = container.transform;
            GoreHost.ProjectContactDecal ??= DecalSystem.ProjectGibContact;
            Object.DontDestroyOnLoad(container);
            initialized = true;
        }

        public static void RegisterGibType(string id, GameObject prefab)
        {
            if (!initialized) Init();

            if (!gibPrefabs.ContainsKey(id))
            {
                gibPrefabs[id] = new List<GameObject>();
            }

            if (!gibPrefabs[id].Contains(prefab))
            {
                gibPrefabs[id].Add(prefab);
            }
        }

        public static void RegisterGibTypes(string id, IEnumerable<GameObject> prefabs)
        {
            if (!initialized) Init();

            if (!gibPrefabs.ContainsKey(id))
            {
                gibPrefabs[id] = new List<GameObject>();
            }

            foreach (var prefab in prefabs)
            {
                if (prefab != null && !gibPrefabs[id].Contains(prefab))
                {
                    gibPrefabs[id].Add(prefab);
                }
            }
        }

        public static GameObject SpawnGib(string gibType, Vector3 position, Quaternion rotation, float lifetime = -1f)
        {
            if (!initialized) Init();

            if (!gibPrefabs.ContainsKey(gibType) || gibPrefabs[gibType].Count == 0)
                return null;

            CleanExpiredGibs();
            if (activeGibs.Count >= maxActiveGibs)
                RemoveOldestGib();

            int prefabIndex = Random.Range(0, gibPrefabs[gibType].Count);
            GameObject selectedPrefab = gibPrefabs[gibType][prefabIndex];

            GameObject gibObj = Object.Instantiate(selectedPrefab, position, rotation, containerTransform);
            gibObj.transform.localScale *= 2.5f;
            gibObj.AddComponent<GibCollider>().alien = gibType.Contains("aliengib", StringComparison.OrdinalIgnoreCase);
            AttachProp(gibObj, gibObj.GetComponentInChildren<Rigidbody>());
            if (gibObj.GetComponentInChildren<SkinnedMeshRenderer>(true))
            {
                var ragdoll = gibObj.GetComponent<Ragdoll>() ?? gibObj.AddComponent<Ragdoll>();
            }
            var colliders = gibObj.GetComponentsInChildren<Collider>(true);
            foreach (var collider in colliders)
            {
                collider.includeLayers = Physics.AllLayers;
                collider.excludeLayers = 0;
                collider.sharedMaterial = NonBouncy(collider.sharedMaterial);
                if (!collider.enabled || !collider.gameObject.activeInHierarchy) continue;
                foreach (var active in activeGibs)
                    foreach (var other in active.Colliders ?? System.Array.Empty<Collider>())
                        if (other && other.enabled && other.gameObject.activeInHierarchy) Physics.IgnoreCollision(collider, other);
            }
            foreach (var body in gibObj.GetComponentsInChildren<Rigidbody>())
                body.maxDepenetrationVelocity = .5f;

            GibData data = new GibData
            {
                instance = gibObj,
                expireTime = Time.time + (lifetime > 0 ? lifetime : defaultGibLifetime),
                Colliders = colliders
            };
            activeGibs.Add(data);

            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gib, Vector3.zero, 15f, lifetime > 0 ? lifetime : defaultGibLifetime * 40, true, gibObj.transform);

            return gibObj;
        }

        internal static void AttachProp(GameObject root, Rigidbody body)
        {
            var prop = root.GetComponent<PhysicObject>() ?? root.AddComponent<PhysicObject>();
            prop.GibDebris = true;
            prop.rb = body;
            prop.surfaceType = ImpactSoundManager.SurfaceType.Flesh;
        }

        private static PhysicsMaterial NonBouncy(PhysicsMaterial source)
        {
            if (source && nonBouncyMaterials.TryGetValue(source, out var existing)) return existing;
            if (!source && defaultNonBouncyMaterial) return defaultNonBouncyMaterial;
            var material = source ? Object.Instantiate(source) : new PhysicsMaterial("Gib contact");
            material.bounciness = 0f;
            material.bounceCombine = PhysicsMaterialCombine.Minimum;
            if (source) nonBouncyMaterials.Add(source, material);
            else defaultNonBouncyMaterial = material;
            return material;
        }

        public static void SpawnGibs(string gibType, Vector3 position, int count,
                                     float force = 5f, float torque = 2f, float lifetime = -1f)
        {
            if (!initialized) Init();

            count = Mathf.Min(count, 20);

            for (int i = 0; i < count; i++)
            {
                Vector3 direction = Random.onUnitSphere;
                Quaternion rotation = Random.rotation;

                GameObject gib = SpawnGib(gibType, position, rotation, lifetime);

                if (gib != null)
                {
                    Rigidbody rb = gib.GetComponent<Rigidbody>();
                    if (rb != null)
                    {
                        rb.AddForce(direction * force * Random.Range(0.8f, 1.2f), ForceMode.Impulse);
                        rb.AddTorque(Random.onUnitSphere * torque * Random.Range(0.8f, 1.2f), ForceMode.Impulse);
                    }
                }
            }
        }

        public static void SpawnGibExplosion(string gibType, Vector3 position, int count,
                                            float explosionForce, float explosionRadius,
                                            float upwardModifier = 1f, float lifetime = -1f)
        {
            if (!initialized) Init();

            count = Mathf.Min(count, 30);

            for (int i = 0; i < count; i++)
            {
                Vector3 offset = Random.insideUnitSphere * 0.3f;
                GameObject gib = SpawnGib(gibType, position + offset, Random.rotation, lifetime);

                if (gib != null)
                {
                    Rigidbody rb = gib.GetComponent<Rigidbody>();
                    if (rb != null)
                    {
                        rb.AddExplosionForce(explosionForce, position, explosionRadius, upwardModifier, ForceMode.Impulse);
                    }
                }
            }
        }

        private static void CleanExpiredGibs()
        {
            float currentTime = Time.time;
            for (int i = activeGibs.Count - 1; i >= 0; i--)
            {
                if (activeGibs[i].instance == null || currentTime > activeGibs[i].expireTime)
                {
                    if (activeGibs[i].instance != null)
                        Object.Destroy(activeGibs[i].instance);

                    activeGibs.RemoveAt(i);
                }
            }
        }

        private static void RemoveOldestGib()
        {
            if (activeGibs.Count > 0)
            {
                if (activeGibs[0].instance != null)
                    Object.Destroy(activeGibs[0].instance);

                activeGibs.RemoveAt(0);
            }
        }

        public static void SetMaxActiveGibs(int max)
        {
            maxActiveGibs = Mathf.Max(10, max);
        }

        public static void SetDefaultLifetime(float seconds)
        {
            defaultGibLifetime = Mathf.Max(0.5f, seconds);
        }

        public static void ClearAllGibs()
        {
            foreach (var gib in activeGibs)
            {
                if (gib.instance != null)
                    Object.Destroy(gib.instance);
            }

            activeGibs.Clear();
        }

        public static void ClearGibType(string gibType)
        {
            if (gibPrefabs.ContainsKey(gibType))
            {
                gibPrefabs[gibType].Clear();
            }
        }

        public static int GetGibTypeCount(string gibType)
        {
            if (gibPrefabs.ContainsKey(gibType))
            {
                return gibPrefabs[gibType].Count;
            }
            return 0;
        }
    }
}

namespace GPhys.Types.Gore
{
    public static class GorillaGibber
    {
        public static readonly GConsole.ConVar gphys_gore_ragdoll_all_deaths = new("gphys_gore_ragdoll_all_deaths", "0",
            "1: every death drops a ragdoll corpse, even when the gib rig is not active.");
        public static readonly GConsole.ConVar gphys_gore_trace_cosmetics = new("gphys_gore_trace_cosmetics", "0",
            "1: log every cosmetic considered for a gib, ragdoll or corpse, and how many each piece copied.");
        public static readonly GConsole.ConVar gphys_gore_max_pieces = new("gphys_gore_max_pieces", "40",
            "Most torn-off parts and corpses kept in the world before the oldest are removed.");
        public static readonly GConsole.ConVar gphys_gore_volume = new("gphys_gore_volume", "1", "Volume of gore sounds (0-1).");
        public static readonly GConsole.ConVar gphys_gore_decal_scale = new("gphys_gore_decal_scale", "1", "Size multiplier for gore blood decals.");
        public static readonly GConsole.ConVar gphys_gore_knockdown_time = new("gphys_gore_knockdown_time", "4", "Default seconds a knocked-down player stays down.");

        private const float StateInterval = 3f, LethalDelay = .35f;
        private static readonly Dictionary<VRRig, GibBody> bodies = new();
        private static bool initialized, localDown, lastSentActive;
        private static Coroutine knockdown;
        internal static bool LocalOverlayVisible { get; private set; } = true;
        private static float nextState, nextActivation;

        public static bool LocalDown => localDown;

        public static void Init()
        {
            if (initialized) return;
            initialized = true;
            Monster.MonsterBundleAssets.Hook();
            GoreHost.ProjectDecal = (receiver, point, normal, size, tint) => DecalSystem.ProjectGore(receiver, point, normal, size, tint);
            GoreHost.ProjectContactDecal = DecalSystem.ProjectGibContact;
            GoreHost.AttachGibProp = GibSystem.AttachProp;
            GoreHost.BloodMaterial = variant => DecalSystem.GoreBloodMaterial(variant);
            GoreHost.Volume = () => Mathf.Clamp01(gphys_gore_volume.GetFloat());
            GoreHost.MaxPieces = () => Mathf.Clamp(gphys_gore_max_pieces.GetInt(), 2, 400);
            GoreHost.DecalScale = () => Mathf.Clamp(gphys_gore_decal_scale.GetFloat(), .1f, 5f);
            GoreHost.TraceCosmetics = () => gphys_gore_trace_cosmetics.GetBool();
            GoreHost.Log = message => GPhys.Log.Info("[GorillaGibber] " + message);
            GoreHost.PieceLayer = 0;
            int mask = Physics.DefaultRaycastLayers;
            int trigger = LayerMask.NameToLayer("Gorilla Trigger");
            if (trigger >= 0) mask &= ~(1 << trigger);
            GoreHost.SurfaceMask = mask;
            GoreHost.LocalId = () => PhysNetworking.SyncActive ? PhysNetworking.LocalNetworkId : null;
            GoreHost.PieceEvent = (piece, action, data) =>
            {
                try { if (piece && piece.NetId != null) Send(piece.NetId, action, data); }
                catch (Exception ex) { GPhys.Log.Warn($"[GorillaGibber] {action} for piece {piece?.NetId} not sent: {ex.Message}"); }
            };
            GoreRunner.Tick += Tick;
            GoreRunner.Ensure();
        }

        private static VRRig LocalRig => GorillaTagger.Instance ? GorillaTagger.Instance.offlineVRRig : null;

        private static bool IsLocal(VRRig rig) => rig && (rig == LocalRig || rig.isOfflineVRRig);

        private static string IdOf(VRRig rig)
        {
            if (!rig) return null;
            return IsLocal(rig) ? PhysNetworking.LocalNetworkId ?? "local" : rig.Creator?.UserId;
        }

        private static bool Allowed => !PhotonNetwork.InRoom || ModdingLockedMeasures.isInModdedLobby;

        internal static int FilmHolds;

        internal static Dictionary<VRRig, GibBody>.ValueCollection AllBodies => bodies.Values;

        public static GibBody Get(VRRig rig, bool create)
        {
            if (!rig) return null;
            if (bodies.TryGetValue(rig, out var body) && body) return body;
            bool ghost = rig.Creator is GhostNetPlayer;
            bool CosmeticsReady() => ghost ? rig && rig.gameObject.activeInHierarchy : GibRigCosmetics.Ready(rig);
            if (!create || !CosmeticsReady()) return null;
            Init();
            var source = BodySource(rig);
            if (!source) return null;
            body = rig.gameObject.AddComponent<GibBody>();
            body.Source = source;
            body.RigRoot = rig.transform;
            var mouth = rig.GetComponent<GorillaMouthFlap>();
            var eyes = rig.GetComponent<GorillaEyeExpressions>();
            Renderer animatedFace = null;
            body.ResolveFace = () =>
            {
                var target = mouth && mouth.targetFace ? mouth.targetFace : eyes ? eyes.targetFace : null;
                if (target)
                {
                    if (!animatedFace || animatedFace.gameObject != target)
                        animatedFace = target.GetComponent<Renderer>();
                    if (animatedFace && animatedFace != body.Source) return animatedFace;
                }
                return rig.faceSkin ? rig.faceSkin : rig.bodyRenderer ? rig.bodyRenderer.faceRenderer : null;
            };
            body.Face = body.ResolveFace();
            body.Shells = () => RigShells(rig);
            body.Owner = IdOf(rig);
            body.CosmeticsReady = CosmeticsReady;
            body.LocalPlayer = !ghost && IsLocal(rig);
            if (!ghost) body.EquippedCosmetics = () => GibRigCosmetics.EquippedRenderers(rig, body.LocalPlayer);
            body.ExcludeRenderer = r => Exclude(rig, r);
            if (ghost)
            {
                var motion = rig.GetComponent<GhostMotion>();
                if (motion) body.Velocity = () => motion.Velocity;
                body.OnLethalCut = _ => GhostPlayers.TryDamageLocal(body.Owner, 500f, "lethal cut");
            }
            else if (IsLocal(rig))
            {
                body.SetOverlayVisible(LocalOverlayVisible);
                ExcludePlayerLayers(rig);
                body.Velocity = () => GorillaTagger.Instance && GorillaTagger.Instance.rigidbody ? GorillaTagger.Instance.rigidbody.linearVelocity : Vector3.zero;
                body.IgnoreColliders = () => GTPlayer.Instance ? GTPlayer.Instance.GetComponentsInChildren<Collider>(true) : null;
                body.OnLethalCut = _ => GoreRunner.After(LethalDelay, DeathMGR.KillPlayer);
                body.OnArmTear = (cut, tear) => SendCut(IdOf(rig), cut, tear.Impulse, tear.Seed);
            }
            bodies[rig] = body;
            return body;
        }

        private static SkinnedMeshRenderer BodySource(VRRig rig)
        {
            var active = rig.bodyRenderer ? rig.bodyRenderer.ActiveBody : null;
            return Skinned(active) ? active : Skinned(rig.mainSkin) ? rig.mainSkin : null;
        }

        private static bool Skinned(SkinnedMeshRenderer renderer) => renderer && renderer.sharedMesh &&
            renderer.sharedMesh.bindposeCount > 1 && renderer.bones != null &&
            renderer.bones.Length >= renderer.sharedMesh.bindposeCount;

        private static void ExcludePlayerLayers(VRRig rig)
        {
            var colliders = new List<Collider>(rig.GetComponentsInChildren<Collider>(true));
            if (GTPlayer.Instance) colliders.AddRange(GTPlayer.Instance.GetComponentsInChildren<Collider>(true));
            foreach (var c in colliders)
            {
                int layer = c.gameObject.layer;
                if (layer != 0) GoreHost.SurfaceMask &= ~(1 << layer);
            }
        }

        private static readonly List<Renderer> ShellBuffer = new();

        private static IEnumerable<Renderer> RigShells(VRRig rig)
        {
            ShellBuffer.Clear();
            if (!rig) return ShellBuffer;
            void Add(Renderer r)
            {
                if (r && !ShellBuffer.Contains(r)) ShellBuffer.Add(r);
            }
            Add(rig.mainSkin);
            Add(rig.faceSkin);
            var br = rig.bodyRenderer;
            if (br)
            {
                Add(br.ActiveBody);
                Add(br.faceRenderer);
                Add(br.GetBody(GorillaBodyType.Default));
                Add(br.GetBody(GorillaBodyType.NoHead));
                Add(br.GetBody(GorillaBodyType.Skeleton));
            }
            return ShellBuffer;
        }

        private static bool Exclude(VRRig rig, Renderer r)
        {
            if (r.GetComponent<TMPro.TMP_Text>()) return true;
            if (r == rig.mainSkin) return true;
            var br = rig.bodyRenderer;
            if (r == rig.faceSkin || br && r == br.faceRenderer) return true;
            if (br && (r == br.GetBody(GorillaBodyType.Default) || r == br.GetBody(GorillaBodyType.NoHead) || r == br.GetBody(GorillaBodyType.Skeleton)))
                return true;
            return false;
        }

        public static bool Activate(VRRig rig, bool broadcast = true)
        {
            if (!Allowed) return false;
            var body = Get(rig, true);
            if (body == null || !body.Activate()) return false;
            if (broadcast) Send(IdOf(rig), "on", "");
            return true;
        }

        public static void Deactivate(VRRig rig, bool broadcast = true)
        {
            var body = Get(rig, false);
            if (body) body.Deactivate();
            if (broadcast) Send(IdOf(rig), "off", "");
        }

        public static bool PrePull(VRRig rig, GibCut cut, Transform point, float maxDistance = .35f, float maxAngle = 85f,
            bool broadcast = true)
        {
            if (!Allowed || !point) return false;
            var body = Get(rig, true);
            return body && body.PrePull(cut, point, maxDistance, maxAngle,
                broadcast ? tear => SendCut(IdOf(rig), cut, tear.Impulse, tear.Seed) : null);
        }

        internal static GibBody PlayerArmPullBody(VRRig rig) => Allowed && IsLocal(rig) ? Get(rig, false) : null;

        internal static void TryPropImpact(Vector3 point, Vector3 velocity, float impulse)
        {
            if (!Allowed || !ModdingLockedMeasures.isInModdedLobby || DeathMGR.alreadyDed || NpcPossession.Active ||
                GTHealth.godMode.GetBool() || velocity.sqrMagnitude < 16f || impulse < 12f) return;
            var rig = LocalRig;
            var body = Get(rig, false);
            if (!body) return;
            const float reach = .26f;
            bool left = body.TryGetArmGrab(true, point, reach, out int leftBone, out var leftPoint, allowWhilePulling: true);
            bool right = body.TryGetArmGrab(false, point, reach, out int rightBone, out var rightPoint, allowWhilePulling: true);
            int bone = left && (!right || (leftPoint - point).sqrMagnitude <= (rightPoint - point).sqrMagnitude)
                ? leftBone : right ? rightBone : -1;
            if (body.TryGetArmCut(bone, out var cut)) Cut(rig, cut, Vector3.ClampMagnitude(velocity, 18f));
        }

        internal static void SetLocalOverlayVisible(bool visible)
        {
            LocalOverlayVisible = visible;
            Get(LocalRig, false)?.SetOverlayVisible(visible);
        }

        internal static Transform LocalBlastHead
        {
            get
            {
                var proxy = Get(LocalRig, false)?.Proxy;
                return proxy ? proxy.Part(GibPart.Head) ?? proxy.Root?.transform : null;
            }
        }

        internal static bool TryExposedLocalBlastLimb(Vector3 origin, float radius, Func<Vector3, bool> exposed, out Vector3 point)
        {
            point = default;
            var body = ModdingLockedMeasures.isInModdedLobby && !DeathMGR.alreadyDed ? Get(LocalRig, false) : null;
            return body && body.TryExposedBlastLimb(origin, radius, exposed, out point);
        }

        internal static void BlastLocal(Vector3 origin, float radius, bool lethal, Func<Vector3, bool> exposed)
        {
            if (!Allowed || DeathMGR.alreadyDed || !ModdingLockedMeasures.isInModdedLobby) return;
            var rig = LocalRig;
            var body = Get(rig, true);
            if (!body) return;
            var oldProxy = body.Proxy;
            uint hits = body.Blast(origin, radius, lethal, exposed,
                (cut, impulse, seed) => SendCut(IdOf(rig), cut, impulse, seed));
            if (oldProxy && oldProxy != body.Proxy && body.Proxy)
            {
                var head = body.Proxy.Part(GibPart.Head) ?? body.Proxy.Root?.transform;
                RagdollCamera.Active?.Retarget(head);
                Send(IdOf(rig), "scatter", $"{hits:x};{(lethal ? 1 : 0)};{Vec(origin)}");
            }
        }

        internal static int BlastPieces(Vector3 origin, float radius, Func<GibPiece, Vector3, bool> exposed)
        {
            if (!Allowed) return 0;
            var proxies = new HashSet<GibPiece>();
            foreach (var body in bodies.Values) if (body && body.Proxy) proxies.Add(body.Proxy);
            int chopped = 0;
            foreach (var piece in new List<GibPiece>(GibRegistry.Pieces))
            {
                if (!piece || !piece.NetLocal || proxies.Contains(piece)) continue;
                if (piece.Blast(origin, radius, true, point => exposed == null || exposed(piece, point))) chopped++;
            }
            return chopped;
        }

        public static bool GiveUp(VRRig rig) => Get(rig, false)?.GiveUp() == true;

        public static IReadOnlyList<GibPiece> Slice(VRRig rig, Plane plane, Vector3 impulse = default, bool broadcast = true)
        {
            var body = Allowed ? Get(rig, true) : null;
            if (!body) return Array.Empty<GibPiece>();
            int seed = Random.Range(1, int.MaxValue);
            var pieces = body.Slice(plane, impulse, seed);
            if (broadcast && pieces.Count > 0 && rig.Creator is not GhostNetPlayer)
                Send(IdOf(rig), "slice", $"{Vec(plane.normal)};{F(plane.distance)};{Vec(impulse)};{seed.ToString(CultureInfo.InvariantCulture)}");
            return pieces;
        }

        public static GibPiece Cut(VRRig rig, GibCut cut, Vector3 impulse = default, bool broadcast = true)
        {
            if (!Allowed) return null;
            var body = Get(rig, true);
            if (body == null) return null;
            int seed = Random.Range(1, int.MaxValue);
            var piece = body.ApplyCut(cut, impulse, seed);
            if (broadcast && (piece || body.Active) && rig.Creator is not GhostNetPlayer) SendCut(IdOf(rig), cut, impulse, seed);
            return piece;
        }

        internal static void DropGhostCorpse(VRRig rig)
        {
            var body = Allowed ? Get(rig, true) : null;
            if (body) body.Die(body.CurrentVelocity, null, true, Random.Range(1, int.MaxValue));
        }

        private static void SendCut(string owner, GibCut cut, Vector3 impulse, int seed) =>
            Send(owner, "cut", $"{(int)cut};{seed.ToString(CultureInfo.InvariantCulture)};{Vec(impulse)}");

        public static void Knockdown(VRRig rig, Vector3 impulse, float seconds = -1f)
        {
            if (!Allowed) return;
            if (seconds <= 0f) seconds = Mathf.Max(.5f, gphys_gore_knockdown_time.GetFloat());
            if (IsLocal(rig)) KnockdownLocal(impulse, seconds);
            else Send(IdOf(rig), "knock", $"{F(seconds)};{Vec(impulse)}");
        }

        public static bool KnockdownLocal(Vector3 impulse, float seconds)
        {
            var rig = LocalRig;
            if (localDown || DeathMGR.alreadyDed || !rig || !GTPlayer.Instance) return false;
            var body = Get(rig, true);
            if (body == null) return false;
            var (eye, eyeRot, _) = EyeOffset(body);
            int nonce = Random.Range(1, int.MaxValue);
            var proxy = body.BeginProxy(body.CurrentVelocity + impulse, false, nonce);
            if (!proxy) return false;
            localDown = true;
            var head = proxy.Part(GibPart.Head) ? proxy.Part(GibPart.Head) : proxy.Root.transform;
            RagdollCamera.Begin(head, eye, eyeRot, true);
            GoreAudio.Play("gore_thud", proxy.Root.position, .8f, 2f, 30f, .05f);
            Send(PhysNetworking.LocalNetworkId, "down", $"{F(seconds)};{proxy.EncodePose()};{nonce.ToString(CultureInfo.InvariantCulture)}");
            TeleportPatch.TeleportGTPlayer(new Vector3(0, 300, 0), true);
            knockdown = GoreRunner.Instance.StartCoroutine(KnockdownRoutine(body, seconds));
            return true;
        }

        private static IEnumerator KnockdownRoutine(GibBody body, float seconds)
        {
            float t = 0f;
            while (body && body.Proxy && localDown)
            {
                var proxy = body.Proxy;
                if (GTPlayer.Instance) GTPlayer.Instance.DoLaunch(Vector3.zero);
                t += Time.deltaTime;
                bool settled = proxy.Root && proxy.Root.linearVelocity.magnitude < .5f;
                if (t >= seconds && (settled || t > seconds + 4f)) break;
                yield return null;
            }
            knockdown = null;
            if (localDown) StandUp(body, body ? body.Proxy : null);
        }

        private static void StandUp(GibBody body, GibPiece proxy)
        {
            Vector3 target = proxy && proxy.Root ? proxy.Root.position : GTPlayer.Instance.transform.position;
            int mask = GTPlayer.Instance ? (int)GTPlayer.Instance.locomotionEnabledLayers : Physics.DefaultRaycastLayers;
            if (Physics.Raycast(target + Vector3.up * .5f, Vector3.down, out var hit, 3f, mask, QueryTriggerInteraction.Ignore))
                target = hit.point + Vector3.up * .55f;
            else target += Vector3.up * .3f;
            localDown = false;
            if (body) body.EndProxy();
            RagdollCamera.End(true);
            TeleportPatch.TeleportGTPlayer(target, true);
            GTHealth.LastPlayerSpawnTime = Time.time;
            Send(PhysNetworking.LocalNetworkId, "up", "");
        }

        private static (Vector3 offset, Quaternion rotation, Transform bone) EyeOffset(GibBody body)
        {
            var cam = Camera.main;
            Transform head = null;
            var bones = body.Source ? body.Source.bones : null;
            if (bones != null)
            {
                int best = int.MaxValue;
                foreach (var b in bones)
                {
                    if (!b || GibParts.Classify(b.name) != GibPart.Head) continue;
                    int depth = 0;
                    for (var t = b; t.parent; t = t.parent) depth++;
                    if (depth < best) { best = depth; head = b; }
                }
            }
            if (!head || !cam) return (new Vector3(0, .06f, .08f), Quaternion.identity, head);
            var inv = Quaternion.Inverse(head.rotation);
            return (inv * (cam.transform.position - head.position), inv * cam.transform.rotation, head);
        }

        public static bool BeginLocalDeath(Vector3 velocity)
        {
            var rig = LocalRig;
            if (!rig) return false;
            bool all = gphys_gore_ragdoll_all_deaths.GetBool();
            var body = Get(rig, all || localDown);
            if (body == null) return false;
            if (!body.Active && !body.Proxy && !all) return false;

            bool wasDown = localDown;
            var (eye, eyeRot, _) = EyeOffset(body);
            if (wasDown)
            {
                localDown = false;
                if (knockdown != null) GoreRunner.Instance.StopCoroutine(knockdown);
                knockdown = null;
                RagdollCamera.Active?.ReleaseMainMask();
            }
            int nonce = Random.Range(1, int.MaxValue);
            var corpse = body.Die(velocity, null, true, nonce);
            if (!corpse)
            {
                RagdollCamera.End(false);
                return false;
            }
            Send(PhysNetworking.LocalNetworkId, "die", $"{Vec(velocity)};{corpse.EncodePose()};{nonce.ToString(CultureInfo.InvariantCulture)}");
            var head = body.FindHead();
            if (!head) head = corpse.Root ? corpse.Root.transform : corpse.transform;
            if (RagdollCamera.Active && wasDown) RagdollCamera.Active.Retarget(head, eye, eyeRot);
            else RagdollCamera.Begin(head, eye, eyeRot, false);
            lastSentActive = false;
            return true;
        }

        public static void EndLocalDeath()
        {
            Get(LocalRig, false)?.EndDeathHold();
            RagdollCamera.End(true);
        }

        private static void Tick()
        {
            List<VRRig> dead = null;
            foreach (var pair in bodies)
            {
                var rig = pair.Key; var body = pair.Value;
                if (!rig || !body) { (dead ??= new List<VRRig>()).Add(rig); continue; }
                string owner = IdOf(rig);
                if (owner != body.Owner || !rig.gameObject.activeInHierarchy)
                {
                    body.Filming = false;
                    if (body.Active || body.Proxy || body.Holding) body.Deactivate();
                    body.Owner = owner;
                }
                if (!body.Active && !body.Proxy)
                {
                    var source = BodySource(rig);
                    if (source && source != body.Source) body.Source = source;
                }
            }
            if (dead != null) foreach (var r in dead) bodies.Remove(r);
            KeepActive();

            var local = Get(LocalRig, false);
            if (local && local.Filming) return;
            bool active = local && local.Active;
            if (Time.unscaledTime >= nextState || active != lastSentActive)
            {
                nextState = Time.unscaledTime + StateInterval;
                if (active || lastSentActive)
                    Send(PhysNetworking.LocalNetworkId, "state", active ? "1;" + local.CutMask.ToString("x", CultureInfo.InvariantCulture) : "0;0");
                lastSentActive = active;
            }
        }

        private static void KeepActive()
        {
            if (!Allowed)
            {
                if (FilmHolds > 0) return;
                foreach (var body in bodies.Values) if (body && body.Active) body.Deactivate();
                return;
            }
            if (Time.unscaledTime < nextActivation) return;
            nextActivation = Time.unscaledTime + .1f;
            Ensure(LocalRig, DeathMGR.alreadyDed || localDown);
            if (PhotonNetwork.InRoom)
                foreach (var rig in VRRigCache.ActiveRigs)
                    if (rig && rig.Creator is GhostNetPlayer) Ensure(rig, false);
        }

        private static void Ensure(VRRig rig, bool wait)
        {
            if (wait || !rig || !rig.gameObject.activeInHierarchy) return;
            var body = Get(rig, true);
            if (body && !body.Filming && !body.Active && !body.Proxy && !body.Holding) body.Activate();
        }

        private static void Send(string target, string action, string data, bool snapshot = false)
        {
            if (string.IsNullOrEmpty(target) || !Allowed || FilmHolds > 0) return;
            PhysNetworking.SendGibPacket(target, action, data ?? "", snapshot);
        }

        internal static void Receive(string sender, string target, string action, string data)
        {
            if (!Allowed) return;
            GoreHost.NetCreator = sender;
            try { ReceiveAs(sender, target, action, data); }
            finally { GoreHost.NetCreator = null; }
        }

        private static void ReceiveAs(string sender, string target, string action, string data)
        {
            if (action is "chop" or "pslice" or "gone")
            {
                ReceivePiece(sender, target, action, data);
                return;
            }
            bool fromVictim = sender == target;
            bool targetIsMe = target == PhysNetworking.LocalNetworkId;
            var rig = targetIsMe ? LocalRig : PhysNetworking.FindGibRig(target);
            if (!rig) return;
            if (bodies.TryGetValue(rig, out var filming) && filming && filming.Filming) return;
            var f = (data ?? "").Split(';');
            try
            {
                switch (action)
                {
                    case "on":
                        Get(rig, true)?.Activate();
                        break;
                    case "off":
                        Get(rig, false)?.Deactivate();
                        break;
                    case "cut":
                        if (f.Length >= 3 && int.TryParse(f[0], out int c) && c >= 0 && c < GibParts.CutCount &&
                            int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed) && TryVec(f[2], out var impulse))
                            Get(rig, true)?.ApplyCut((GibCut)c, Vector3.ClampMagnitude(impulse, 30f), seed);
                        break;
                    case "scatter":
                        if (fromVictim && !targetIsMe && f.Length == 3 && f[1] is "0" or "1" &&
                            uint.TryParse(f[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint cuts) &&
                            TryVec(f[2], out var origin)) Get(rig, false)?.ScatterProxy(cuts, origin, f[1] == "1");
                        break;
                    case "slice":
                        if (f.Length == 4 && TryVec(f[0], out var normal) && normal.sqrMagnitude is > .99f and < 1.01f &&
                            TryF(f[1], out float distance) && TryVec(f[2], out var sliceImpulse) &&
                            int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int sliceSeed))
                            Get(rig, true)?.Slice(new Plane(normal, distance), Vector3.ClampMagnitude(sliceImpulse, 30f), sliceSeed);
                        break;
                    case "knock":
                        if (targetIsMe && f.Length >= 2 && TryF(f[0], out float secs) && TryVec(f[1], out var push))
                        {
                            GoreHost.NetCreator = null;
                            KnockdownLocal(Vector3.ClampMagnitude(push, 30f), Mathf.Clamp(secs, .5f, 20f));
                        }
                        break;
                    case "down":
                        if (fromVictim && !targetIsMe && f.Length >= 2)
                        {
                            var proxy = Get(rig, true)?.BeginProxy(Vector3.zero, true, Nonce(f, 2));
                            proxy?.ApplyPose(f[1], true);
                        }
                        break;
                    case "pose":
                        if (fromVictim && !targetIsMe) Get(rig, false)?.Proxy?.ApplyPose(data, false);
                        break;
                    case "up":
                        if (fromVictim && !targetIsMe) Get(rig, false)?.EndProxy();
                        break;
                    case "die":
                        if (fromVictim && !targetIsMe && f.Length >= 2 && TryVec(f[0], out var vel))
                            Get(rig, true)?.Die(Vector3.ClampMagnitude(vel, 40f), f[1], true, Nonce(f, 2));
                        break;
                    case "state":
                        if (fromVictim && !targetIsMe && f.Length >= 2) SyncState(rig, f[0] == "1", f[1]);
                        break;
                }
            }
            catch (Exception ex)
            {
                GPhys.Log.Warn($"[GorillaGibber] {action} for {target} failed: {ex}");
            }
        }

        private static int Nonce(string[] f, int index) =>
            f.Length > index && int.TryParse(f[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0;

        private static void ReceivePiece(string sender, string id, string action, string data)
        {
            var piece = GibRegistry.FindNet(id);
            if (!piece || piece.NetOwner != sender) return;
            var f = (data ?? "").Split(';');
            try
            {
                switch (action)
                {
                    case "chop":
                        if (f.Length == 3 && f[1] is "0" or "1" &&
                            uint.TryParse(f[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint cuts) &&
                            TryVec(f[2], out var origin))
                            ReplaceProxy(piece, piece.Chop(cuts & 0x3f, origin, f[1] == "1"));
                        break;
                    case "pslice":
                        if (f.Length == 4 && TryVec(f[0], out var normal) && normal.sqrMagnitude is > .99f and < 1.01f &&
                            TryF(f[1], out float distance) && TryVec(f[2], out var impulse) &&
                            int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed))
                            piece.Slice(new Plane(normal, distance), Vector3.ClampMagnitude(impulse, 30f), seed);
                        break;
                    case "gone":
                        UnityEngine.Object.Destroy(piece.gameObject);
                        break;
                }
            }
            catch (Exception ex)
            {
                GPhys.Log.Warn($"[GorillaGibber] {action} for piece {id} failed: {ex}");
            }
        }

        private static void ReplaceProxy(GibPiece old, GibPiece rest)
        {
            if (!rest) return;
            foreach (var body in bodies.Values)
                if (body && body.Proxy == old) body.ReplaceProxy(rest);
        }

        private static void SyncState(VRRig rig, bool active, string cuts)
        {
            uint mask = 0;
            if (active && (!uint.TryParse(cuts, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out mask) || mask == 0)) return;
            var body = Get(rig, active);
            if (body == null) return;
            if (!active) { if (body.Active) body.Deactivate(); return; }
            if (body.Proxy || (mask & ~body.CutMask) == 0 || !body.Activate()) return;
            for (int c = 0; c < GibParts.CutCount; c++)
            {
                if ((mask & (1u << c)) == 0 || (body.CutMask & (1u << c)) != 0) continue;
                if ((GibParts.Detaches((GibCut)c) & body.PartsLeft) == 0) continue;
                body.ApplyCut((GibCut)c, Vector3.zero, c * 7919 + 1, false, false);
            }
        }

        private static string F(float v) => v.ToString("F3", CultureInfo.InvariantCulture);
        private static string Vec(Vector3 v) => $"{F(v.x)},{F(v.y)},{F(v.z)}";
        private static bool TryF(string s, out float v) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && float.IsFinite(v);

        private static bool TryVec(string s, out Vector3 v)
        {
            v = default;
            var p = s.Split(',');
            if (p.Length != 3 || !TryF(p[0], out float x) || !TryF(p[1], out float y) || !TryF(p[2], out float z)) return false;
            v = new Vector3(x, y, z);
            return true;
        }

        public static void RegisterCommands(Action<string, Action<object[]>> register)
        {
            Init();
            register("gib_on", args => ForTargets(args, 0, rig => Report(Activate(rig), rig, "gib rig on")));
            register("gib_off", args => ForTargets(args, 0, rig => { Deactivate(rig); Report(true, rig, "gib rig off"); }));
            register("gib_cut", args =>
            {
                string which = args.Length > 0 ? args[0]?.ToString() : "random";
                ForTargets(args, 1, rig =>
                {
                    GibCut cut;
                    if (string.Equals(which, "random", StringComparison.OrdinalIgnoreCase)) cut = (GibCut)Random.Range(0, GibParts.CutCount);
                    else if (!GibParts.TryParseCut(which, out cut)) { Log("Usage: gib_cut <arml|armr|forearml|forearmr|head|waist|random> [me|all|near|name]"); return; }
                    Report(Cut(rig, cut), rig, "tore off " + cut);
                });
            });
            register("gib_down", args =>
            {
                float secs = args.Length > 0 && TryF(args[0]?.ToString(), out float s) ? s : -1f;
                ForTargets(args, 1, rig => { Knockdown(rig, Random.onUnitSphere * 2f + Vector3.up * 2f, secs); Report(true, rig, "knocked down"); });
            });
            register("gib_die", _ => DeathMGR.KillPlayer());
            register("gib_clear", _ => { GibRegistry.Clear(); Log("Cleared gore."); });
            register("gib_test", _ =>
            {
                var rig = LocalRig;
                if (!Activate(rig)) { Log("Could not activate the gib rig (not in a modded lobby, or the body mesh is unreadable)."); return; }
                GoreRunner.After(.6f, () => Cut(rig, GibCut.ArmL));
                GoreRunner.After(2.4f, () => Cut(rig, GibCut.ForearmR));
                GoreRunner.After(4.5f, () => Cut(rig, GibCut.Waist));
                Log("Gib test: left arm, right forearm, then ripped in half.");
            });
        }

        internal static bool LocalHandLost(bool left)
        {
            if (!Allowed || DeathMGR.alreadyDed) return false;
            var body = Get(LocalRig, false);
            return body && body.Active && !body.Proxy && !GibParts.Has(body.IntactParts, left ? GibPart.HandL : GibPart.HandR);
        }

        [HarmonyPatch]
        private static class SeveredHandLocomotion
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(GTPlayer.HandState), nameof(GTPlayer.HandState.FirstIteration));
                yield return AccessTools.Method(typeof(GTPlayer.HandState), nameof(GTPlayer.HandState.FinalizeHandPosition));
            }

            private static void Prefix(ref GTPlayer.HandState __instance, out bool __state)
            {
                __state = __instance.isHolding;
                if (LocalHandLost(__instance.isLeftHand)) __instance.isHolding = true;
            }

            private static void Postfix(ref GTPlayer.HandState __instance, bool __state) => __instance.isHolding = __state;
        }

        private static void Report(bool ok, VRRig rig, string what) =>
            Log((ok ? "" : "Could not do it: ") + what + " (" + (IsLocal(rig) ? "you" : rig.Creator?.NickName ?? "player") + ")");

        private static void Log(string message)
        {
            if (GConsole.Instance) GConsole.Instance.Log(message);
            else GPhys.Log.Info(message);
        }

        private static void ForTargets(object[] args, int index, Action<VRRig> action)
        {
            string who = args.Length > index ? args[index]?.ToString() ?? "me" : "me";
            foreach (var rig in Targets(who)) action(rig);
        }

        private static IEnumerable<VRRig> Targets(string who)
        {
            var local = LocalRig;
            who = (who ?? "me").Trim().ToLowerInvariant();
            if (who == "me" || who == "self") { if (local) yield return local; yield break; }
            var remotes = new List<VRRig>();
            if (VRRigCache.isInitialized)
                foreach (var r in VRRigCache.ActiveRigs)
                    if (r && r != local && r.isActiveAndEnabled) remotes.Add(r);
            if (who == "all")
            {
                if (local) yield return local;
                foreach (var r in remotes) yield return r;
                yield break;
            }
            if (who == "near" || who == "others")
            {
                if (who == "others") { foreach (var r in remotes) yield return r; yield break; }
                VRRig best = null; float bestD = float.MaxValue;
                var from = local ? local.transform.position : Vector3.zero;
                foreach (var r in remotes)
                {
                    float d = (r.transform.position - from).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = r; }
                }
                if (best) yield return best;
                yield break;
            }
            foreach (var r in remotes)
                if ((r.Creator?.NickName ?? "").ToLowerInvariant().Contains(who)) yield return r;
        }
    }

    public sealed class GibBody : MonoBehaviour
    {
        private static readonly GibCut[] BlastOrder =
            { GibCut.ForearmL, GibCut.ForearmR, GibCut.ArmL, GibCut.ArmR, GibCut.Head };

        private Vector3 deathBlastVelocity;
        private uint proxyCuts;

        internal bool TryExposedBlastLimb(Vector3 origin, float radius, Func<Vector3, bool> exposed, out Vector3 point)
        {
            point = default;
            if (!Active && !Proxy) return false;
            float nearest = radius * radius;
            bool found = false;
            foreach (var cut in BlastOrder)
            {
                if (cut == GibCut.Head || !TryBlastPoint(cut, origin, out var sample)) continue;
                float distance = (sample - origin).sqrMagnitude;
                if (distance > nearest || !exposed(sample)) continue;
                nearest = distance;
                point = sample;
                found = true;
            }
            return found;
        }

        internal uint Blast(Vector3 origin, float radius, bool lethal, Func<Vector3, bool> exposed,
            Action<GibCut, Vector3, int> report = null)
        {
            GiveUp();
            if (!Proxy && !Activate()) return 0;
            var points = new Vector3[BlastOrder.Length];
            uint cuts = 0;
            for (int i = 0; i < BlastOrder.Length; i++)
            {
                var cut = BlastOrder[i];
                if (!TryBlastPoint(cut, origin, out points[i])) continue;
                if (lethal || cut != GibCut.Head && (points[i] - origin).sqrMagnitude <= radius * radius && exposed(points[i]))
                    cuts |= 1u << (int)cut;
            }

            if (lethal)
            {
                var center = Proxy && Proxy.Root ? Proxy.Root.position : Source.bounds.center;
                deathBlastVelocity = BlastVelocity(origin, center, true);
            }
            if (cuts == 0) return 0;
            if (Proxy) ScatterProxy(cuts, origin, lethal);
            else
            {
                for (int i = 0; i < BlastOrder.Length; i++)
                {
                    var cut = BlastOrder[i];
                    if ((cuts & (1u << (int)cut)) == 0) continue;
                    int seed = Random.Range(1, int.MaxValue);
                    var impulse = BlastVelocity(origin, points[i], lethal);
                    if (ApplyCut(cut, impulse, seed, true, false, null, notifyLethal: false)) report?.Invoke(cut, impulse, seed);
                }
            }
            GoreFX.Droplets(origin, Vector3.up, 32, 2f, 6f);
            return cuts;
        }

        internal void ScatterProxy(uint cuts, Vector3 origin, bool lethal)
        {
            if (!Proxy) return;
            var replacement = Proxy.Scatter(cuts, origin, lethal);
            if (replacement)
            {
                Proxy = replacement;
                if (!lethal) proxyCuts |= cuts;
            }
        }

        internal void ReplaceProxy(GibPiece replacement)
        {
            if (Proxy && replacement) Proxy = replacement;
        }

        private void RestoreProxyCuts()
        {
            uint cuts = proxyCuts;
            proxyCuts = 0;
            foreach (var cut in BlastOrder)
                if ((cuts & (1u << (int)cut)) != 0)
                    ApplyCut(cut, Vector3.zero, (int)cut * 7919 + 1, false, false, null, notifyLethal: false);
        }

        private bool TryBlastPoint(GibCut cut, Vector3 origin, out Vector3 point)
        {
            point = default;
            var part = RootPart(cut);
            if (Proxy)
            {
                var bone = Proxy.Part(part);
                if (!bone) return false;
                point = bone.TryGetComponent<Collider>(out var collider) ? collider.ClosestPoint(origin) : bone.position;
                return true;
            }
            if (!GibParts.Has(IntactParts, part)) return false;

            var bones = Source.bones;
            float best = float.PositiveInfinity;
            for (int i = 0; i < bones.Length && i < data.BoneParts.Length; i++)
            {
                if (!bones[i] || data.BoneParts[i] != part) continue;
                var start = bones[i].position;
                var end = part switch
                {
                    GibPart.UpperArmL => FindBone(GibPart.ForearmL, start),
                    GibPart.UpperArmR => FindBone(GibPart.ForearmR, start),
                    GibPart.ForearmL => FindBone(GibPart.HandL, start),
                    GibPart.ForearmR => FindBone(GibPart.HandR, start),
                    _ => start
                };
                var limb = end - start;
                float length = limb.sqrMagnitude;
                var nearest = length > 1e-6f ? start + limb * Mathf.Clamp01(Vector3.Dot(origin - start, limb) / length) : start;
                float distance = (nearest - origin).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                point = nearest;
            }
            return !float.IsPositiveInfinity(best);

            Vector3 FindBone(GibPart wanted, Vector3 fallback)
            {
                for (int b = 0; b < bones.Length && b < data.BoneParts.Length; b++)
                    if (bones[b] && data.BoneParts[b] == wanted) return bones[b].position;
                return fallback;
            }
        }

        internal static Vector3 BlastVelocity(Vector3 origin, Vector3 point, bool lethal)
        {
            var direction = point - origin;
            return (direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.up) * (lethal ? 12f : 6f) + Vector3.up * 2f;
        }

        [Flags]
        private enum Hidden { None = 0, Body = 1, Detached = 2, Proxy = 4, Hold = 8, PrePull = 16, Shell = 32 }

        public SkinnedMeshRenderer Source;
        public Transform RigRoot;
        public Renderer Face;
        internal bool LocalPlayer;
        internal bool Filming;
        internal Func<Renderer> ResolveFace;
        public Func<IEnumerable<Renderer>> Shells;
        public string Owner;
        public Func<bool> CosmeticsReady;
        public Func<IEnumerable<(Renderer Renderer, GibPart Part)>> EquippedCosmetics;
        public Func<Renderer, bool> ExcludeRenderer;
        public Func<IEnumerable<Collider>> IgnoreColliders;
        public Func<Vector3> Velocity;
        public Action<GibCut> OnLethalCut;
        internal Action<GibCut, GibTear> OnArmTear;

        private static readonly Dictionary<Mesh, GoreMeshData> BaseCache = new();
        private GoreMeshData baseData, data;
        private Mesh baseMesh;
        private SkinnedMeshRenderer overlay;
        private Mesh overlayMesh;
        private readonly Dictionary<Renderer, (Hidden why, bool wasForcedOff)> hidden = new();
        private readonly List<Transform> wounds = new();
        private float holdUntil;
        private Vector3 lastRigPos, trackedVelocity;
        private bool trackedOnce;
        private Material[] lastSourceMaterials;
        private readonly List<Material> sourceMaterials = new(4);
        private GibPrePull prePull;
        private bool overlayVisible = true;
        private float nextShellScan;

        private static readonly HashSet<Renderer> GoreHidden = new();
        internal static bool HiddenByGore(Renderer r) => r && GoreHidden.Contains(r);

        public bool Active => overlay;
        public bool Holding => holdUntil > 0f;
        public uint CutMask { get; private set; }
        public uint PartsLeft => Active ? data.Parts : GibParts.All;
        internal uint IntactParts
        {
            get
            {
                uint parts = PartsLeft;
                for (int i = 0; i < GibParts.CutCount; i++)
                    if ((CutMask & (1u << i)) != 0) parts &= ~GibParts.Detaches((GibCut)i);
                return parts;
            }
        }
        public GibPiece Proxy { get; private set; }
        public SkinnedMeshRenderer Overlay => overlay;
        public bool IsPrePulling => prePull != null;

        public Vector3 CurrentVelocity => Velocity?.Invoke() ?? trackedVelocity;

        private static readonly HashSet<Mesh> UnsplitWarned = new();

        private bool LoadBase()
        {
            if (!Source || !Source.sharedMesh) return false;
            var mesh = Source.sharedMesh;
            if (baseData != null && baseMesh == mesh) return true;
            if (!BaseCache.TryGetValue(mesh, out var d))
            {
                d = GoreMeshData.FromMesh(mesh, Source.bones);
                if (d == null)
                {
                    GoreHost.Log?.Invoke($"Body mesh {mesh.name} is not CPU readable; gibs are unavailable for it.");
                    BaseCache[mesh] = d;
                }
                else if (!d.HasSplitParts)
                {
                    if (UnsplitWarned.Add(mesh))
                        GoreHost.Log?.Invoke($"Body mesh {mesh.name} classified as torso only " +
                            $"({(Source.bones?.Length ?? 0)} bones for {mesh.bindposeCount} bindposes); waiting for the rig to finish.");
                    return false;
                }
                else BaseCache[mesh] = d;
            }
            baseData = d;
            baseMesh = mesh;
            return d != null;
        }

        public bool Activate()
        {
            if (CosmeticsReady?.Invoke() == false) return false;
            if (Active) return true;
            if (!LoadBase()) return false;
            data = baseData.Clone();
            CutMask = 0;
            var go = new GameObject("GPhys Gib Body") { layer = Source.gameObject.layer };
            go.transform.SetParent(Source.transform.parent, false);
            go.transform.localPosition = Source.transform.localPosition;
            go.transform.localRotation = Source.transform.localRotation;
            go.transform.localScale = Source.transform.localScale;
            overlay = go.AddComponent<SkinnedMeshRenderer>();
            overlay.bones = Source.bones;
            overlay.rootBone = Source.rootBone;
            overlay.localBounds = Source.localBounds;
            overlay.shadowCastingMode = Source.shadowCastingMode;
            RebuildOverlay();
            Hide(Source, Hidden.Body);
            HideShells();
            go.SetActive(overlayVisible);
            return true;
        }

        private void HideShells()
        {
            if (ResolveFace != null) Face = ResolveFace();
            bool showFace = overlayVisible && GibParts.Has(PartsLeft, GibPart.Head);
            if (Face && Face != Source)
            {
                if (showFace) Unhide(Face, Hidden.Shell);
                else Hide(Face, Hidden.Shell);
                if (Proxy) Hide(Face, Hidden.Proxy);
            }
            var shells = Shells?.Invoke();
            if (shells == null) return;
            foreach (var r in shells)
                if (r && r != overlay && r != Face) Hide(r, Hidden.Shell);
        }

        internal void SetOverlayVisible(bool visible)
        {
            overlayVisible = visible;
            if (overlay) overlay.gameObject.SetActive(visible);
            if (overlay) HideShells();
        }

        public void Deactivate()
        {
            GiveUp();
            holdUntil = 0f;
            deathBlastVelocity = Vector3.zero;
            proxyCuts = 0;
            EndProxy();
            foreach (var w in wounds) if (w) Destroy(w.gameObject);
            wounds.Clear();
            DestroyOverlay();
            Unhide(Hidden.Body | Hidden.Detached | Hidden.Proxy | Hidden.Hold | Hidden.Shell);
            CutMask = 0;
        }

        private void DestroyOverlay()
        {
            if (overlay)
            {
                overlay.enabled = false;
                Destroy(overlay.gameObject);
            }
            if (overlayMesh) Destroy(overlayMesh);
            overlay = null;
            overlayMesh = null;
            data = null;
        }

        private void RebuildOverlay()
        {
            if (!overlay) return;
            var old = overlayMesh;
            overlayMesh = data.ToMesh("GPhys Gib Body");
            overlay.sharedMesh = overlayMesh;
            if (old) Destroy(old);
            lastSourceMaterials = null;
            SyncMaterials();
            GibPiece.CopyMaterialProperties(Source, overlay);
            if (Face && !GibParts.Has(data.Parts, GibPart.Head)) Hide(Face, Hidden.Detached);
        }

        private void SyncMaterials()
        {
            if (!overlay || !Source) return;
            Source.GetSharedMaterials(sourceMaterials);
            if (lastSourceMaterials != null && SameMaterials(sourceMaterials, lastSourceMaterials)) return;
            var src = lastSourceMaterials = sourceMaterials.ToArray();
            int subs = data.Submeshes.Length;
            var mats = new Material[subs + 1];
            for (int i = 0; i < subs; i++) mats[i] = src.Length > 0 ? src[Mathf.Min(i, src.Length - 1)] : GoreAssets.Flesh;
            mats[subs] = GoreAssets.Flesh;
            if (mats.Length > 2) mats[2] = GoreAssets.Transparent;
            overlay.sharedMaterials = mats;
        }

        private static bool SameMaterials(List<Material> a, Material[] b)
        {
            if (a.Count != b.Length) return false;
            for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private Matrix4x4 BoneMatrix(GoreMeshData d, int bone, Transform[] pose = null)
        {
            var bones = pose ?? Source.bones;
            return bone >= 0 && bone < bones.Length && bones[bone] ? bones[bone].localToWorldMatrix * d.Bindposes[bone] : Source.localToWorldMatrix;
        }

        private Transform Bone(int index)
        {
            var bones = Source.bones;
            return index >= 0 && index < bones.Length && bones[index] ? bones[index] : Source.transform;
        }

        private List<Collider> Ignored()
        {
            var list = new List<Collider>();
            if (RigRoot) list.AddRange(RigRoot.GetComponentsInChildren<Collider>(true));
            var extra = IgnoreColliders?.Invoke();
            if (extra != null) list.AddRange(extra);
            return list;
        }

        public bool PrePull(GibCut cut, Transform point, float maxDistance = .35f, float maxAngle = 85f) =>
            PrePull(cut, point, maxDistance, maxAngle, null);

        internal bool TryGetArmGrab(bool leftArm, Vector3 hand, float reach, out int bone, out Vector3 contact,
            bool allowWhilePulling = false)
        {
            bone = -1;
            contact = default;
            return Active && Source && !Proxy && !Holding && (prePull == null || allowWhilePulling) &&
                GibArmGrab.Find(data, Source.bones, Source.localToWorldMatrix, leftArm, hand, reach, IntactParts, out bone, out contact);
        }

        internal bool PrePullArm(Transform hand, int bone, Vector3 contact, Action<GibTear> onTear)
        {
            if (!TryGetArmCut(bone, out var cut)) return false;
            return PrePull(cut, hand, .35f, 85f, tear =>
            {
                OnArmTear?.Invoke(cut, tear);
                onTear?.Invoke(tear);
            }, bone, contact);
        }

        internal bool TryGetArmCut(int bone, out GibCut cut)
        {
            cut = default;
            if (!Active || bone < 0 || bone >= data.BoneParts.Length) return false;
            switch (data.BoneParts[bone])
            {
                case GibPart.UpperArmL: cut = GibCut.ArmL; break;
                case GibPart.UpperArmR: cut = GibCut.ArmR; break;
                case GibPart.ForearmL or GibPart.HandL: cut = GibCut.ForearmL; break;
                case GibPart.ForearmR or GibPart.HandR: cut = GibCut.ForearmR; break;
                default: return false;
            }
            return true;
        }

        internal bool PrePull(GibCut cut, Transform point, float maxDistance, float maxAngle, Action<GibTear> onTear,
            int contactedBone = -1, Vector3 contact = default)
        {
            uint parts = GibParts.Detaches(cut) & IntactParts;
            if (!isActiveAndEnabled || !Source || prePull != null || Proxy || Holding || !point || parts == 0 ||
                !float.IsFinite(maxDistance) || maxDistance <= 0f || !(maxAngle > 0f && maxAngle <= 180f) || !Activate())
                return false;

            var pull = GibPrePull.Create(cut, parts, point, overlay.transform, Source.bones, data.BoneParts, RootPart(cut),
                maxDistance, maxAngle, onTear, contactedBone, contact);
            if (pull == null) return false;
            var cosmetics = CollectCosmetics();
            prePull = pull;
            foreach (var cosmetic in cosmetics)
                if (GibParts.Has(pull.Parts, cosmetic.Part) && pull.AddCosmetic(cosmetic.Source))
                    Hide(cosmetic.Source, Hidden.PrePull);
            overlay.bones = pull.Pose;
            return true;
        }

        public bool GiveUp()
        {
            var pull = prePull;
            if (pull == null) return false;
            prePull = null;
            if (overlay) overlay.bones = pull.OriginalBones;
            Unhide(Hidden.PrePull);
            pull.Dispose();
            return true;
        }

        internal bool IsPrePullAt(Transform point) => prePull != null && prePull.Uses(point);

        private void UpdatePrePull()
        {
            var pull = prePull;
            if (pull == null) return;
            if (!overlay || !Source || !pull.IsValid) { GiveUp(); return; }
            if (!pull.Update(Time.deltaTime, out var impulse)) return;

            int seed = Random.Range(1, int.MaxValue);
            GibTear tear = default;
            try
            {
                var piece = ApplyCut(pull.Cut, impulse, seed, true, true, pull);
                if (piece) tear = pull.Complete(piece, impulse, seed);
            }
            finally { GiveUp(); }
            if (tear.Piece) pull.OnTear?.Invoke(tear);
        }

        public GibPiece ApplyCut(GibCut cut, Vector3 impulse, int seed, bool spawnPiece = true, bool effects = true)
        {
            GiveUp();
            return ApplyCut(cut, impulse, seed, spawnPiece, effects, null);
        }

        private GibPiece ApplyCut(GibCut cut, Vector3 impulse, int seed, bool spawnPiece, bool effects, GibPrePull pull,
            bool notifyLethal = true)
        {
            if (Proxy) return null;
            if ((CutMask & (1u << (int)cut)) != 0 || !Activate()) return null;
            uint detach = GibParts.Detaches(cut) & data.Parts;
            if (detach == 0) return null;
            var rng = new System.Random(seed);
            var planePart = RootPart(cut);
            Plane? plane = cut == GibCut.Waist ? WaistPlane(rng) : JointPlane(planePart, cut == GibCut.Head ? .12f : .3f, rng);
            var result = GoreCutter.Cut(data, detach, plane, planePart, seed);
            if (result.Detached.VertexCount == 0) return null;

            var source = data;
            var cosmetics = CollectCosmetics();
            var torn = cosmetics.FindAll(c => GibParts.Has(detach, c.Part));
            var velocity = CurrentVelocity;
            if (impulse.sqrMagnitude < .01f) impulse = DefaultImpulse(result, source);

            GibPiece piece = null;
            if (spawnPiece)
            {
                var posedCosmetics = pull == null ? torn : torn.ConvertAll(c => new GibCosmetic { Source = pull.CosmeticPose(c.Source), Part = c.Part });
                piece = GibPiece.Build(result.Detached, pull?.Pose ?? Source.bones, Source.localToWorldMatrix, Source.sharedMaterials,
                    velocity + impulse, GoreHost.PieceLayer, Owner, cut.ToString(), posedCosmetics, Ignored(), Source);
                if (piece)
                {
                    piece.Corpse = true;
                    pull?.GiveMeshesTo(piece);
                    piece.AssignNet(NetId("c", (int)cut, seed));
                }
            }
            foreach (var c in torn) Hide(c.Source, Hidden.Detached);

            GoreCapLoop main = null;
            foreach (var loop in result.Loops) if (main == null || loop.Rim.Count > main.Rim.Count) main = loop;
            Transform liveWound = null, pieceWound = null;
            foreach (var loop in result.Loops)
            {
                var km = BoneMatrix(source, loop.KeptBone);
                var center = km.MultiplyPoint3x4(loop.Center);
                var normal = km.MultiplyVector(loop.Normal).normalized;
                var w = MakeWound(Bone(loop.KeptBone), center, normal);
                wounds.Add(w);
                if (loop == main) liveWound = w;
                if (piece && loop.DetachedBone >= 0 && loop.DetachedBone < piece.Bones.Length)
                {
                    var dm = BoneMatrix(source, loop.DetachedBone, pull?.Pose);
                    var pw = MakeWound(piece.Bones[loop.DetachedBone], dm.MultiplyPoint3x4(loop.Center), -dm.MultiplyVector(loop.Normal).normalized);
                    piece.CapAnchors.Add(pw);
                    if (loop == main) pieceWound = pw;
                }
            }

            GoreHost.Log?.Invoke($"{cut}: {result.Loops.Count} wound loop(s), biggest rim {(main != null ? main.Rim.Count : 0)}, " +
                $"kept {result.Kept.VertexCount} / torn {result.Detached.VertexCount} verts");
            data = result.Kept;
            CutMask |= 1u << (int)cut;
            RebuildOverlay();

            if (effects && liveWound)
            {
                bool big = cut is GibCut.Waist or GibCut.Head;
                GoreSpurt.Attach(liveWound, big ? 11f : 9f, big ? 1.2f : 1f);
                if (pieceWound) GoreSpurt.Attach(pieceWound, 7f, .85f);
                var dir = pieceWound ? (impulse.normalized + liveWound.forward).normalized : liveWound.forward;
                GoreFX.TearSequence(cut, liveWound.position, dir, liveWound, pieceWound, RigRoot);
                if (pieceWound && main != null)
                {
                    int keptBone = main.KeptBone, detBone = main.DetachedBone;
                    var km = BoneMatrix(source, keptBone);
                    var dm = BoneMatrix(source, detBone, pull?.Pose);
                    int count = cut switch { GibCut.Waist => 16, GibCut.Head => 11, GibCut.ArmL or GibCut.ArmR => 9, _ => 7 };
                    GoreFX.Strands(result, count, liveWound, pieceWound, p => km.MultiplyPoint3x4(p), p => dm.MultiplyPoint3x4(p), cut == GibCut.Waist ? 1.4f : 1f);
                }
            }
            if (notifyLethal && GibParts.IsLethal(cut)) OnLethalCut?.Invoke(cut);
            return piece;
        }

        internal string NetId(string kind, int a, int b = int.MinValue)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            return b == int.MinValue ? $"{kind}:{Owner}:{a.ToString(ci)}" : $"{kind}:{Owner}:{a.ToString(ci)}:{b.ToString(ci)}";
        }

        private static Transform MakeWound(Transform parent, Vector3 center, Vector3 outward)
        {
            var go = new GameObject("Gore wound");
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(center + outward * .005f, Quaternion.LookRotation(outward, Mathf.Abs(outward.y) < .95f ? Vector3.up : Vector3.forward));
            return go.transform;
        }

        private static GibPart RootPart(GibCut cut) => cut switch
        {
            GibCut.ArmL => GibPart.UpperArmL,
            GibCut.ArmR => GibPart.UpperArmR,
            GibCut.ForearmL => GibPart.ForearmL,
            GibCut.ForearmR => GibPart.ForearmR,
            GibCut.Head => GibPart.Head,
            _ => GibPart.Torso
        };

        private Plane? JointPlane(GibPart part, float along, System.Random rng)
        {
            int root = -1, best = int.MaxValue;
            var bones = Source.bones;
            for (int i = 0; i < data.BoneParts.Length; i++)
            {
                if (data.BoneParts[i] != part || i >= bones.Length || !bones[i]) continue;
                int depth = 0;
                for (var t = bones[i]; t.parent; t = t.parent) depth++;
                if (depth < best) { best = depth; root = i; }
            }
            if (root < 0) return null;
            var origin = data.Bindposes[root].inverse.MultiplyPoint3x4(Vector3.zero);
            Vector3 centroid = Vector3.zero; int n = 0;
            float far = 0f;
            for (int i = 0; i < data.VertexCount; i++)
            {
                if (data.BoneParts[data.Weights[i].boneIndex0] != part) continue;
                centroid += data.Positions[i]; n++;
            }
            if (n == 0) return null;
            centroid /= n;
            var axis = centroid - origin;
            if (axis.sqrMagnitude < 1e-8f) axis = data.Bindposes[root].inverse.MultiplyVector(Vector3.up);
            axis.Normalize();
            for (int i = 0; i < data.VertexCount; i++)
                if (data.BoneParts[data.Weights[i].boneIndex0] == part)
                    far = Mathf.Max(far, Vector3.Dot(data.Positions[i] - origin, axis));
            var perp = Vector3.Cross(axis, Mathf.Abs(axis.y) < .9f ? Vector3.up : Vector3.right).normalized;
            var normal = Quaternion.AngleAxis(((float)rng.NextDouble() * 2f - 1f) * 12f, perp) * axis;
            return new Plane(normal, origin + axis * (far * along));
        }

        private Plane WaistPlane(System.Random rng)
        {
            Vector3 torso = Vector3.zero, upper = Vector3.zero;
            int nt = 0, nu = 0;
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < data.VertexCount; i++)
            {
                var part = data.BoneParts[data.Weights[i].boneIndex0];
                if (part == GibPart.Torso) { torso += data.Positions[i]; nt++; }
                else if (part is GibPart.Head or GibPart.UpperArmL or GibPart.UpperArmR) { upper += data.Positions[i]; nu++; }
            }
            torso = nt > 0 ? torso / nt : Vector3.zero;
            Vector3 up;
            if (nu > 0) up = (upper / nu - torso).normalized;
            else
            {
                int b = Array.IndexOf(data.BoneParts, GibPart.Torso);
                up = b >= 0 ? data.Bindposes[b].inverse.MultiplyVector(Vector3.up).normalized : Vector3.up;
            }
            for (int i = 0; i < data.VertexCount; i++)
            {
                if (data.BoneParts[data.Weights[i].boneIndex0] != GibPart.Torso) continue;
                float h = Vector3.Dot(data.Positions[i] - torso, up);
                min = Mathf.Min(min, h); max = Mathf.Max(max, h);
            }
            float height = max > min ? max - min : data.Unit * .3f;
            var tilt = Quaternion.AngleAxis(((float)rng.NextDouble() * 2f - 1f) * 14f, Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized);
            var normal = (tilt * up).normalized;
            return new Plane(normal, torso - up * (height * .12f));
        }

        private Vector3 DefaultImpulse(GoreCutResult result, GoreMeshData source)
        {
            if (result.Loops.Count == 0) return Vector3.up * 2f;
            var loop = result.Loops[0];
            var dir = BoneMatrix(source, loop.KeptBone).MultiplyVector(loop.Normal).normalized;
            return dir * Random.Range(2.5f, 4f) + Vector3.up * Random.Range(1f, 2f);
        }

        public GibPiece BeginProxy(Vector3 velocity, bool kinematic, int nonce = 0)
        {
            if (Proxy) return Proxy;
            GiveUp();
            if (CosmeticsReady?.Invoke() == false) return null;
            var src = Active ? data : (LoadBase() ? baseData : null);
            if (src == null) return null;
            var cosmetics = CollectCosmetics();
            Proxy = GibPiece.Build(src, Source.bones, Source.localToWorldMatrix, Source.sharedMaterials, velocity,
                GoreHost.PieceLayer, Owner, "Ragdoll", cosmetics, Ignored(), Source);
            if (!Proxy) return null;
            Proxy.SetKinematic(kinematic);
            Proxy.AssignNet(NetId("p", nonce));
            foreach (var c in cosmetics) Hide(c.Source, Hidden.Proxy);
            Hide(Source, Hidden.Proxy);
            if (overlay) Hide(overlay, Hidden.Proxy);
            foreach (var w in wounds) if (w) w.gameObject.SetActive(false);
            return Proxy;
        }

        public void EndProxy()
        {
            if (Proxy) Destroy(Proxy.gameObject);
            Proxy = null;
            Unhide(Hidden.Proxy);
            foreach (var w in wounds) if (w) w.gameObject.SetActive(true);
            RestoreProxyCuts();
        }

        public GibPiece Die(Vector3 velocity, string pose, bool allowWithoutGibRig, int nonce = 0)
        {
            GiveUp();
            var blastVelocity = deathBlastVelocity;
            deathBlastVelocity = Vector3.zero;
            proxyCuts = 0;
            GibPiece corpse;
            if (Proxy)
            {
                corpse = Proxy;
                Proxy = null;
                if (pose != null && corpse.Kinematic && corpse.NetOwner == null) corpse.ApplyPose(pose, true);
                if (corpse.Kinematic && corpse.NetLocal) corpse.Release(Vector3.zero);
                if (blastVelocity.sqrMagnitude > 0f) corpse.AddVelocity(blastVelocity, 3f);
            }
            else
            {
                if (CosmeticsReady?.Invoke() == false) return null;
                var src = Active ? data : (allowWithoutGibRig && LoadBase() ? baseData : null);
                if (src == null) return null;
                var cosmetics = CollectCosmetics();
                corpse = GibPiece.Build(src, Source.bones, Source.localToWorldMatrix, Source.sharedMaterials, velocity + blastVelocity,
                    GoreHost.PieceLayer, Owner, "Corpse", cosmetics, Ignored(), Source);
                if (!corpse) return null;
                corpse.AssignNet(NetId("d", nonce));
                Hide(Source, Hidden.Hold);
                foreach (var cosmetic in cosmetics) Hide(cosmetic.Source, Hidden.Hold);
                if (pose != null) corpse.ApplyPose(pose, true);
            }
            corpse.Corpse = true;

            var bones = Source.bones;
            foreach (var w in wounds)
            {
                if (!w) continue;
                int idx = Array.IndexOf(bones, w.parent);
                var clone = idx >= 0 && idx < corpse.Bones.Length ? corpse.Bones[idx] : corpse.Root ? corpse.Root.transform : null;
                if (!clone) { Destroy(w.gameObject); continue; }
                var parent = w.parent;
                var localPos = Quaternion.Inverse(parent.rotation) * (w.position - parent.position);
                var localRot = Quaternion.Inverse(parent.rotation) * w.rotation;
                w.gameObject.SetActive(true);
                w.SetParent(clone, false);
                w.localPosition = localPos;
                w.localRotation = localRot;
                corpse.CapAnchors.Add(w);
                if (!w.GetComponentInChildren<GoreSpurt>()) GoreSpurt.Attach(w, 9f, .7f);
            }
            wounds.Clear();

            DestroyOverlay();
            CutMask = 0;
            foreach (var r in new List<Renderer>(hidden.Keys)) if (r) Hide(r, Hidden.Hold);
            Unhide(Hidden.Body | Hidden.Detached | Hidden.Proxy | Hidden.Shell);
            holdUntil = Time.time + 1.5f;
            return corpse;
        }

        internal void HoldDeath(float seconds)
        {
            if (holdUntil > 0f) holdUntil = Time.time + seconds;
        }

        internal void EndDeathHold()
        {
            if (holdUntil <= 0f) return;
            holdUntil = 0f;
            Unhide(Hidden.Hold);
        }

        public Transform FindHead()
        {
            if (Proxy && Proxy.Part(GibPart.Head)) return Proxy.Part(GibPart.Head);
            var head = GibRegistry.FindPart(Owner, GibPart.Head);
            if (head) return head;
            if (Proxy && Proxy.Root) return Proxy.Root.transform;
            return GibRegistry.FindPart(Owner, GibPart.Torso);
        }

        internal static bool CosmeticActive(GameObject obj, Transform rigRoot, bool local)
        {
            if (!obj) return false;
            if (obj.activeInHierarchy) return true;
            if (!local || !rigRoot || !rigRoot.gameObject.activeInHierarchy) return false;
            for (var t = obj.transform; t; t = t.parent)
            {
                if (t.parent == rigRoot) return t.name == "rig" || t.name == "gorilla_new";
                if (!t.gameObject.activeSelf) return false;
            }
            return false;
        }

        public List<GibCosmetic> CollectCosmetics()
        {
            if (ResolveFace != null) Face = ResolveFace();
            var list = new List<GibCosmetic>();
            bool trace = GoreHost.TraceCosmetics?.Invoke() == true;
            if (!Source || !RigRoot) return list;
            var map = new Dictionary<Transform, GibPart>();
            var bones = Source.bones;
            var parts = (Active ? data : baseData)?.BoneParts;
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                if (!b) continue;
                var part = parts != null && i < parts.Length ? parts[i] : GibParts.Classify(b.name);
                map[b] = part;
                var parent = b.parent;
                if (parent && parent != RigRoot && !map.ContainsKey(parent) &&
                    string.Equals(parent.name, GibParts.StripSuffix(b.name.ToLowerInvariant()), StringComparison.OrdinalIgnoreCase))
                    map[parent] = part;
            }
            var collected = new HashSet<Renderer>();
            if (Face && (LocalPlayer || Face.enabled)) Add(Face, GibPart.Head);
            var equipped = EquippedCosmetics?.Invoke();
            if (equipped != null)
                foreach (var (renderer, part) in equipped) Add(renderer, part);
            foreach (var renderer in RigRoot.GetComponentsInChildren<Renderer>(LocalPlayer)) Add(renderer, null);
            if (trace)
                GoreHost.Log?.Invoke($"Cosmetics of {Owner}: {list.Count} collected " +
                    $"[{string.Join(", ", list.ConvertAll(c => c.Source.name + ":" + c.Part))}]");
            return list;

            void Add(Renderer r, GibPart? fallback)
            {
                if (!r || !(r is MeshRenderer || r is SkinnedMeshRenderer) || r == Source ||
                    overlay && r.transform.IsChildOf(overlay.transform) || collected.Contains(r)) return;
                if (!CosmeticActive(r.gameObject, RigRoot, LocalPlayer)) { Skip(r, "inactive"); return; }
                if (hidden.TryGetValue(r, out var h) && (h.why & (Hidden.Detached | Hidden.Body)) != 0) { Skip(r, "hidden " + h.why); return; }
                if (!fallback.HasValue && (!r.enabled || r.forceRenderingOff && !hidden.ContainsKey(r)))
                {
                    Skip(r, r.enabled ? "forceRenderingOff" : "disabled");
                    return;
                }
                if (r != Face && ExcludeRenderer?.Invoke(r) == true) { Skip(r, "excluded"); return; }
                if (r.GetComponentInParent<GibPiece>()) return;

                GibPart? attachment = fallback;
                if (!attachment.HasValue && r is SkinnedMeshRenderer skin && skin.rootBone &&
                    map.TryGetValue(skin.rootBone, out var rootPart) && rootPart != GibPart.Torso)
                    attachment = rootPart;
                for (var t = r.transform; !attachment.HasValue && t && t != RigRoot; t = t.parent)
                {
                    if (!map.TryGetValue(t, out var part)) continue;
                    attachment = part;
                    break;
                }
                if (r == Face) attachment = GibPart.Head;
                if (!attachment.HasValue || !GibParts.Has(PartsLeft, attachment.Value)) { Skip(r, "no body part"); return; }
                collected.Add(r);
                list.Add(new GibCosmetic { Source = r, Part = attachment.Value });
            }

            void Skip(Renderer r, string why)
            {
                if (trace) GoreHost.Log?.Invoke($"  skipped cosmetic {r.name} ({why})");
            }
        }

        private void Hide(Renderer r, Hidden why)
        {
            if (!r) return;
            if (hidden.TryGetValue(r, out var h)) hidden[r] = (h.why | why, h.wasForcedOff);
            else hidden[r] = (why, r.forceRenderingOff);
            GoreHidden.Add(r);
            r.forceRenderingOff = true;
        }

        private void Unhide(Hidden why)
        {
            foreach (var r in new List<Renderer>(hidden.Keys)) Unhide(r, why);
        }

        private void Unhide(Renderer r, Hidden why)
        {
            if (!hidden.TryGetValue(r, out var h) || (h.why & why) == 0) return;
            var left = h.why & ~why;
            if (left != Hidden.None) { hidden[r] = (left, h.wasForcedOff); return; }
            hidden.Remove(r);
            GoreHidden.Remove(r);
            if (r) r.forceRenderingOff = h.wasForcedOff;
        }

        private void LateUpdate()
        {
            if (Time.time >= holdUntil) EndDeathHold();
            foreach (var pair in hidden)
                if (pair.Key && !pair.Key.forceRenderingOff) pair.Key.forceRenderingOff = true;
            if (overlay && Time.time >= nextShellScan)
            {
                nextShellScan = Time.time + .25f;
                HideShells();
            }
            if (overlay) SyncMaterials();
            if (RigRoot)
            {
                var p = RigRoot.position;
                float dt = Time.deltaTime;
                if (trackedOnce && dt > 0f)
                {
                    var v = (p - lastRigPos) / dt;
                    if (v.sqrMagnitude < 900f) trackedVelocity = Vector3.Lerp(trackedVelocity, v, 1f - Mathf.Exp(-10f * dt));
                }
                lastRigPos = p;
                trackedOnce = true;
            }
            UpdatePrePull();
        }

        private void OnDisable() => GiveUp();

        private void OnDestroy()
        {
            Deactivate();
        }

        public IReadOnlyList<GibPiece> Slice(Plane plane, Vector3 impulse = default) =>
            Slice(plane, impulse, Random.Range(1, int.MaxValue));

        internal IReadOnlyList<GibPiece> Slice(Plane plane, Vector3 impulse, int seed)
        {
            if (!GibSlice.IsValid(plane) || !Source) return Array.Empty<GibPiece>();
            GiveUp();
            if (Proxy || !Activate()) return Array.Empty<GibPiece>();
            var bones = Source.bones;
            for (int i = 0; i < bones.Length && i < data.BoneParts.Length; i++)
            {
                if (data.BoneParts[i] != GibPart.Torso || !bones[i]) continue;
                if (plane.GetDistanceToPoint(bones[i].position) > 0f) plane = plane.flipped;
                break;
            }

            var split = GoreCutter.Slice(data, plane, bones, Source.localToWorldMatrix, seed);
            if (split == null) return Array.Empty<GibPiece>();
            var kept = GibSlice.Separate(split.Kept, plane, false, bones, seed);
            var detached = GibSlice.Separate(split.Detached, plane, true, bones, seed);
            var main = kept[kept.Count - 1];
            var parts = new List<(GoreMeshData Mesh, bool Positive)> { (main, false) };
            for (int i = 0; i < kept.Count - 1; i++) parts.Add((kept[i], false));
            foreach (var section in detached) parts.Add((section, true));

            var groups = new List<GibCosmetic>[parts.Count];
            for (int i = 0; i < groups.Length; i++) groups[i] = new List<GibCosmetic>();
            foreach (var cosmetic in CollectCosmetics())
            {
                int group = GibSlice.CosmeticSide(parts, cosmetic, plane);
                if (group >= 0) groups[group].Add(cosmetic);
            }

            var spawned = new List<GibPiece>();
            var velocity = CurrentVelocity;
            if (impulse.sqrMagnitude < .01f) impulse = plane.normal * 3f;
            var ignored = Ignored();
            var materials = Source.sharedMaterials;
            for (int i = 1; i < parts.Count; i++)
            {
                var part = parts[i];
                var piece = GibPiece.Build(part.Mesh, bones, Source.localToWorldMatrix, materials,
                    velocity + (part.Positive ? impulse : -impulse), GoreHost.PieceLayer, Owner, "Slice", groups[i], ignored, Source);
                if (!piece) continue;
                piece.Corpse = true;
                piece.AssignNet(NetId("s", seed, i));
                spawned.Add(piece);
                foreach (var cosmetic in groups[i]) Hide(cosmetic.Source, Hidden.Detached);
            }
            if (spawned.Count == 0) return spawned;
            data = main;
            for (int i = 0; i < GibParts.CutCount; i++)
            {
                uint mask = GibParts.Detaches((GibCut)i);
                if ((mask & main.Parts) == 0) CutMask |= 1u << i;
            }
            RebuildOverlay();
            if (!GibParts.Has(main.Parts, GibPart.Head) || !GibParts.Has(main.Parts, GibPart.Torso)) OnLethalCut?.Invoke(GibCut.Head);
            return spawned;
        }
    }

    internal static class GibSlice
    {
        internal static bool IsValid(Plane plane) => float.IsFinite(plane.distance) &&
            plane.normal.sqrMagnitude is > .99f and < 1.01f;

        internal static List<GoreMeshData> Separate(GoreMeshData mesh, Plane plane, bool positive, Transform[] bones, int seed)
        {
            var roots = new int[GibParts.Count];
            var joints = new Transform[GibParts.Count];
            for (int i = 0; i < bones.Length && i < mesh.BoneParts.Length; i++)
            {
                int part = (int)mesh.BoneParts[i];
                if (bones[i] && !joints[part]) joints[part] = bones[i];
            }
            for (int i = 0; i < roots.Length; i++) roots[i] = i;
            for (int i = 1; i < roots.Length; i++)
            {
                var part = (GibPart)i;
                var parent = GibParts.Parent(part);
                if (GibParts.Has(mesh.Parts, part) && GibParts.Has(mesh.Parts, parent) && joints[i] &&
                    (plane.GetDistanceToPoint(joints[i].position) > 0f) == positive)
                    roots[i] = roots[(int)parent];
            }

            uint[] groups = new uint[GibParts.Count];
            for (int i = 0; i < roots.Length; i++)
                if (GibParts.Has(mesh.Parts, (GibPart)i)) groups[roots[i]] |= 1u << i;

            var remaining = mesh;
            var pieces = new List<GoreMeshData>();
            for (int i = groups.Length - 1; i >= 0; i--)
            {
                uint group = groups[i] & remaining.Parts;
                if (group == 0 || group == remaining.Parts) continue;
                var result = GoreCutter.Cut(remaining, group, null, GibPart.Torso, seed + i);
                if (result.Kept.VertexCount == 0 || result.Detached.VertexCount == 0) continue;
                pieces.Add(result.Detached);
                remaining = result.Kept;
            }
            pieces.Add(remaining);
            return pieces;
        }

        internal static int CosmeticSide(IReadOnlyList<(GoreMeshData Mesh, bool Positive)> pieces, GibCosmetic cosmetic,
            Plane plane)
        {
            bool positive = plane.GetDistanceToPoint(cosmetic.Source.bounds.center) > 0f;
            int fallback = -1;
            for (int i = 0; i < pieces.Count; i++)
            {
                if (!GibParts.Has(pieces[i].Mesh.Parts, cosmetic.Part)) continue;
                if (pieces[i].Positive == positive) return i;
                if (fallback < 0) fallback = i;
            }
            return fallback;
        }
    }

    public sealed class GibCosmetic
    {
        public Renderer Source;
        public GibPart Part;
    }

    public sealed class GibPiece : MonoBehaviour
    {
        public GoreMeshData Data;
        public SkinnedMeshRenderer Renderer;
        public Transform[] Bones;
        public readonly Rigidbody[] Bodies = new Rigidbody[GibParts.Count];
        public uint Parts;
        public string Owner;
        public bool Corpse;
        public float Born;
        public bool Kinematic { get; private set; }
        internal readonly List<Transform> CapAnchors = new();

        public string NetId { get; private set; }
        public uint NetHash { get; private set; }
        public string NetOwner { get; internal set; }
        public int NetEpoch { get; internal set; }
        public bool NetLocal => NetOwner == null || NetOwner == GoreHost.LocalId?.Invoke();
        internal float NetSentAt = float.NegativeInfinity;
        internal readonly Vector3[] NetSentPos = new Vector3[GibParts.Count];
        internal readonly Quaternion[] NetSentRot = new Quaternion[GibParts.Count];
        private bool replaced;

        internal void AssignNet(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            NetId = id.Length <= 120 ? id : "h" + HashId(id).ToString("x8", CultureInfo.InvariantCulture);
            NetHash = HashId(NetId);
            NetOwner = GoreHost.NetCreator ?? GoreHost.LocalId?.Invoke();
            NetEpoch = 0;
            NetSentAt = float.NegativeInfinity;
        }

        private string ChildId(string suffix) => NetId == null ? null : NetId + suffix;

        public static uint HashId(string id)
        {
            uint h = 2166136261;
            foreach (char c in id) { h ^= c; h *= 16777619; }
            return h;
        }

        internal void FollowRemote()
        {
            if (!Kinematic) SetKinematic(true);
            for (int i = 0; i < GibParts.Count; i++)
            {
                var b = Bodies[i];
                if (!b) continue;
                targetPos[i] = lastPos[i] = b.position;
                targetRot[i] = b.rotation;
            }
            hasTarget = true;
        }

        internal void SetNetTarget(int part, Vector3 position, Quaternion rotation)
        {
            if (!Bodies[part]) return;
            targetPos[part] = position;
            targetRot[part] = rotation;
            hasTarget = true;
        }

        private Vector3 netVelocity;
        private static readonly RaycastHit[] impactHits = new RaycastHit[8];

        internal void SetNetVelocity(int rootPart, Vector3 velocity)
        {
            var previous = netVelocity;
            float before = previous.magnitude;
            netVelocity = velocity;
            if (before < 1.4f || velocity.magnitude > before * .35f || !Bodies[rootPart] || !TryReserveContact(.16f)) return;
            int count = Physics.RaycastNonAlloc(targetPos[rootPart], previous / before, impactHits, .6f, GoreHost.SurfaceMask,
                QueryTriggerInteraction.Ignore);
            RaycastHit best = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = impactHits[i];
                if (!hit.collider || hit.distance >= nearest || hit.collider.GetComponentInParent<GibPiece>()) continue;
                nearest = hit.distance;
                best = hit;
            }
            if (!best.collider) return;
            bool heavy = rootPart is (int)GibPart.Torso or (int)GibPart.Head;
            GoreFX.Impact(best.collider, best.point, best.normal, before, heavy, heavy ? 1.4f : 1f);
        }

        internal void TakeLocal()
        {
            if (Kinematic) Release(Vector3.zero);
            NetSentAt = float.NegativeInfinity;
        }

        private readonly Vector3[] targetPos = new Vector3[GibParts.Count];
        private readonly Quaternion[] targetRot = new Quaternion[GibParts.Count];
        private readonly Vector3[] lastPos = new Vector3[GibParts.Count];
        private bool hasTarget;
        private float nextContactEffect;
        private Mesh mesh;
        private readonly List<Mesh> ownedMeshes = new();
        private readonly List<GibCosmetic> cosmeticCopies = new();
        private readonly List<Collider> ignoredColliders = new();

        public Transform Part(GibPart part) => Bodies[(int)part] ? Bodies[(int)part].transform : null;

        public Rigidbody Root
        {
            get
            {
                if (Bodies[0]) return Bodies[0];
                foreach (var b in Bodies) if (b) return b;
                return null;
            }
        }

        public bool HasPart(GibPart part) => Bodies[(int)part];

        internal bool TryReserveContact(float interval)
        {
            if (Time.time < nextContactEffect) return false;
            nextContactEffect = Time.time + interval;
            return true;
        }

        internal void Own(Mesh m) { if (m) ownedMeshes.Add(m); }

        public void SetKinematic(bool kinematic)
        {
            Kinematic = kinematic;
            foreach (var b in Bodies)
            {
                if (!b) continue;
                b.isKinematic = kinematic;
                b.interpolation = kinematic ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            }
            if (kinematic) hasTarget = false;
        }

        public void Release(Vector3 extraVelocity)
        {
            if (!Kinematic) return;
            float dt = Mathf.Max(Time.deltaTime, .016f);
            var vel = new Vector3[GibParts.Count];
            for (int i = 0; i < GibParts.Count; i++)
                if (Bodies[i]) vel[i] = (Bodies[i].position - lastPos[i]) / dt;
            SetKinematic(false);
            for (int i = 0; i < GibParts.Count; i++)
                if (Bodies[i]) Bodies[i].linearVelocity = Vector3.ClampMagnitude(vel[i], 12f) + extraVelocity;
        }

        public void AddVelocity(Vector3 velocity, float spin)
        {
            foreach (var b in Bodies)
            {
                if (!b || b.isKinematic) continue;
                b.linearVelocity += velocity;
                b.angularVelocity += Random.onUnitSphere * spin;
            }
        }

        public string EncodePose()
        {
            var sb = new StringBuilder(512);
            sb.Append(Parts.ToString("x", CultureInfo.InvariantCulture));
            for (int i = 0; i < GibParts.Count; i++)
            {
                var b = Bodies[i];
                if (!b) continue;
                var p = b.position; var r = b.rotation;
                sb.Append('|');
                Num(sb, p.x, "F3"); sb.Append(','); Num(sb, p.y, "F3"); sb.Append(','); Num(sb, p.z, "F3"); sb.Append(',');
                Num(sb, r.x, "F3"); sb.Append(','); Num(sb, r.y, "F3"); sb.Append(','); Num(sb, r.z, "F3"); sb.Append(','); Num(sb, r.w, "F3");
            }
            return sb.ToString();
        }

        private static void Num(StringBuilder sb, float v, string format) => sb.Append(v.ToString(format, CultureInfo.InvariantCulture));

        public bool ApplyPose(string data, bool snap)
        {
            if (string.IsNullOrEmpty(data)) return false;
            var parts = data.Split('|');
            if (!uint.TryParse(parts[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint mask)) return false;
            int k = 1;
            for (int i = 0; i < GibParts.Count; i++)
            {
                if ((mask & (1u << i)) == 0) continue;
                if (k >= parts.Length) return false;
                var f = parts[k++].Split(',');
                if (f.Length != 7 || !Bodies[i]) continue;
                var v = new float[7];
                bool ok = true;
                for (int j = 0; j < 7; j++) ok &= float.TryParse(f[j], NumberStyles.Float, CultureInfo.InvariantCulture, out v[j]) && float.IsFinite(v[j]);
                if (!ok) continue;
                var rot = new Quaternion(v[3], v[4], v[5], v[6]);
                if (rot.x * rot.x + rot.y * rot.y + rot.z * rot.z + rot.w * rot.w < .5f) continue;
                targetPos[i] = new Vector3(v[0], v[1], v[2]);
                targetRot[i] = Quaternion.Normalize(rot);
                if (snap || !hasTarget)
                {
                    Bodies[i].transform.SetPositionAndRotation(targetPos[i], targetRot[i]);
                    Bodies[i].position = targetPos[i];
                    Bodies[i].rotation = targetRot[i];
                }
            }
            hasTarget = true;
            return true;
        }

        private int ageStep;

        private void UpdateAge()
        {
            if (ageStep >= GoreAssets.AgeSteps || !Renderer) return;
            float t = (Time.time - Born - GoreFX.BleedSeconds) / GoreFX.GreySeconds;
            int step = Mathf.Clamp(Mathf.FloorToInt(t * GoreAssets.AgeSteps) + 1, 0, GoreAssets.AgeSteps);
            if (t < 0f || step <= ageStep) return;
            ageStep = step;
            var mats = Renderer.sharedMaterials;
            mats[mats.Length - 1] = GoreAssets.AgedFlesh(step);
            Renderer.sharedMaterials = mats;
        }

        private void Update()
        {
            UpdateAge();
            if (!Kinematic) return;
            float t = 1f - Mathf.Exp(-20f * Time.deltaTime);
            for (int i = 0; i < GibParts.Count; i++)
            {
                var b = Bodies[i];
                if (!b) continue;
                lastPos[i] = b.position;
                if (hasTarget)
                    b.transform.SetPositionAndRotation(Vector3.Lerp(lastPos[i], targetPos[i], t), Quaternion.Slerp(b.rotation, targetRot[i], t));
            }
        }

        private void OnDestroy()
        {
            if (!replaced && NetId != null && NetOwner != null && NetLocal) GoreHost.PieceEvent?.Invoke(this, "gone", "");
            GibRegistry.Remove(this);
            if (mesh) Destroy(mesh);
            foreach (var m in ownedMeshes) if (m) Destroy(m);
        }

        private static readonly GibCut[] BlastCuts = { GibCut.ForearmL, GibCut.ForearmR, GibCut.ArmL, GibCut.ArmR, GibCut.Head };

        public GibPiece Blast(Vector3 origin, float radius, bool lethal, Func<Vector3, bool> exposed = null)
        {
            if (Kinematic || !NetLocal || Data == null || !float.IsFinite(radius) || radius <= 0f) return null;
            uint cuts = 0;
            foreach (var cut in BlastCuts)
            {
                var root = Part(cut switch
                {
                    GibCut.ForearmL => GibPart.ForearmL,
                    GibCut.ForearmR => GibPart.ForearmR,
                    GibCut.ArmL => GibPart.UpperArmL,
                    GibCut.ArmR => GibPart.UpperArmR,
                    _ => GibPart.Head
                });
                if (!root) continue;
                var point = root.TryGetComponent<Collider>(out var collider) ? collider.ClosestPoint(origin) : root.position;
                if ((point - origin).sqrMagnitude <= radius * radius && (exposed == null || exposed(point))) cuts |= 1u << (int)cut;
            }
            if (cuts == 0) return null;
            var rest = Chop(cuts, origin, lethal);
            SendChop(rest, cuts, origin, lethal);
            return rest;
        }

        private void SendChop(GibPiece rest, uint cuts, Vector3 origin, bool lethal)
        {
            if (rest && NetId != null)
            {
                var data = new StringBuilder(64);
                data.Append(cuts.ToString("x", CultureInfo.InvariantCulture)).Append(';').Append(lethal ? '1' : '0').Append(';');
                Num(data, origin.x, "F3"); data.Append(','); Num(data, origin.y, "F3"); data.Append(','); Num(data, origin.z, "F3");
                GoreHost.PieceEvent?.Invoke(this, "chop", data.ToString());
            }
        }

        internal bool TearBetween(GibPart first, GibPart second, Vector3 origin, out GibPiece firstPiece, out GibPiece secondPiece)
        {
            firstPiece = secondPiece = null;
            if (!Corpse || !NetLocal || Kinematic || replaced || Data == null || first == second) return false;
            foreach (var cut in BlastCuts)
            {
                uint detach = GibParts.Detaches(cut);
                bool firstDetaches = GibParts.Has(detach, first);
                if (firstDetaches == GibParts.Has(detach, second)) continue;
                uint cuts = 1u << (int)cut;
                GibPiece torn = null;
                var rest = Scatter(cuts, origin, false, piece => torn = piece);
                if (!rest || !torn) return false;
                rest.Corpse = torn.Corpse = true;
                firstPiece = firstDetaches ? torn : rest;
                secondPiece = firstDetaches ? rest : torn;
                SendChop(rest, cuts, origin, false);
                return true;
            }
            return false;
        }

        internal GibPiece Chop(uint cuts, Vector3 origin, bool lethal)
        {
            bool corpse = Corpse;
            var rest = Scatter(cuts, origin, lethal);
            if (rest)
            {
                rest.Corpse = corpse;
                GoreFX.Droplets(origin + (rest.transform.position - origin) * .7f, rest.transform.position - origin, 24, 1.5f, 4.5f);
            }
            return rest;
        }

        internal GibPiece Scatter(uint cuts, Vector3 origin, bool lethal, Action<GibPiece> onDetached = null)
        {
            var remaining = Data;
            GibCut[] order = { GibCut.ForearmL, GibCut.ForearmR, GibCut.ArmL, GibCut.ArmR, GibCut.Head };
            foreach (var cut in order)
            {
                if ((cuts & (1u << (int)cut)) == 0) continue;
                uint detach = GibParts.Detaches(cut) & remaining.Parts;
                if (detach == 0) continue;
                int seed = NetId != null ? (int)(HashId(NetId + "/" + cut) & 0x7fffffff) | 1 : Random.Range(1, int.MaxValue);
                var split = GoreCutter.Cut(remaining, detach, null, GibPart.Torso, seed);
                if (split.Detached.VertexCount == 0 || split.Kept.VertexCount == 0) continue;
                var point = Part(cut switch
                {
                    GibCut.ForearmL => GibPart.ForearmL,
                    GibCut.ForearmR => GibPart.ForearmR,
                    GibCut.ArmL => GibPart.UpperArmL,
                    GibCut.ArmR => GibPart.UpperArmR,
                    _ => GibPart.Head
                });
                var impulse = GibBody.BlastVelocity(origin, point ? point.position : transform.position, lethal);
                var chunk = BuildFromPiece(split.Detached, cut.ToString(), impulse, ChildId("/" + cut));
                if (!chunk) continue;
                chunk.Corpse = true;
                onDetached?.Invoke(chunk);
                remaining = split.Kept;
            }

            if (remaining == Data) return null;
            var result = BuildFromPiece(remaining, "Ragdoll", Vector3.zero, ChildId("/r"));
            if (!result) return null;
            if (Kinematic && !result.NetLocal) result.FollowRemote();
            replaced = true;
            gameObject.SetActive(false);
            Destroy(gameObject);
            return result;
        }

        public IReadOnlyList<GibPiece> Slice(Plane plane, Vector3 impulse = default)
        {
            if (!NetLocal) return Array.Empty<GibPiece>();
            int seed = Random.Range(1, int.MaxValue);
            var pieces = Slice(plane, impulse, seed);
            if (pieces.Count > 0 && NetId != null)
            {
                var data = new StringBuilder(96);
                var n = plane.normal;
                Num(data, n.x, "F5"); data.Append(','); Num(data, n.y, "F5"); data.Append(','); Num(data, n.z, "F5"); data.Append(';');
                Num(data, plane.distance, "F4"); data.Append(';');
                Num(data, impulse.x, "F3"); data.Append(','); Num(data, impulse.y, "F3"); data.Append(','); Num(data, impulse.z, "F3");
                data.Append(';').Append(seed.ToString(CultureInfo.InvariantCulture));
                GoreHost.PieceEvent?.Invoke(this, "pslice", data.ToString());
            }
            return pieces;
        }

        internal IReadOnlyList<GibPiece> Slice(Plane plane, Vector3 impulse, int seed)
        {
            if (!GibSlice.IsValid(plane) || !Renderer || Data == null) return Array.Empty<GibPiece>();
            var split = GoreCutter.Slice(Data, plane, Bones, Renderer.localToWorldMatrix, seed);
            if (split == null) return Array.Empty<GibPiece>();
            var sections = new List<(GoreMeshData Mesh, bool Positive)>();
            foreach (var mesh in GibSlice.Separate(split.Kept, plane, false, Bones, seed)) sections.Add((mesh, false));
            foreach (var mesh in GibSlice.Separate(split.Detached, plane, true, Bones, seed)) sections.Add((mesh, true));
            var groups = new List<GibCosmetic>[sections.Count];
            for (int i = 0; i < groups.Length; i++) groups[i] = new List<GibCosmetic>();
            foreach (var cosmetic in cosmeticCopies)
            {
                if (!cosmetic.Source) continue;
                int group = GibSlice.CosmeticSide(sections, cosmetic, plane);
                if (group >= 0) groups[group].Add(cosmetic);
            }
            if (impulse.sqrMagnitude < .01f) impulse = plane.normal * 3f;
            var pieces = new List<GibPiece>();
            for (int i = 0; i < sections.Count; i++)
            {
                var (mesh, positive) = sections[i];
                var piece = BuildFromPiece(mesh, "Slice", positive ? impulse : -impulse,
                    ChildId("/s" + seed.ToString(CultureInfo.InvariantCulture) + ":" + i.ToString(CultureInfo.InvariantCulture)), groups[i]);
                if (!piece) continue;
                piece.Corpse = true;
                pieces.Add(piece);
            }
            if (pieces.Count > 0)
            {
                replaced = true;
                gameObject.SetActive(false);
                Destroy(gameObject);
            }
            return pieces;
        }

        private GibPiece BuildFromPiece(GoreMeshData meshData, string name, Vector3 impulse, string netId,
            List<GibCosmetic> cosmetics = null)
        {
            var piece = Build(meshData, Bones, Renderer.localToWorldMatrix, Renderer.sharedMaterials, impulse,
                gameObject.layer, Owner, name, cosmetics ?? cosmeticCopies, ignoredColliders, Renderer, cloneCosmeticMeshes: true);
            if (piece) piece.Born = Born;
            if (piece) piece.AssignNet(netId);
            if (!piece || Kinematic) return piece;
            for (int i = 0; i < Bodies.Length; i++)
                if (Bodies[i] && piece.Bodies[i]) piece.Bodies[i].linearVelocity += Bodies[i].linearVelocity;
            return piece;
        }

        public static GibPiece Build(GoreMeshData data, Transform[] liveBones, Matrix4x4 rendererToWorld, Material[] bodyMaterials,
            Vector3 velocity, int renderLayer, string owner, string name, IList<GibCosmetic> cosmetics, IEnumerable<Collider> ignore,
            Renderer sourceRenderer = null, bool cloneCosmeticMeshes = false)
        {
            if (data == null || data.Parts == 0 || data.VertexCount == 0) return null;
            int n = data.VertexCount;
            var world = new Vector3[n]; var worldN = new Vector3[n];
            var worldT = data.HasTangents ? new Vector4[n] : null;
            data.Skin(liveBones, rendererToWorld, world, worldN, worldT);

            var centroid = Vector3.zero;
            for (int i = 0; i < n; i++) centroid += world[i];
            centroid /= n;

            var rootGo = new GameObject("Gib " + name) { layer = renderLayer };
            rootGo.transform.position = centroid;
            var piece = rootGo.AddComponent<GibPiece>();
            piece.Owner = owner;
            piece.Born = Time.time;
            piece.Parts = data.Parts;

            var primary = new int[GibParts.Count];
            for (int p = 0; p < primary.Length; p++) primary[p] = -1;
            var bestDepth = new int[GibParts.Count];
            for (int i = 0; i < data.BoneParts.Length; i++)
            {
                if (i >= liveBones.Length || !liveBones[i]) continue;
                int p = (int)data.BoneParts[i];
                int depth = Depth(liveBones[i]);
                if (primary[p] < 0 || depth < bestDepth[p]) { primary[p] = i; bestDepth[p] = depth; }
            }

            var ownerPart = new int[n];
            for (int v = 0; v < n; v++)
            {
                var w = data.Weights[v];
                ownerPart[v] = (int)data.BoneParts[w.boneIndex0];
            }

            var partGo = new Transform[GibParts.Count];
            for (int p = 0; p < GibParts.Count; p++)
            {
                if (!GibParts.Has(data.Parts, (GibPart)p)) continue;
                var go = new GameObject(((GibPart)p).ToString()) { layer = GoreHost.PieceLayer };
                go.transform.SetParent(rootGo.transform, false);
                if (primary[p] >= 0) go.transform.SetPositionAndRotation(liveBones[primary[p]].position, liveBones[primary[p]].rotation);
                else
                {
                    var c = Vector3.zero; int count = 0;
                    for (int v = 0; v < n; v++) if (ownerPart[v] == p) { c += world[v]; count++; }
                    go.transform.SetPositionAndRotation(count > 0 ? c / count : centroid, rendererToWorld.rotation);
                }
                partGo[p] = go.transform;
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = GibParts.Mass((GibPart)p);
                rb.linearDamping = .05f;
                rb.angularDamping = .9f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                rb.solverIterations = 14;
                rb.maxDepenetrationVelocity = 3f;
                piece.Bodies[p] = rb;
                var contact = go.AddComponent<GibPiecePart>();
                contact.Piece = piece; contact.Part = (GibPart)p; contact.Body = rb;
            }
            var rootPart = piece.Root ? piece.Root.transform : rootGo.transform;

            var clones = new Transform[data.Bindposes.Length];
            for (int i = 0; i < clones.Length; i++)
            {
                int p = (int)data.BoneParts[i];
                var host = partGo[p] ? partGo[p] : rootPart;
                if (i == primary[p] && partGo[p]) { clones[i] = partGo[p]; continue; }
                if (partGo[p] && i < liveBones.Length && liveBones[i])
                {
                    var c = new GameObject(liveBones[i].name).transform;
                    c.SetParent(host, false);
                    c.SetPositionAndRotation(liveBones[i].position, liveBones[i].rotation);
                    clones[i] = c;
                }
                else clones[i] = host;
            }

            var pd = data.Clone();
            var toLocal = rootGo.transform.worldToLocalMatrix;
            for (int v = 0; v < n; v++)
            {
                pd.Positions[v] = toLocal.MultiplyPoint3x4(world[v]);
                pd.Normals[v] = toLocal.MultiplyVector(worldN[v]).normalized;
                if (worldT != null)
                {
                    var t = worldT[v];
                    var tv = toLocal.MultiplyVector(new Vector3(t.x, t.y, t.z)).normalized;
                    pd.Tangents[v] = new Vector4(tv.x, tv.y, tv.z, t.w);
                }
            }
            var rootL2W = rootGo.transform.localToWorldMatrix;
            for (int i = 0; i < clones.Length; i++) pd.Bindposes[i] = clones[i].worldToLocalMatrix * rootL2W;
            piece.Data = pd;
            piece.Bones = clones;

            var smr = rootGo.AddComponent<SkinnedMeshRenderer>();
            piece.mesh = pd.ToMesh("Gib " + name);
            smr.sharedMesh = piece.mesh;
            smr.bones = clones;
            smr.rootBone = rootPart;
            rootGo.AddComponent<Ragdoll>();
            var mats = new Material[pd.Submeshes.Length + 1];
            for (int i = 0; i < pd.Submeshes.Length; i++)
                mats[i] = bodyMaterials != null && bodyMaterials.Length > 0 ? bodyMaterials[Mathf.Min(i, bodyMaterials.Length - 1)] : GoreAssets.Flesh;
            mats[mats.Length - 1] = GoreAssets.Flesh;
            smr.sharedMaterials = mats;
            if (sourceRenderer) CopyMaterialProperties(sourceRenderer, smr);
            piece.Renderer = smr;

            var colliders = new List<Collider>();
            for (int p = 0; p < GibParts.Count; p++)
            {
                if (!partGo[p]) continue;
                var t = partGo[p];
                bool any = false;
                var min = Vector3.one * float.MaxValue; var max = Vector3.one * float.MinValue;
                for (int v = 0; v < n; v++)
                {
                    if (ownerPart[v] != p) continue;
                    var lp = t.InverseTransformPoint(world[v]);
                    min = Vector3.Min(min, lp); max = Vector3.Max(max, lp);
                    any = true;
                }
                if (!any) { min = -Vector3.one * .04f; max = Vector3.one * .04f; }
                colliders.Add(FitCollider(t.gameObject, (GibPart)p, (min + max) * .5f, max - min));
            }

            for (int p = 0; p < GibParts.Count; p++)
            {
                if (!partGo[p] || p == (int)GibPart.Torso) continue;
                int parent = (int)GibParts.Parent((GibPart)p);
                if (!partGo[parent]) continue;
                Joint((GibPart)p, partGo[p], piece.Bodies[parent], colliders);
            }

            for (int i = 0; i < colliders.Count; i++)
                for (int j = i + 1; j < colliders.Count; j++)
                    Physics.IgnoreCollision(colliders[i], colliders[j]);
            if (ignore != null)
                foreach (var other in ignore)
                    if (other)
                    {
                        piece.ignoredColliders.Add(other);
                        foreach (var c in colliders) Physics.IgnoreCollision(c, other);
                    }

            if (cosmetics != null)
                foreach (var cos in cosmetics)
                    if (cos?.Source && partGo[(int)cos.Part]) CloneCosmetic(piece, cos, partGo[(int)cos.Part], cloneCosmeticMeshes);
            if (GoreHost.TraceCosmetics?.Invoke() == true)
            {
                var missing = new List<string>();
                if (cosmetics != null)
                    foreach (var cos in cosmetics)
                        if (cos?.Source && !partGo[(int)cos.Part]) missing.Add(cos.Source.name + ":" + cos.Part);
                GoreHost.Log?.Invoke($"Piece {name} (parts {data.Parts:x}): {piece.cosmeticCopies.Count}/{cosmetics?.Count ?? 0} cosmetics copied" +
                    (missing.Count > 0 ? $", no part for [{string.Join(", ", missing)}]" : ""));
            }

            foreach (var b in piece.Bodies)
            {
                if (!b) continue;
                b.linearVelocity = velocity;
                b.angularVelocity = Random.onUnitSphere * Random.Range(1f, 4f);
            }
            GoreHost.AttachGibProp?.Invoke(rootGo, piece.Root);
            GibRegistry.Add(piece);
            return piece;
        }

        private static int Depth(Transform t)
        {
            int d = 0;
            while (t.parent) { t = t.parent; d++; }
            return d;
        }

        private static Collider FitCollider(GameObject go, GibPart part, Vector3 center, Vector3 size)
        {
            size = Vector3.Max(size, Vector3.one * .03f);
            Collider col;
            if (part == GibPart.Head)
            {
                var s = go.AddComponent<SphereCollider>();
                s.center = center;
                s.radius = (size.x + size.y + size.z) / 6f * .92f;
                col = s;
            }
            else if (part is GibPart.HandL or GibPart.HandR)
            {
                var b = go.AddComponent<BoxCollider>();
                b.center = center;
                b.size = size * .85f;
                col = b;
            }
            else
            {
                int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                float length = size[axis];
                float r = (size.x + size.y + size.z - length) * .25f * .88f;
                var c = go.AddComponent<CapsuleCollider>();
                c.center = center;
                c.direction = axis;
                c.radius = Mathf.Max(.02f, r);
                c.height = Mathf.Max(length, c.radius * 2f);
                col = c;
            }
            col.includeLayers = Physics.AllLayers;
            col.excludeLayers = 0;
            col.sharedMaterial = GoreAssets.BodyFriction;
            return col;
        }

        private static void Joint(GibPart part, Transform t, Rigidbody parent, List<Collider> colliders)
        {
            var j = t.gameObject.AddComponent<CharacterJoint>();
            j.connectedBody = parent;
            j.anchor = Vector3.zero;
            var col = t.GetComponent<Collider>();
            var along = col ? col.bounds.center - t.position : t.up;
            var axis = t.InverseTransformDirection(along.sqrMagnitude > 1e-6f ? along.normalized : t.up);
            j.axis = axis;
            j.swingAxis = Vector3.Cross(axis, Mathf.Abs(axis.y) < .9f ? Vector3.up : Vector3.right).normalized;
            (float twist, float swing1, float swing2) = part switch
            {
                GibPart.Head => (35f, 45f, 40f),
                GibPart.UpperArmL or GibPart.UpperArmR => (60f, 95f, 70f),
                GibPart.ForearmL or GibPart.ForearmR => (40f, 120f, 25f),
                _ => (50f, 70f, 45f)
            };
            j.lowTwistLimit = new SoftJointLimit { limit = -twist };
            j.highTwistLimit = new SoftJointLimit { limit = twist };
            j.swing1Limit = new SoftJointLimit { limit = swing1 };
            j.swing2Limit = new SoftJointLimit { limit = swing2 };
            j.enableProjection = true;
            j.projectionDistance = .03f;
            j.projectionAngle = 12f;
            j.enablePreprocessing = false;
        }

        private static void CloneCosmetic(GibPiece piece, GibCosmetic cosmetic, Transform part, bool cloneMesh)
        {
            var copy = CopyCosmetic(cosmetic.Source, part, out var mesh, piece.gameObject.layer, cloneMesh);
            if (copy && cosmetic.Part == GibPart.Head &&
                string.Equals(copy.name, "GorillaFace", StringComparison.OrdinalIgnoreCase))
                copy.transform.localPosition = new Vector3(0f, -1.6421f, 0.231f);
            piece.Own(mesh);
            if (copy) piece.cosmeticCopies.Add(new GibCosmetic { Source = copy, Part = cosmetic.Part });
        }

        internal static MeshRenderer CopyCosmetic(Renderer source, Transform parent, out Mesh baked, int? renderLayer = null,
            bool cloneMesh = false)
        {
            baked = null;
            GameObject go = null;
            try
            {
                Mesh mesh;
                if (source is SkinnedMeshRenderer skinned)
                {
                    if (!skinned.sharedMesh) return null;
                    baked = mesh = new Mesh { name = source.name + " (gib)" };
                    skinned.BakeMesh(mesh, false);
                }
                else
                {
                    var filter = source.GetComponent<MeshFilter>();
                    if (!filter || !filter.sharedMesh) return null;
                    mesh = filter.sharedMesh;
                    bool cameraBounds = source.GetComponentInParent<GorillaTag.Rendering.FirstPersonMeshCullingDisabler>(true);
                    if (cloneMesh || cameraBounds) baked = mesh = Object.Instantiate(mesh);
                    if (cameraBounds && mesh.isReadable) mesh.RecalculateBounds();
                }
                go = new GameObject(source.name) { layer = renderLayer ?? source.gameObject.layer };
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                MatchScale(go.transform, source.transform);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = source.sharedMaterials;
                r.shadowCastingMode = source.shadowCastingMode == ShadowCastingMode.ShadowsOnly
                    ? ShadowCastingMode.On : source.shadowCastingMode;
                r.renderingLayerMask = source.renderingLayerMask;
                CopyMaterialProperties(source, r);
                return r;
            }
            catch (Exception ex)
            {
                if (go) Object.Destroy(go);
                if (baked) Object.Destroy(baked);
                baked = null;
                GoreHost.Log?.Invoke($"Could not copy cosmetic {source.name}: {ex.Message}");
                return null;
            }
        }

        internal static void MatchScale(Transform copy, Transform source)
        {
            var scale = source.lossyScale;
            var parentScale = copy.parent.lossyScale;
            copy.localScale = new Vector3(Ratio(scale.x, parentScale.x), Ratio(scale.y, parentScale.y), Ratio(scale.z, parentScale.z));

            static float Ratio(float axis, float parentAxis) => Mathf.Abs(parentAxis) > 1e-6f ? axis / parentAxis : 1f;
        }

        internal static void CopyMaterialProperties(Renderer source, Renderer copy)
        {
            if (!source.HasPropertyBlock()) return;
            var properties = new MaterialPropertyBlock();
            source.GetPropertyBlock(properties);
            copy.SetPropertyBlock(properties);
            int count = Mathf.Min(source.sharedMaterials.Length, copy.sharedMaterials.Length);
            for (int i = 0; i < count; i++)
            {
                source.GetPropertyBlock(properties, i);
                if (!properties.isEmpty) copy.SetPropertyBlock(properties, i);
            }
        }
    }

    public sealed class GibPiecePart : MonoBehaviour
    {
        public GibPiece Piece;
        public GibPart Part;
        public Rigidbody Body;
        private float still;
        private bool pooled;

        private bool Heavy => Part is GibPart.Torso or GibPart.Head;

        private void OnCollisionEnter(Collision c)
        {
            if (!Body || Body.isKinematic || c.contactCount == 0 ||
                c.relativeVelocity.sqrMagnitude < 1.4f * 1.4f ||
                IsGib(c) || !Piece.TryReserveContact(.16f)) return;
            var contact = c.GetContact(0);
            GoreFX.Impact(c.collider, contact.point, contact.normal, c.relativeVelocity.magnitude, Heavy, Heavy ? 1.4f : 1f);
        }

        private void OnCollisionStay(Collision c)
        {
            if (!Body || Body.isKinematic || c.contactCount == 0 ||
                Body.linearVelocity.sqrMagnitude < .6f * .6f || IsGib(c) ||
                !Piece.TryReserveContact(.25f)) return;
            var contact = c.GetContact(0);
            GoreFX.QueueContact(c.collider, contact.point, contact.normal, Random.Range(.12f, .24f));
        }

        private static bool IsGib(Collision collision) => collision.rigidbody &&
            collision.rigidbody.GetComponentInParent<GibPiece>();

        private Vector3 lastPosition;
        private bool tracked;

        private float Speed()
        {
            if (!Body.isKinematic)
            {
                tracked = false;
                return Body.linearVelocity.magnitude;
            }
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            var position = Body.position;
            float speed = tracked ? (position - lastPosition).magnitude / dt : 0f;
            lastPosition = position;
            tracked = true;
            return speed;
        }

        private void Update()
        {
            if (!Piece || !Body) return;
            float speed = Speed();
            if (pooled || !Piece.Corpse) return;
            if (Part != GibPart.Torso && !HasWound()) return;
            still = speed < .15f ? still + Time.deltaTime : 0f;
            if (still < 1.2f) return;
            pooled = true;
            StartCoroutine(Pool());
        }

        private bool HasWound()
        {
            foreach (var a in Piece.CapAnchors) if (a && a.IsChildOf(transform)) return true;
            return false;
        }

        private IEnumerator Pool()
        {
            float[] sizes = { .35f, .6f, .85f, 1.1f, 1.35f };
            var offset = Random.insideUnitSphere * .08f;
            foreach (float size in sizes)
            {
                if (!Body) yield break;
                var origin = Body.position + Vector3.up * .3f + offset;
                GoreFX.DecalRay(origin, Vector3.down, 1.5f, size, Piece.transform);
                offset += Random.insideUnitSphere * .04f;
                yield return new WaitForSeconds(Random.Range(1.2f, 2.2f));
            }
        }
    }

    public static class GibRegistry
    {
        private static readonly List<GibPiece> pieces = new();

        public static IReadOnlyList<GibPiece> Pieces => pieces;

        internal static void Add(GibPiece piece)
        {
            pieces.Add(piece);
            int max = Mathf.Max(1, GoreHost.MaxPieces?.Invoke() ?? 40);
            for (int i = 0; i < pieces.Count && pieces.Count > max; i++)
            {
                var p = pieces[i];
                if (!p) { pieces.RemoveAt(i--); continue; }
                if (!p.Corpse || p == piece) continue;
                pieces.RemoveAt(i--);
                Object.Destroy(p.gameObject);
            }
        }

        internal static void Remove(GibPiece piece) => pieces.Remove(piece);

        public static GibPiece FindNet(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = pieces.Count - 1; i >= 0; i--)
                if (pieces[i] && pieces[i].NetId == id) return pieces[i];
            return null;
        }

        public static void Clear()
        {
            foreach (var p in pieces.ToArray()) if (p && p.Corpse) Object.Destroy(p.gameObject);
        }

        public static Transform FindPart(string owner, GibPart part)
        {
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var p = pieces[i];
                if (p && p.Owner == owner && p.Part(part)) return p.Part(part);
            }
            return null;
        }
    }

    internal readonly struct GibTear
    {
        internal readonly GibPiece Piece;
        internal readonly int Bone, Seed;
        internal readonly Vector3 Point, HandTarget, Impulse;

        internal GibTear(GibPiece piece, int bone, Vector3 point, Vector3 handTarget, Vector3 impulse, int seed)
        {
            Piece = piece;
            Bone = bone;
            Point = point;
            HandTarget = handTarget;
            Impulse = impulse;
            Seed = seed;
        }
    }

    internal sealed class GibPrePull
    {
        private readonly Transform parent;
        private readonly Transform point, grip;
        private readonly Vector3 offset, gripLocalPoint;
        private readonly int gripIndex;
        private readonly Quaternion startRotation;
        private readonly float distance, angle;
        private readonly List<(Transform Original, Transform Copy, float Weight)> bones = new();
        private readonly Dictionary<Renderer, (MeshRenderer Copy, float Weight)> cosmetics = new();
        private readonly List<Mesh> bakedMeshes = new();
        private Vector3 lastPoint;

        internal readonly GibCut Cut;
        internal readonly uint Parts;
        internal readonly Transform[] OriginalBones, Pose;
        internal readonly Action<GibTear> OnTear;
        internal bool IsValid => point && grip;
        internal bool Uses(Transform anchor) => point == anchor;

        private GibPrePull(GibCut cut, uint parts, Transform point, int gripIndex, Vector3 contact, Transform[] liveBones,
            Transform overlay, float distance, float angle, Action<GibTear> onTear)
        {
            Cut = cut;
            Parts = parts;
            this.point = point;
            this.gripIndex = gripIndex;
            grip = liveBones[gripIndex];
            this.distance = distance;
            this.angle = angle;
            OnTear = onTear;
            OriginalBones = liveBones;
            Pose = (Transform[])liveBones.Clone();
            gripLocalPoint = grip.InverseTransformPoint(contact);
            offset = contact - point.position;
            startRotation = point.rotation;
            lastPoint = point.position;
            parent = new GameObject("Gib pre-pull pose").transform;
            parent.SetParent(overlay, false);
        }

        internal static GibPrePull Create(GibCut cut, uint parts, Transform point, Transform overlay,
            Transform[] liveBones, GibPart[] boneParts, GibPart jointPart, float distance, float angle,
            Action<GibTear> onTear, int contactedBone, Vector3 contact)
        {
            Transform joint = null;
            int gripIndex = contactedBone;
            float nearest = float.PositiveInfinity;
            int count = Mathf.Min(liveBones.Length, boneParts.Length);
            for (int i = 0; i < count; i++)
            {
                var bone = liveBones[i];
                if (!bone) continue;
                if (!joint && boneParts[i] == jointPart) joint = bone;
                if (contactedBone >= 0 || !GibParts.Has(parts, boneParts[i])) continue;
                float squared = (bone.position - point.position).sqrMagnitude;
                if (squared >= nearest) continue;
                nearest = squared;
                gripIndex = i;
            }
            if (gripIndex < 0 || gripIndex >= count || !liveBones[gripIndex] || !GibParts.Has(parts, boneParts[gripIndex])) return null;

            var grip = liveBones[gripIndex];
            if (contactedBone < 0) contact = grip.position;
            var pull = new GibPrePull(cut, parts, point, gripIndex, contact, liveBones, overlay, distance, angle, onTear);
            var origin = joint ? joint.position : grip.position;
            float span = Vector3.Distance(origin, grip.position);
            for (int i = 0; i < count; i++)
            {
                var bone = liveBones[i];
                if (!bone || !GibParts.Has(parts, boneParts[i])) continue;
                var copy = new GameObject(bone.name).transform;
                copy.SetParent(pull.parent, false);
                copy.SetPositionAndRotation(bone.position, bone.rotation);
                GibPiece.MatchScale(copy, bone);
                float weight = bone == grip || span < .01f ? 1f :
                    Mathf.Lerp(.15f, 1f, Vector3.Distance(origin, bone.position) / span);
                pull.Pose[i] = copy;
                pull.bones.Add((bone, copy, weight));
            }
            return pull;
        }

        internal bool AddCosmetic(Renderer source)
        {
            var copy = GibPiece.CopyCosmetic(source, parent, out var baked);
            if (!copy) return false;
            float nearest = float.PositiveInfinity, weight = 1f;
            foreach (var bone in bones)
            {
                float squared = (bone.Original.position - source.transform.position).sqrMagnitude;
                if (squared >= nearest) continue;
                nearest = squared;
                weight = bone.Weight;
            }
            cosmetics.Add(source, (copy, weight));
            if (baked) bakedMeshes.Add(baked);
            return true;
        }

        internal Renderer CosmeticPose(Renderer source) =>
            cosmetics.TryGetValue(source, out var cosmetic) && cosmetic.Copy ? cosmetic.Copy : source;

        internal void GiveMeshesTo(GibPiece piece)
        {
            foreach (var mesh in bakedMeshes) piece.Own(mesh);
            bakedMeshes.Clear();
        }

        internal GibTear Complete(GibPiece piece, Vector3 impulse, int seed) => new(piece, gripIndex,
            Pose[gripIndex].TransformPoint(gripLocalPoint), point.position + offset, impulse, seed);

        internal bool Update(float dt, out Vector3 impulse)
        {
            var current = point.position;
            var delta = current + offset - grip.TransformPoint(gripLocalPoint);
            var stretch = Vector3.ClampMagnitude(delta, distance);
            foreach (var bone in bones)
                if (bone.Original)
                    bone.Copy.SetPositionAndRotation(bone.Original.position + stretch * bone.Weight, bone.Original.rotation);
            foreach (var (source, cosmetic) in cosmetics)
            {
                bool visible = source && source.enabled && source.gameObject.activeInHierarchy;
                cosmetic.Copy.enabled = visible;
                if (visible)
                    cosmetic.Copy.transform.SetPositionAndRotation(source.transform.position + stretch * cosmetic.Weight,
                        source.transform.rotation);
            }

            var velocity = dt > 0f ? (current - lastPoint) / dt : Vector3.zero;
            lastPoint = current;
            impulse = Vector3.ClampMagnitude(velocity, 8f) + stretch.normalized * 2f;
            return delta.sqrMagnitude >= distance * distance || Quaternion.Angle(startRotation, point.rotation) >= angle;
        }

        internal void Dispose()
        {
            if (parent)
            {
                parent.gameObject.SetActive(false);
                Object.Destroy(parent.gameObject);
            }
            foreach (var mesh in bakedMeshes) if (mesh) Object.Destroy(mesh);
        }
    }

    internal static class GibArmGrab
    {
        internal static bool Find(GoreMeshData mesh, Transform[] bones, Matrix4x4 fallback, bool leftArm,
            Vector3 hand, float reach, uint availableParts, out int bone, out Vector3 point)
        {
            bone = -1;
            point = default;
            uint parts = availableParts & GibParts.Detaches(leftArm ? GibCut.ArmL : GibCut.ArmR);
            if (parts == 0) return false;

            var vertices = new Vector3[mesh.VertexCount];
            mesh.Skin(bones, fallback, vertices, null, null);
            float best = reach * reach;
            foreach (var triangles in mesh.Submeshes)
            {
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    int boneA = mesh.Weights[a].boneIndex0, boneB = mesh.Weights[b].boneIndex0, boneC = mesh.Weights[c].boneIndex0;
                    if (!GibParts.Has(parts, mesh.BoneParts[boneA]) || !GibParts.Has(parts, mesh.BoneParts[boneB]) ||
                        !GibParts.Has(parts, mesh.BoneParts[boneC])) continue;

                    var contact = ClosestPoint(hand, vertices[a], vertices[b], vertices[c]);
                    float distance = (contact - hand).sqrMagnitude;
                    if (distance >= best) continue;

                    int nearestBone = boneA;
                    float nearest = (contact - vertices[a]).sqrMagnitude;
                    float distanceB = (contact - vertices[b]).sqrMagnitude;
                    if (distanceB < nearest) { nearest = distanceB; nearestBone = boneB; }
                    if ((contact - vertices[c]).sqrMagnitude < nearest) nearestBone = boneC;
                    if (nearestBone >= bones.Length || !bones[nearestBone]) continue;
                    bone = nearestBone;
                    point = contact;
                    best = distance;
                }
            }
            return bone >= 0;
        }

        private static Vector3 ClosestPoint(Vector3 point, Vector3 a, Vector3 b, Vector3 c)
        {
            var ab = b - a;
            var ac = c - a;
            var normal = Vector3.Cross(ab, ac);
            float area = normal.sqrMagnitude;
            if (area > 1e-12f)
            {
                var ap = point - a;
                float v = Vector3.Dot(Vector3.Cross(ap, ac), normal) / area;
                float w = Vector3.Dot(Vector3.Cross(ab, ap), normal) / area;
                if (v >= 0f && w >= 0f && v + w <= 1f) return a + v * ab + w * ac;
            }

            var first = OnEdge(point, a, b);
            var second = OnEdge(point, b, c);
            var third = OnEdge(point, c, a);
            var best = (first - point).sqrMagnitude <= (second - point).sqrMagnitude ? first : second;
            return (best - point).sqrMagnitude <= (third - point).sqrMagnitude ? best : third;
        }

        private static Vector3 OnEdge(Vector3 point, Vector3 a, Vector3 b)
        {
            var edge = b - a;
            float length = edge.sqrMagnitude;
            return length > 1e-12f ? a + edge * Mathf.Clamp01(Vector3.Dot(point - a, edge) / length) : a;
        }
    }

    internal static class GibRigCosmetics
    {
        private sealed class EquippedSet
        {
            internal string Owner;
            internal CosmeticsController.CosmeticSet Set;
        }

        private static readonly ConditionalWeakTable<VRRig, EquippedSet> Equipped = new();
        private static readonly AccessTools.FieldRef<VRRig, bool> Initialized =
            AccessTools.FieldRefAccess<VRRig, bool>("initializedCosmetics");
        private static readonly FieldInfo RigIndices = AccessTools.Field(typeof(CosmeticsV2Spawner_Dirty), "_gVRRigDatasIndexByRig");
        private static readonly FieldInfo Records = AccessTools.Field(typeof(CosmeticsV2Spawner_Dirty), "_g_recordsByRig");
        private static readonly FieldInfo Pending = AccessTools.Field(
            AccessTools.Inner(typeof(CosmeticsV2Spawner_Dirty), "CosmeticRecord"), "pending");

        internal static bool Ready(VRRig rig)
        {
            if (!rig || !rig.gameObject.activeInHierarchy || !CosmeticsV2Spawner_Dirty.isPrepared || !Initialized(rig) ||
                rig.mergedSet?.items is not { } items || rig.cosmeticsObjectRegistry is not { } registry ||
                !CosmeticsController.hasInstance) return false;

            var cosmetics = CosmeticsController.instance;
            if (rig.isOfflineVRRig)
            {
                if (rig.cosmeticSet != cosmetics.activeMergedSet) return false;
            }
            else if (Equipped.TryGetValue(rig, out var equipped) &&
                (equipped.Owner != rig.Creator?.UserId || equipped.Set != rig.cosmeticSet)) return false;

            IDictionary loads = null;
            foreach (var item in items)
            {
                if (item.isNullItem || string.IsNullOrEmpty(item.displayName) ||
                    registry.TryGetLoaded(item.displayName, out _)) continue;
                var id = cosmetics.GetItemNameFromDisplayName(item.displayName);
                if (string.IsNullOrEmpty(id) || !rig.IsItemAllowed(id)) continue;
                loads ??= LoadRecords(rig);
                if (loads?[id] is not { } record || !Equals(Pending?.GetValue(record), 0)) return false;
            }
            return true;
        }

        private static IDictionary LoadRecords(VRRig rig) =>
            RigIndices?.GetValue(null) is Dictionary<VRRig, int> indices && indices.TryGetValue(rig, out int index) &&
            Records?.GetValue(null) is IDictionary[] records && index >= 0 && index < records.Length ? records[index] : null;

        internal static IEnumerable<(Renderer Renderer, GibPart Part)> EquippedRenderers(VRRig rig, bool localPlayer = false)
        {
            if (!rig || !CosmeticsController.hasInstance || rig.mergedSet?.items is not { } items ||
                rig.cosmeticsObjectRegistry is not { } registry) yield break;

            bool local = localPlayer || rig.isOfflineVRRig;
            var rigRoot = rig.transform;
            bool Active(GameObject obj) => GibBody.CosmeticActive(obj, rigRoot, local);
            var firstPerson = local && GTPlayer.Instance ? GTPlayer.Instance.CosmeticsHeadTarget : null;
            var renderers = new HashSet<Renderer>();
            var children = new List<Renderer>();
            void Collect(List<GameObject> roots)
            {
                if (roots == null) return;
                foreach (var root in roots)
                {
                    if (!Active(root)) continue;
                    root.GetComponentsInChildren(local, children);
                    renderers.UnionWith(children);
                }
            }
            for (int slot = 0; slot < items.Length; slot++)
            {
                var item = items[slot];
                if (item.isNullItem || string.IsNullOrEmpty(item.displayName) ||
                    !rig.IsItemAllowed(CosmeticsController.instance.GetItemNameFromDisplayName(item.displayName)) ||
                    !registry.TryGetLoaded(item.displayName, out var equipped)) continue;

                renderers.Clear();
                renderers.UnionWith(equipped.allRenderers);
                Collect(equipped.objects);
                Collect(equipped.leftObjects);
                Collect(equipped.rightObjects);
                Collect(equipped.holdableObjects);
                bool hasWorldModel = false;
                if (firstPerson)
                    foreach (var r in renderers)
                        if ((r is MeshRenderer || r is SkinnedMeshRenderer) && r && Active(r.gameObject) &&
                            !r.transform.IsChildOf(firstPerson)) { hasWorldModel = true; break; }
                foreach (var renderer in renderers)
                {
                    if (!renderer || !Active(renderer.gameObject) ||
                        !local && (!renderer.enabled && !equipped.allRenderers.Contains(renderer) ||
                                   renderer.forceRenderingOff && !GibBody.HiddenByGore(renderer))) continue;
                    if (firstPerson && renderer.transform.IsChildOf(firstPerson))
                    {
                        if (!hasWorldModel) yield return (renderer, GibPart.Head);
                    }
                    else
                    {
                        var part = SlotPart((CosmeticsController.CosmeticSlots)slot);
                        if (part is GibPart.HandL or GibPart.HandR or GibPart.ForearmL or GibPart.ForearmR)
                        {
                            bool hand = part is GibPart.HandL or GibPart.HandR;
                            if (Under(renderer.transform, equipped.leftObjects)) part = hand ? GibPart.HandL : GibPart.ForearmL;
                            else if (Under(renderer.transform, equipped.rightObjects)) part = hand ? GibPart.HandR : GibPart.ForearmR;
                        }
                        yield return (renderer, part);
                    }
                }
            }
        }

        private static bool Under(Transform child, List<GameObject> roots)
        {
            if (roots != null)
                foreach (var root in roots)
                    if (root && child.IsChildOf(root.transform)) return true;
            return false;
        }

        private static GibPart SlotPart(CosmeticsController.CosmeticSlots slot) => slot switch
        {
            CosmeticsController.CosmeticSlots.Hat or CosmeticsController.CosmeticSlots.Face or
            CosmeticsController.CosmeticSlots.EarLeft or CosmeticsController.CosmeticSlots.EarRight or
            CosmeticsController.CosmeticSlots.EarBoth or CosmeticsController.CosmeticSlots.NoseLeft or
            CosmeticsController.CosmeticSlots.NoseRight or CosmeticsController.CosmeticSlots.NoseBoth or
            CosmeticsController.CosmeticSlots.GlassesLeft or CosmeticsController.CosmeticSlots.GlassesRight or
            CosmeticsController.CosmeticSlots.GlassesBoth or CosmeticsController.CosmeticSlots.EyeLeft or
            CosmeticsController.CosmeticSlots.EyeRight or CosmeticsController.CosmeticSlots.EyeBoth or
            CosmeticsController.CosmeticSlots.Mouth or CosmeticsController.CosmeticSlots.Hair or
            CosmeticsController.CosmeticSlots.FacialHair => GibPart.Head,
            CosmeticsController.CosmeticSlots.ArmLeft => GibPart.ForearmL,
            CosmeticsController.CosmeticSlots.ArmRight => GibPart.ForearmR,
            CosmeticsController.CosmeticSlots.HandLeft => GibPart.HandL,
            CosmeticsController.CosmeticSlots.HandRight => GibPart.HandR,
            _ => GibPart.Torso
        };

        [HarmonyPatch(typeof(VRRig), nameof(VRRig.LocalUpdateCosmeticsWithTryon))]
        private static class ReceiveEquippedSet
        {
            private static void Postfix(VRRig __instance)
            {
                if (__instance.isOfflineVRRig) return;
                var equipped = Equipped.GetValue(__instance, _ => new EquippedSet());
                equipped.Owner = __instance.Creator?.UserId;
                equipped.Set = __instance.cosmeticSet;
            }
        }

        [HarmonyPatch(typeof(VRRig), nameof(VRRig.OnDisable))]
        private static class ClearEquippedSet
        {
            private static void Postfix(VRRig __instance) => Equipped.Remove(__instance);
        }
    }

    public enum GibPart : byte { Torso, Head, UpperArmL, ForearmL, HandL, UpperArmR, ForearmR, HandR }

    public enum GibCut : byte { ArmL, ArmR, ForearmL, ForearmR, Head, Waist }

    public static class GibParts
    {
        public const int Count = 8;
        public const uint All = (1u << Count) - 1;
        public const int CutCount = 6;

        public static uint Bit(GibPart part) => 1u << (int)part;
        public static bool Has(uint mask, GibPart part) => (mask & Bit(part)) != 0;

        private const uint ArmLBits = (1u << (int)GibPart.UpperArmL) | (1u << (int)GibPart.ForearmL) | (1u << (int)GibPart.HandL);
        private const uint ArmRBits = (1u << (int)GibPart.UpperArmR) | (1u << (int)GibPart.ForearmR) | (1u << (int)GibPart.HandR);

        public static uint Detaches(GibCut cut) => cut switch
        {
            GibCut.ArmL => ArmLBits,
            GibCut.ArmR => ArmRBits,
            GibCut.ForearmL => Bit(GibPart.ForearmL) | Bit(GibPart.HandL),
            GibCut.ForearmR => Bit(GibPart.ForearmR) | Bit(GibPart.HandR),
            GibCut.Head => Bit(GibPart.Head),
            GibCut.Waist => Bit(GibPart.Head) | ArmLBits | ArmRBits,
            _ => 0
        };

        public static bool IsLethal(GibCut cut) => cut is GibCut.Head or GibCut.Waist;

        public static GibPart Parent(GibPart part) => part switch
        {
            GibPart.ForearmL => GibPart.UpperArmL,
            GibPart.HandL => GibPart.ForearmL,
            GibPart.ForearmR => GibPart.UpperArmR,
            GibPart.HandR => GibPart.ForearmR,
            _ => GibPart.Torso
        };

        public static float Mass(GibPart part) => part switch
        {
            GibPart.Torso => 7f,
            GibPart.Head => 2.4f,
            GibPart.UpperArmL or GibPart.UpperArmR => 1.6f,
            GibPart.ForearmL or GibPart.ForearmR => 1.1f,
            _ => .6f
        };

        public static GibPart Classify(string boneName)
        {
            if (string.IsNullOrEmpty(boneName)) return GibPart.Torso;
            string n = StripSuffix(boneName.ToLowerInvariant());
            if (n.Contains("head") || n.Contains("jaw") || n.Contains("eye") || n.Contains("neck")) return GibPart.Head;
            bool left = n.EndsWith(".l") || n.EndsWith("_l") || n.EndsWith("left");
            bool right = n.EndsWith(".r") || n.EndsWith("_r") || n.EndsWith("right");
            if (!left && !right) return GibPart.Torso;
            if (n.Contains("shoulder") || n.Contains("clavicle")) return GibPart.Torso;
            if (n.Contains("upper_arm") || n.Contains("upperarm")) return left ? GibPart.UpperArmL : GibPart.UpperArmR;
            if (n.Contains("forearm") || n.Contains("lowerarm")) return left ? GibPart.ForearmL : GibPart.ForearmR;
            return left ? GibPart.HandL : GibPart.HandR;
        }

        public static string StripSuffix(string lower)
        {
            foreach (var suffix in new[] { "_new", "_skl", "_nhd", "_end" })
                if (lower.EndsWith(suffix)) return lower.Substring(0, lower.Length - suffix.Length);
            return lower;
        }

        public static bool TryParseCut(string text, out GibCut cut)
        {
            switch ((text ?? "").Trim().ToLowerInvariant())
            {
                case "arml": case "leftarm": case "larm": cut = GibCut.ArmL; return true;
                case "armr": case "rightarm": case "rarm": cut = GibCut.ArmR; return true;
                case "forearml": case "lforearm": case "elbowl": cut = GibCut.ForearmL; return true;
                case "forearmr": case "rforearm": case "elbowr": cut = GibCut.ForearmR; return true;
                case "head": case "neck": cut = GibCut.Head; return true;
                case "waist": case "half": case "torso": cut = GibCut.Waist; return true;
                default: cut = default; return false;
            }
        }
    }

    public static class GoreHost
    {
        public static Func<Collider, Vector3, Vector3, float, Color32, GameObject> ProjectDecal;
        internal static Func<Collider, Vector3, Vector3, float, Color32, bool, GameObject> ProjectContactDecal;
        internal static Action<GameObject, Rigidbody> AttachGibProp;
        public static Func<Shader> LitShader = () => Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        public static Func<Shader> ParticleShader = () => Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
        public static Func<int, Material> BloodMaterial = _ => null;
        public static int BloodVariants = 8;
        public static Func<string, AudioClip> LoadClip = _ => null;
        public static Func<IEnumerable<string>> ClipNames = () => Array.Empty<string>();
        public static Func<float> Volume = () => 1f;
        public static Func<int> MaxPieces = () => 40;
        public static Func<float> DecalScale = () => 1f;
        public static Func<bool> TraceCosmetics = () => false;
        public static Action<string> Log = message => GPhys.Log.Info("[Gore] " + message);
        public static int SurfaceMask = Physics.DefaultRaycastLayers;
        public static int PieceLayer;

        public static Func<string> LocalId = () => null;
        internal static string NetCreator;
        internal static Action<GibPiece, string, string> PieceEvent;
    }

    internal sealed class GoreRunner : MonoBehaviour
    {
        private static GoreRunner instance;
        internal static event Action Tick;

        internal static GoreRunner Instance
        {
            get
            {
                if (instance) return instance;
                var go = new GameObject("GPhys Gore");
                Object.DontDestroyOnLoad(go);
                instance = go.AddComponent<GoreRunner>();
                return instance;
            }
        }

        internal static void Ensure()
        {
            if (!instance) _ = Instance;
        }

        internal static void After(float seconds, Action action) => Instance.StartCoroutine(Delay(seconds, action));

        private static IEnumerator Delay(float seconds, Action action)
        {
            yield return new WaitForSeconds(seconds);
            try { action(); }
            catch (Exception ex) { GoreHost.Log?.Invoke("Delayed gore action failed: " + ex); }
        }

        private void Update()
        {
            GoreFX.RefillBudget(Time.deltaTime);
            GoreFX.FlushContacts();
            try { Tick?.Invoke(); }
            catch (Exception ex) { GoreHost.Log?.Invoke("Gore tick failed: " + ex); }
        }
    }

    public static class GoreAssets
    {
        private static Texture2D fleshTexture;
        private static Color32[] fleshPixels;
        private static Material[] agedFlesh;
        public const int AgeSteps = 5;
        private static Material flesh, chunkFlesh, blood, muscle, transparent;
        private static Mesh[] chunks;
        private static Mesh droplet;
        private static PhysicsMaterial bodyFriction;

        public static readonly Color32 BloodDark = new(92, 2, 6, 255);
        public static readonly Color32 BloodMid = new(150, 6, 10, 255);
        public static readonly Color32 BloodBright = new(196, 18, 18, 255);

        public static Color32 RandomBlood(float brightness = .5f)
        {
            float t = Mathf.Clamp01(brightness + Random.Range(-.3f, .3f));
            return t < .5f ? Color32.Lerp(BloodDark, BloodMid, t * 2f) : Color32.Lerp(BloodMid, BloodBright, (t - .5f) * 2f);
        }

        public static Texture2D FleshTexture
        {
            get
            {
                if (fleshTexture) return fleshTexture;
                const int size = 48;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "GPhys Gore Flesh", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[size * size];
                var rng = new System.Random(1337);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + .5f) / size - .5f, v = (y + .5f) / size - .5f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Atan2(v, u);
                    float grain = (float)rng.NextDouble();
                    float fibre = GoreCutter.Noise(new Vector3(Mathf.Cos(ang) * 6f, Mathf.Sin(ang) * 6f, r * 18f), 7);
                    Color32 c;
                    if (r < .045f) c = Color32.Lerp(new Color32(70, 6, 10, 255), new Color32(120, 18, 22, 255), grain);
                    else if (r < .112f) c = Color32.Lerp(new Color32(238, 228, 204, 255), new Color32(214, 200, 168, 255), grain * .6f);
                    else if (r < .13f) c = new Color32(176, 150, 118, 255);
                    else if (r < .36f)
                    {
                        var meat = Color32.Lerp(new Color32(100, 6, 12, 255), new Color32(168, 18, 24, 255), fibre);
                        if (grain > .93f) meat = new Color32(212, 52, 52, 255);
                        else if (grain < .06f) meat = new Color32(60, 0, 4, 255);
                        c = meat;
                    }
                    else if (r < .45f) c = Color32.Lerp(new Color32(236, 206, 150, 255), new Color32(214, 120, 104, 255), fibre * .8f + grain * .2f);
                    else c = Color32.Lerp(new Color32(96, 6, 8, 255), new Color32(132, 12, 14, 255), grain);
                    px[y * size + x] = c;
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                fleshPixels = px;
                return fleshTexture = tex;
            }
        }

        public static Material AgedFlesh(int step)
        {
            step = Mathf.Clamp(step, 0, AgeSteps);
            if (step == 0) return Flesh;
            agedFlesh ??= new Material[AgeSteps + 1];
            if (agedFlesh[step]) return agedFlesh[step];
            var source = Flesh;
            float t = step / (float)AgeSteps;
            var px = (Color32[])fleshPixels.Clone();
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                float grey = (c.r * .3f + c.g * .59f + c.b * .11f) / 255f;
                var dead = new Color(grey * .78f + .12f, grey * .78f + .12f, grey * .8f + .14f);
                px[i] = Color32.Lerp(c, dead, t);
            }
            var tex = new Texture2D(fleshTexture.width, fleshTexture.height, TextureFormat.RGBA32, false)
                { name = "GPhys Gore Flesh Aged " + step, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var m = new Material(source) { name = "GPhys Gore Flesh Aged " + step, mainTexture = tex };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            float gloss = Mathf.Lerp(.78f, .25f, t);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", gloss);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            return agedFlesh[step] = m;
        }

        public static Material Flesh
        {
            get
            {
                if (flesh) return flesh;
                var shader = GoreHost.LitShader?.Invoke();
                flesh = new Material(shader) { name = "GPhys Gore Flesh" };
                flesh.mainTexture = FleshTexture;
                if (flesh.HasProperty("_BaseMap")) flesh.SetTexture("_BaseMap", FleshTexture);
                if (flesh.HasProperty("_BaseColor")) flesh.SetColor("_BaseColor", Color.white);
                if (flesh.HasProperty("_Color")) flesh.SetColor("_Color", Color.white);
                if (flesh.HasProperty("_Smoothness")) flesh.SetFloat("_Smoothness", .78f);
                if (flesh.HasProperty("_Glossiness")) flesh.SetFloat("_Glossiness", .78f);
                if (flesh.HasProperty("_Metallic")) flesh.SetFloat("_Metallic", 0f);
                if (flesh.HasProperty("_Cull")) flesh.SetFloat("_Cull", 0f);
                return flesh;
            }
        }

        public static Material ChunkFlesh
        {
            get
            {
                if (chunkFlesh) return chunkFlesh;
                chunkFlesh = new Material(Flesh) { name = "GPhys Gore Chunk" };
                SetColor(chunkFlesh, new Color(.62f, .3f, .3f));
                if (chunkFlesh.HasProperty("_Smoothness")) chunkFlesh.SetFloat("_Smoothness", .6f);
                if (chunkFlesh.HasProperty("_Glossiness")) chunkFlesh.SetFloat("_Glossiness", .6f);
                return chunkFlesh;
            }
        }

        public static Material BloodSplat(int variant = -1)
        {
            if (variant < 0) variant = Random.Range(0, Mathf.Max(1, GoreHost.BloodVariants));
            var material = GoreHost.BloodMaterial?.Invoke(variant);
            return material ? material : null;
        }

        public static Material Blood
        {
            get
            {
                if (blood) return blood;
                blood = new Material(GoreHost.ParticleShader?.Invoke()) { name = "GPhys Gore Blood" };
                blood.mainTexture = Texture2D.whiteTexture;
                if (blood.HasProperty("_BaseMap")) blood.SetTexture("_BaseMap", Texture2D.whiteTexture);
                SetColor(blood, Color.white);
                blood.renderQueue = 2450;
                return blood;
            }
        }

        // Blends to nothing, so tints copied from the body's property blocks can't make it visible.
        public static Material Transparent
        {
            get
            {
                if (transparent) return transparent;
                transparent = new Material(GoreHost.ParticleShader?.Invoke()) { name = "GPhys Gore Transparent" };
                SetColor(transparent, Color.clear);
                transparent.SetFloat("_Surface", 1f);
                transparent.SetFloat("_ZWrite", 0f);
                transparent.SetFloat("_SrcBlend", (float)BlendMode.Zero);
                transparent.SetFloat("_DstBlend", (float)BlendMode.One);
                transparent.SetFloat("_SrcBlendAlpha", (float)BlendMode.Zero);
                transparent.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
                transparent.SetOverrideTag("RenderType", "Transparent");
                transparent.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                transparent.SetShaderPassEnabled("DepthOnly", false);
                transparent.renderQueue = (int)RenderQueue.Transparent;
                return transparent;
            }
        }

        public static Mesh Droplet
        {
            get
            {
                if (droplet) return droplet;
                const int sides = 6;
                var profile = new[] { new Vector2(.55f, 0f), new Vector2(.42f, .32f), new Vector2(.16f, .5f), new Vector2(-.18f, .4f), new Vector2(-.6f, .14f), new Vector2(-1.1f, 0f) };
                var verts = new List<Vector3>(); var tris = new List<int>();
                for (int ring = 0; ring + 1 < profile.Length; ring++)
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                    Vector3 P(Vector2 pr, float a) => new(Mathf.Cos(a) * pr.y, Mathf.Sin(a) * pr.y, pr.x);
                    Vector3 p00 = P(profile[ring], a0), p01 = P(profile[ring], a1), p10 = P(profile[ring + 1], a0), p11 = P(profile[ring + 1], a1);
                    if (profile[ring].y > 0f) { int b = verts.Count; verts.Add(p00); verts.Add(p10); verts.Add(p01); tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); }
                    if (profile[ring + 1].y > 0f) { int b = verts.Count; verts.Add(p01); verts.Add(p10); verts.Add(p11); tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); }
                }
                droplet = new Mesh { name = "GPhys Gore Droplet" };
                droplet.SetVertices(verts); droplet.SetTriangles(tris, 0);
                droplet.RecalculateNormals(); droplet.RecalculateBounds();
                return droplet;
            }
        }

        public static Material Muscle
        {
            get
            {
                if (muscle) return muscle;
                const int w = 32, h = 8;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                    { name = "GPhys Gore Muscle", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
                var px = new Color32[w * h];
                var rng = new System.Random(4242);
                var rows = new Color32[h];
                for (int y = 0; y < h; y++)
                {
                    double r = rng.NextDouble();
                    rows[y] = r < .12 ? new Color32(205, 150, 140, 255) : r < .45 ? new Color32(168, 34, 40, 255) : new Color32(122, 12, 20, 255);
                }
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = rows[y];
                    double n = rng.NextDouble();
                    if (n < .08) c = new Color32(64, 4, 10, 255);
                    else if (n < .2) c = Color32.Lerp(c, new Color32(190, 52, 56, 255), .5f);
                    if ((x + y * 7) % 11 == 0) c = Color32.Lerp(c, new Color32(80, 6, 12, 255), .6f);
                    px[y * w + x] = c;
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                muscle = new Material(GoreHost.ParticleShader?.Invoke()) { name = "GPhys Gore Muscle", mainTexture = tex };
                if (muscle.HasProperty("_BaseMap")) muscle.SetTexture("_BaseMap", tex);
                SetColor(muscle, Color.white);
                return muscle;
            }
        }

        private static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        public static PhysicsMaterial BodyFriction => bodyFriction ? bodyFriction : bodyFriction = new PhysicsMaterial("GPhys Gore Body")
        {
            dynamicFriction = .75f, staticFriction = .9f, bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Maximum, bounceCombine = PhysicsMaterialCombine.Minimum
        };

        public static Mesh RandomChunk()
        {
            if (chunks == null)
            {
                chunks = new Mesh[5];
                for (int i = 0; i < chunks.Length; i++) chunks[i] = BuildChunk(i);
            }
            return chunks[Random.Range(0, chunks.Length)];
        }

        private static Mesh BuildChunk(int seed)
        {
            var rng = new System.Random(seed * 31 + 5);
            var dirs = new List<Vector3> { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            int[] faces = { 0, 4, 3, 0, 3, 5, 0, 5, 2, 0, 2, 4, 1, 3, 4, 1, 5, 3, 1, 2, 5, 1, 4, 2 };
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            var cache = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (cache.TryGetValue(k, out int m)) return m;
                dirs.Add((dirs[a] + dirs[b]).normalized);
                return cache[k] = dirs.Count - 1;
            }
            var fine = new List<int>();
            for (int f = 0; f < faces.Length; f += 3)
            {
                int a = faces[f], b = faces[f + 1], c = faces[f + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                fine.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
            }
            var radius = new float[dirs.Count];
            var scale = new Vector3(1f + (float)rng.NextDouble() * .8f, .6f + (float)rng.NextDouble() * .4f, .8f + (float)rng.NextDouble() * .5f);
            for (int i = 0; i < radius.Length; i++) radius[i] = .7f + (float)rng.NextDouble() * .5f;
            for (int t = 0; t < fine.Count; t += 3)
            {
                float r = .16f + (float)rng.NextDouble() * .27f, a = (float)(rng.NextDouble() * Math.PI * 2);
                var uv = new Vector2(.5f + Mathf.Cos(a) * r, .5f + Mathf.Sin(a) * r);
                for (int k = 0; k < 3; k++)
                {
                    int id = fine[t + k];
                    verts.Add(Vector3.Scale(dirs[id] * radius[id], scale) * .5f);
                    uvs.Add(uv);
                    tris.Add(verts.Count - 1);
                }
            }
            var mesh = new Mesh { name = "GPhys Gore Chunk" };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        internal static void DestroyLater(Object o, float t)
        {
            if (o) Object.Destroy(o, t);
        }
    }

    public static class GoreAudio
    {
        private static Dictionary<string, List<string>> groups;
        private static readonly Dictionary<string, AudioClip> clips = new();
        private static readonly Dictionary<string, string> lastPicked = new();

        private static void Index()
        {
            if (groups is { Count: > 0 }) return;
            groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in GoreHost.ClipNames?.Invoke() ?? Array.Empty<string>())
            {
                string group = name;
                int us = name.LastIndexOf('_');
                if (us > 0 && int.TryParse(name.Substring(us + 1), out _)) group = name.Substring(0, us);
                if (!groups.TryGetValue(group, out var list)) groups[group] = list = new List<string>();
                list.Add(name);
            }
        }

        public static AudioClip Clip(string group)
        {
            Index();
            if (!groups.TryGetValue(group, out var names) || names.Count == 0) return Load(group);
            string pick = names[Random.Range(0, names.Count)];
            if (names.Count > 1 && lastPicked.TryGetValue(group, out var last) && last == pick)
                pick = names[(names.IndexOf(pick) + 1 + Random.Range(0, names.Count - 1)) % names.Count];
            lastPicked[group] = pick;
            return Load(pick);
        }

        private static AudioClip Load(string name)
        {
            if (clips.TryGetValue(name, out var clip) && clip) return clip;
            clip = null;
            try { clip = GoreHost.LoadClip?.Invoke(name); }
            catch (Exception ex) { GoreHost.Log?.Invoke($"Could not load gore sound {name}: {ex.Message}"); }
            if (clip) clips[name] = clip;
            return clip;
        }

        public static AudioSource Play(string group, Vector3 position, float volume = 1f, float minDistance = 2f,
            float maxDistance = 50f, float delay = 0f, Transform follow = null, float pitchJitter = .06f)
        {
            var clip = Clip(group);
            if (clip == null) return null;
            var go = new GameObject("Gore sound " + group);
            if (follow) { go.transform.SetParent(follow, false); go.transform.position = position; }
            else go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = Mathf.Clamp01(volume * (GoreHost.Volume?.Invoke() ?? 1f));
            src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            src.priority = 40;
            if (delay > 0f) src.PlayDelayed(delay); else src.Play();
            Object.Destroy(go, delay + clip.length / Mathf.Max(.5f, src.pitch) + .2f);
            return src;
        }
    }

    public static class GoreFX
    {
        private const float DecalRefill = 60f, DecalBurst = 220f;
        private static float decalTokens = DecalBurst;
        internal static int ActiveStrands, ActiveSpurts, ActiveChunks, ActiveOozes;
        public const float BleedSeconds = 300f, GreySeconds = 60f;
        public const int MaxOozes = 24;
        private static readonly RaycastHit[] Hits = new RaycastHit[8];
        private static readonly Queue<(Collider Receiver, Vector3 Point, Vector3 Normal, float Size,
            bool Alien, float ImpactSpeed, bool Heavy)> contacts = new(48);

        internal static void QueueContact(Collider receiver, Vector3 point, Vector3 normal, float size,
            bool alien = false, float impactSpeed = 0f, bool heavy = false)
        {
            if (!receiver || contacts.Count >= 48) return;
            contacts.Enqueue((receiver, receiver.transform.InverseTransformPoint(point),
                receiver.transform.InverseTransformDirection(normal), size, alien, impactSpeed, heavy));
            GoreRunner.Ensure();
        }

        internal static void FlushContacts()
        {
            for (int i = 0; i < 2 && contacts.Count > 0; i++)
            {
                var contact = contacts.Dequeue();
                if (!contact.Receiver || !contact.Receiver.gameObject.activeInHierarchy) continue;
                var surface = contact.Receiver.transform;
                var point = surface.TransformPoint(contact.Point);
                var normal = surface.TransformDirection(contact.Normal);
                if (contact.ImpactSpeed > 0f) PlayImpact(point, normal, contact.ImpactSpeed, contact.Heavy);
                if (GoreHost.ProjectContactDecal == null)
                {
                    Decal(contact.Receiver, point, normal, contact.Size);
                    continue;
                }
                if (decalTokens < 1f) continue;
                decalTokens -= 1f;
                float size = contact.Size * (GoreHost.DecalScale?.Invoke() ?? 1f);
                Color32 tint = contact.Alien ? new Color32(180, 175, 50, 255) : GoreAssets.RandomBlood(.45f);
                GoreHost.ProjectContactDecal(contact.Receiver, point, normal, size, tint, contact.Alien);
            }
        }

        internal static void RefillBudget(float dt) => decalTokens = Mathf.Min(DecalBurst, decalTokens + DecalRefill * dt);

        public static bool Decal(Collider receiver, Vector3 point, Vector3 normal, float size, float brightness = .45f)
        {
            GoreRunner.Ensure();
            if (decalTokens < 1f || GoreHost.ProjectDecal == null) return false;
            decalTokens -= 1f;
            size *= GoreHost.DecalScale?.Invoke() ?? 1f;
            return GoreHost.ProjectDecal(receiver, point, normal, size, GoreAssets.RandomBlood(brightness)) != null;
        }

        public static bool DecalRay(Vector3 origin, Vector3 direction, float range, float size, Transform ignore = null)
        {
            int n = Physics.RaycastNonAlloc(origin, direction, Hits, range, GoreHost.SurfaceMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; int pick = -1;
            for (int i = 0; i < n; i++)
            {
                if (ignore && Hits[i].collider.transform.IsChildOf(ignore)) continue;
                if (Hits[i].collider.attachedRigidbody && Hits[i].collider.attachedRigidbody.GetComponent<GibPiecePart>()) continue;
                if (Hits[i].distance < best) { best = Hits[i].distance; pick = i; }
            }
            if (pick < 0) return false;
            var hit = Hits[pick];
            return Decal(hit.collider, hit.point, hit.normal, size * (1f + hit.distance * .12f));
        }

        public static void Burst(Vector3 point, Vector3 direction, float intensity, Transform ignore = null)
        {
            direction = direction.sqrMagnitude > .001f ? direction.normalized : Vector3.up;
            int rays = Mathf.RoundToInt(26 * intensity);
            for (int i = 0; i < rays; i++)
            {
                var dir = (direction * Random.Range(.2f, 1.4f) + Random.onUnitSphere).normalized;
                if (i % 4 == 0) dir = (Vector3.down * 2f + Random.insideUnitSphere).normalized;
                DecalRay(point, dir, 5f, Random.Range(.25f, 1.1f) * Mathf.Lerp(.8f, 1.3f, intensity - .5f), ignore);
            }
            DecalRay(point, Vector3.down, 4f, 1.3f * intensity, ignore);
            Droplets(point, direction, Mathf.RoundToInt(140 * intensity), 2.5f, 6.5f * intensity);
            Chunks(point, direction, Mathf.RoundToInt(5 * intensity), 3.5f * intensity);
        }

        public static void Droplets(Vector3 point, Vector3 direction, int count, float minSpeed, float maxSpeed)
        {
            if (count <= 0) return;
            var go = new GameObject("Gore droplets");
            go.transform.SetPositionAndRotation(point, Quaternion.LookRotation(direction.sqrMagnitude > .001f ? direction : Vector3.up));
            var ps = CreateBloodSystem(go, 600);
            var main = ps.main;
            main.loop = false;
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            SetDropletSize(ps, .007f, .022f);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 55f;
            shape.radius = .04f;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            ps.Play();
            ps.Emit(count);
            Object.Destroy(go, 4f);
        }

        internal static void SetDropletSize(ParticleSystem ps, float min, float max)
        {
            float scale = ps.GetComponent<ParticleSystemRenderer>().renderMode == ParticleSystemRenderMode.Mesh ? 1f : 1.7f;
            var main = ps.main;
            main.startSize = new ParticleSystem.MinMaxCurve(min * scale, max * scale);
        }

        internal static ParticleSystem CreateBloodSystem(GameObject go, int max)
        {
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.gravityModifier = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startColor = new ParticleSystem.MinMaxGradient(GoreAssets.BloodDark, GoreAssets.BloodBright);
            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            collision.collidesWith = GoreHost.SurfaceMask;
            collision.dampen = .8f;
            collision.bounce = .05f;
            collision.lifetimeLoss = 1f;
            collision.sendCollisionMessages = true;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (GoreAssets.BloodSplat() is Material splat)
            {
                renderer.sharedMaterial = splat;
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = .006f;
                renderer.lengthScale = 1.3f;
            }
            else
            {
                renderer.sharedMaterial = GoreAssets.Blood;
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = GoreAssets.Droplet;
                renderer.alignment = ParticleSystemRenderSpace.Velocity;
            }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<GoreDropletSplats>();
            return ps;
        }

        public static void Chunks(Vector3 point, Vector3 direction, int count, float speed)
        {
            for (int i = 0; i < count && ActiveChunks < 70; i++)
            {
                var go = new GameObject("Gore chunk") { layer = GoreHost.PieceLayer };
                go.transform.SetPositionAndRotation(point + Random.insideUnitSphere * .05f, Random.rotation);
                go.transform.localScale = Vector3.one * Random.Range(.035f, .085f);
                go.AddComponent<MeshFilter>().sharedMesh = GoreAssets.RandomChunk();
                go.AddComponent<MeshRenderer>().sharedMaterial = GoreAssets.ChunkFlesh;
                var col = go.AddComponent<SphereCollider>();
                col.radius = .4f;
                col.includeLayers = Physics.AllLayers;
                col.excludeLayers = 0;
                col.sharedMaterial = GoreAssets.BodyFriction;
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = .12f;
                rb.linearVelocity = (direction + Random.onUnitSphere * .9f).normalized * speed * Random.Range(.5f, 1.2f);
                rb.angularVelocity = Random.onUnitSphere * 20f;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                go.AddComponent<GoreChunk>();
                Object.Destroy(go, Random.Range(25f, 40f));
            }
        }

        public static void Impact(Collider other, Vector3 point, Vector3 normal, float speed, bool heavy, float sizeScale = 1f)
        {
            float size = (.18f + speed * .06f) * sizeScale;
            if (other) QueueContact(other, point, normal, size, impactSpeed: speed, heavy: heavy);
            else
            {
                PlayImpact(point, normal, speed, heavy);
                Decal(null, point, normal, size);
            }
        }

        private static void PlayImpact(Vector3 point, Vector3 normal, float speed, bool heavy)
        {
            float loud = Mathf.Clamp01((speed - 1f) / 7f);
            if (heavy && speed > 2.6f) GoreAudio.Play("gore_thud", point, .45f + loud * .55f, 1.5f, 30f);
            GoreAudio.Play("gore_splat", point, .3f + loud * .7f, 1.2f, 30f);
            if (heavy && speed > 4f)
                Droplets(point + normal * .03f, normal, 8, 1f, 2f + speed * .35f);
        }

        public static void TearSequence(GibCut cut, Vector3 point, Vector3 direction, Transform keptFollow, Transform detachedFollow, Transform ignore)
        {
            switch (cut)
            {
                case GibCut.Waist:
                    GoreAudio.Play("gore_squelch", point, .9f, 2.5f, 40f, 0f, keptFollow);
                    GoreAudio.Play("gore_rip_half", point, 1f, 4f, 70f);
                    GoreAudio.Play("gore_bone_snap", point, 1f, 3f, 50f, .05f);
                    GoreAudio.Play("gore_splat", point, 1f, 3f, 50f, .12f);
                    GoreAudio.Play("gore_splat", point, .9f, 3f, 50f, .3f);
                    GoreAudio.Play("gore_gurgle", point, .85f, 2f, 30f, .7f, detachedFollow);
                    Burst(point, direction, 1.6f, ignore);
                    Burst(point, -direction, 1.1f, ignore);
                    break;
                case GibCut.Head:
                    GoreAudio.Play("gore_squelch", point, .8f, 2f, 35f, 0f, keptFollow);
                    GoreAudio.Play("gore_head_rip", point, 1f, 3.5f, 60f);
                    GoreAudio.Play("gore_neck_snap", point, 1f, 3f, 45f, .03f);
                    GoreAudio.Play("gore_splat", point, .9f, 2.5f, 45f, .14f);
                    GoreAudio.Play("gore_gurgle", point, .9f, 2f, 30f, .45f, keptFollow);
                    Burst(point, direction, 1.25f, ignore);
                    break;
                default:
                    bool upper = cut is GibCut.ArmL or GibCut.ArmR;
                    GoreAudio.Play("gore_squelch", point, .75f, 2f, 35f, 0f, keptFollow);
                    GoreAudio.Play("gore_limb_rip", point, 1f, 3f, 55f);
                    GoreAudio.Play("gore_bone_snap", point, .95f, 2.5f, 40f, .06f);
                    GoreAudio.Play("gore_splat", point, .85f, 2.5f, 40f, .15f);
                    Burst(point, direction, upper ? 1f : .8f, ignore);
                    break;
            }
        }

        public static void Strands(GoreCutResult cut, int count, Transform keptAnchor, Transform detachedAnchor,
            System.Func<Vector3, Vector3> keptWorld, System.Func<Vector3, Vector3> detachedWorld, float breakScale)
        {
            if (!keptAnchor || !detachedAnchor) return;
            GoreCapLoop main = null;
            foreach (var loop in cut.Loops) if (main == null || loop.Rim.Count > main.Rim.Count) main = loop;
            var kept = new Vector3[2];
            var detached = new Vector3[2];
            if (main != null && main.Rim.Count >= 2)
            {
                int first = Random.Range(0, main.Rim.Count), second = (first + main.Rim.Count / 2) % main.Rim.Count;
                int[] picks = { first, second };
                for (int i = 0; i < 2; i++)
                {
                    kept[i] = Vector3.Lerp(keptWorld(main.Rim[picks[i]]), keptAnchor.position, .35f);
                    detached[i] = Vector3.Lerp(detachedWorld(main.Rim[picks[i]]), detachedAnchor.position, .35f);
                }
            }
            else
            {
                kept[0] = kept[1] = keptAnchor.position;
                detached[0] = detached[1] = detachedAnchor.position;
            }
            GoreTendon.Create(keptAnchor, kept, detachedAnchor, detached, breakScale);
        }
    }

    internal sealed class GoreDropletSplats : MonoBehaviour
    {
        private ParticleSystem ps;
        private readonly List<ParticleCollisionEvent> events = new();
        private float next;
        internal float Chance = .55f, Interval = .035f;

        private void Awake() => ps = GetComponent<ParticleSystem>();

        private void OnParticleCollision(GameObject other)
        {
            if (!ps || Time.time < next) return;
            int n = ps.GetCollisionEvents(other, events);
            var col = other.GetComponent<Collider>();
            for (int i = 0; i < n && i < 3; i++)
            {
                if (Random.value > Chance) continue;
                var e = events[i];
                GoreFX.QueueContact(col, e.intersection, e.normal, Random.Range(.07f, .2f) * (1f + e.velocity.magnitude * .05f));
                next = Time.time + Interval;
            }
        }
    }

    internal sealed class GoreChunk : MonoBehaviour
    {
        private float next;
        private void OnEnable() => GoreFX.ActiveChunks++;
        private void OnDisable() => GoreFX.ActiveChunks--;

        private void OnCollisionEnter(Collision c)
        {
            float speed = c.relativeVelocity.magnitude;
            if (speed < 1.5f || Time.time < next || c.contactCount == 0) return;
            next = Time.time + .2f;
            var contact = c.GetContact(0);
            GoreAudio.Play("gore_splat", contact.point, Mathf.Clamp01(speed / 9f) * .6f, 1f, 22f, 0f, null, .15f);
            GoreFX.QueueContact(c.collider, contact.point, contact.normal, .1f + speed * .03f);
        }
    }

    public sealed class GoreSpurt : MonoBehaviour
    {
        private ParticleSystem ps;
        private float age, duration, strength, heartRate, nextBeatSound;
        private int beat = -1;
        private bool oozing, countedSpurt, countedOoze;

        public static GoreSpurt Attach(Transform anchor, float duration, float strength)
        {
            if (!anchor || GoreFX.ActiveSpurts >= 28) return null;
            var go = new GameObject("Gore spurt");
            go.transform.SetParent(anchor, false);
            var s = go.AddComponent<GoreSpurt>();
            s.duration = duration;
            s.strength = strength;
            s.heartRate = Random.Range(1.6f, 2.1f);
            s.ps = GoreFX.CreateBloodSystem(go, 900);
            var main = s.ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(.4f, 1f);
            GoreFX.SetDropletSize(s.ps, .009f, .024f);
            var shape = s.ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = .012f;
            s.ps.Play();
            return s;
        }

        private void OnEnable()
        {
            if (oozing) { GoreFX.ActiveOozes++; countedOoze = true; }
            else { GoreFX.ActiveSpurts++; countedSpurt = true; }
        }

        private void OnDisable()
        {
            if (countedSpurt) GoreFX.ActiveSpurts--;
            if (countedOoze) GoreFX.ActiveOozes--;
            countedSpurt = countedOoze = false;
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (age > duration)
            {
                Ooze();
                return;
            }
            float life = Mathf.Clamp01(1f - age / duration);
            float rate = heartRate * Mathf.Lerp(.55f, 1f, life);
            float phase = age * rate;
            float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(phase * Mathf.PI * 2f)), 3f);
            var main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(.25f + 3.4f * pulse * strength * life, .5f + 4.6f * pulse * strength * life);
            var emission = ps.emission;
            emission.rateOverTime = 7f + 260f * pulse * life * strength;
            int thisBeat = Mathf.FloorToInt(phase);
            if (thisBeat != beat)
            {
                beat = thisBeat;
                if (life > .15f && Time.time >= nextBeatSound)
                {
                    nextBeatSound = Time.time + Random.Range(.9f, 2.2f);
                    GoreAudio.Play("gore_spurt", transform.position, .3f + .4f * life * strength, 1f, 18f, .05f, transform);
                }
            }
        }

        private void Ooze()
        {
            var emission = ps.emission;
            if (!oozing)
            {
                oozing = true;
                if (countedSpurt) { GoreFX.ActiveSpurts--; countedSpurt = false; }
                if (GoreFX.ActiveOozes >= GoreFX.MaxOozes) { age = GoreFX.BleedSeconds; }
                else { GoreFX.ActiveOozes++; countedOoze = true; }
                var main = ps.main;
                main.startSpeed = new ParticleSystem.MinMaxCurve(.03f, .22f);
                var shape = ps.shape;
                shape.angle = 25f;
                if (TryGetComponent<GoreDropletSplats>(out var splats)) { splats.Chance = .25f; splats.Interval = 1.2f; }
            }
            if (age >= GoreFX.BleedSeconds)
            {
                emission.rateOverTime = 0f;
                if (age > GoreFX.BleedSeconds + 2.5f) Destroy(gameObject);
                return;
            }
            float t = Mathf.Clamp01((age - duration) / Mathf.Max(1f, GoreFX.BleedSeconds - duration));
            float pulse = .6f + .4f * Mathf.Max(0f, Mathf.Sin(age * heartRate * .6f * Mathf.PI * 2f));
            emission.rateOverTime = Mathf.Lerp(5f, .5f, Mathf.Sqrt(t)) * pulse * Mathf.Clamp(strength, .5f, 1.2f);
        }
    }

    public sealed class GoreMeshData
    {
        public readonly List<Vector3> Positions = new();
        public readonly List<Vector3> Normals = new();
        public readonly List<Vector4> Tangents = new();
        public readonly List<Color32> Colors = new();
        public readonly List<Vector2> Uv0 = new();
        public readonly List<Vector2> Uv1 = new();
        public readonly List<BoneWeight> Weights = new();
        public List<int>[] Submeshes;
        public readonly List<int> Flesh = new();
        public Matrix4x4[] Bindposes;
        public GibPart[] BoneParts;
        public uint Parts;
        public bool HasTangents, HasColors, HasUv1;
        public float Unit = 1f;

        public int VertexCount => Positions.Count;

        public bool HasSplitParts =>
            GibParts.Has(Parts, GibPart.Head) &&
            (GibParts.Has(Parts, GibPart.UpperArmL) || GibParts.Has(Parts, GibPart.ForearmL) || GibParts.Has(Parts, GibPart.HandL)) &&
            (GibParts.Has(Parts, GibPart.UpperArmR) || GibParts.Has(Parts, GibPart.ForearmR) || GibParts.Has(Parts, GibPart.HandR));

        public static GoreMeshData FromMesh(Mesh mesh, Transform[] bones)
        {
            if (mesh == null || !mesh.isReadable) return null;
            var d = new GoreMeshData();
            mesh.GetVertices(d.Positions);
            mesh.GetNormals(d.Normals);
            mesh.GetTangents(d.Tangents);
            mesh.GetColors(d.Colors);
            mesh.GetUVs(0, d.Uv0);
            mesh.GetUVs(1, d.Uv1);
            d.Weights.AddRange(mesh.boneWeights);
            int n = d.Positions.Count;
            if (n == 0 || d.Weights.Count != n) return null;
            if (d.Normals.Count != n) { mesh.RecalculateNormals(); d.Normals.Clear(); mesh.GetNormals(d.Normals); }
            if (d.Uv0.Count != n) { d.Uv0.Clear(); for (int i = 0; i < n; i++) d.Uv0.Add(Vector2.zero); }
            d.HasTangents = d.Tangents.Count == n;
            d.HasColors = d.Colors.Count == n;
            d.HasUv1 = d.Uv1.Count == n;
            if (!d.HasTangents) d.Tangents.Clear();
            if (!d.HasColors) d.Colors.Clear();
            if (!d.HasUv1) d.Uv1.Clear();
            d.Submeshes = new List<int>[mesh.subMeshCount];
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                d.Submeshes[s] = new List<int>();
                if (mesh.GetTopology(s) == MeshTopology.Triangles) mesh.GetTriangles(d.Submeshes[s], s);
            }
            d.Bindposes = mesh.bindposes;
            d.BoneParts = new GibPart[d.Bindposes.Length];
            for (int i = 0; i < d.BoneParts.Length; i++)
                d.BoneParts[i] = GibParts.Classify(bones != null && i < bones.Length && bones[i] ? bones[i].name : null);
            d.Unit = Mathf.Max(.01f, mesh.bounds.size.magnitude);
            d.RecomputeParts();
            return d;
        }

        public GoreMeshData CloneEmpty()
        {
            var d = new GoreMeshData
            {
                Bindposes = (Matrix4x4[])Bindposes.Clone(), BoneParts = (GibPart[])BoneParts.Clone(),
                HasTangents = HasTangents, HasColors = HasColors, HasUv1 = HasUv1, Unit = Unit,
                Submeshes = new List<int>[Submeshes.Length]
            };
            for (int s = 0; s < Submeshes.Length; s++) d.Submeshes[s] = new List<int>();
            return d;
        }

        public GoreMeshData Clone()
        {
            var d = CloneEmpty();
            d.Positions.AddRange(Positions); d.Normals.AddRange(Normals); d.Tangents.AddRange(Tangents);
            d.Colors.AddRange(Colors); d.Uv0.AddRange(Uv0); d.Uv1.AddRange(Uv1); d.Weights.AddRange(Weights);
            for (int s = 0; s < Submeshes.Length; s++) d.Submeshes[s].AddRange(Submeshes[s]);
            d.Flesh.AddRange(Flesh);
            d.Parts = Parts;
            return d;
        }

        public void RecomputeParts()
        {
            var used = new bool[VertexCount];
            foreach (var sub in Submeshes) foreach (int i in sub) used[i] = true;
            foreach (int i in Flesh) used[i] = true;
            Parts = 0;
            for (int i = 0; i < used.Length; i++)
            {
                if (!used[i]) continue;
                var w = Weights[i];
                if (w.weight0 > .2f) Parts |= GibParts.Bit(BoneParts[w.boneIndex0]);
                if (w.weight1 > .2f) Parts |= GibParts.Bit(BoneParts[w.boneIndex1]);
                if (w.weight2 > .2f) Parts |= GibParts.Bit(BoneParts[w.boneIndex2]);
                if (w.weight3 > .2f) Parts |= GibParts.Bit(BoneParts[w.boneIndex3]);
            }
        }

        public int AddVertexFrom(GoreMeshData src, int i)
        {
            Positions.Add(src.Positions[i]); Normals.Add(src.Normals[i]); Uv0.Add(src.Uv0[i]); Weights.Add(src.Weights[i]);
            if (HasTangents) Tangents.Add(src.Tangents[i]);
            if (HasColors) Colors.Add(src.Colors[i]);
            if (HasUv1) Uv1.Add(src.Uv1[i]);
            return Positions.Count - 1;
        }

        public int AddVertex(Vector3 p, Vector3 n, Vector2 uv, BoneWeight w)
        {
            Positions.Add(p); Normals.Add(n); Uv0.Add(uv); Weights.Add(w);
            if (HasTangents) Tangents.Add(new Vector4(1, 0, 0, 1));
            if (HasColors) Colors.Add(new Color32(255, 255, 255, 255));
            if (HasUv1) Uv1.Add(Vector2.zero);
            return Positions.Count - 1;
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (VertexCount > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(Positions);
            m.SetNormals(Normals);
            if (HasTangents) m.SetTangents(Tangents);
            if (HasColors) m.SetColors(Colors);
            m.SetUVs(0, Uv0);
            if (HasUv1) m.SetUVs(1, Uv1);
            m.subMeshCount = Submeshes.Length + 1;
            for (int s = 0; s < Submeshes.Length; s++) m.SetTriangles(Submeshes[s], s, false);
            m.SetTriangles(Flesh, Submeshes.Length, false);
            m.boneWeights = Weights.ToArray();
            m.bindposes = Bindposes;
            m.RecalculateBounds();
            return m;
        }

        public void Skin(Transform[] bones, Matrix4x4 fallback, Vector3[] positions, Vector3[] normals, Vector4[] tangents)
        {
            var mats = new Matrix4x4[Bindposes.Length];
            for (int i = 0; i < mats.Length; i++)
                mats[i] = i < bones.Length && bones[i] ? bones[i].localToWorldMatrix * Bindposes[i] : fallback;
            for (int v = 0; v < VertexCount; v++)
            {
                var m = Blend(mats, Weights[v]);
                positions[v] = m.MultiplyPoint3x4(Positions[v]);
                if (normals != null) normals[v] = m.MultiplyVector(Normals[v]).normalized;
                if (tangents != null && HasTangents)
                {
                    var t = Tangents[v];
                    var tv = m.MultiplyVector(new Vector3(t.x, t.y, t.z)).normalized;
                    tangents[v] = new Vector4(tv.x, tv.y, tv.z, t.w);
                }
            }
        }

        internal static Matrix4x4 Blend(Matrix4x4[] mats, BoneWeight w)
        {
            var r = new Matrix4x4();
            Accumulate(ref r, mats[w.boneIndex0], w.weight0);
            if (w.weight1 > 0) Accumulate(ref r, mats[w.boneIndex1], w.weight1);
            if (w.weight2 > 0) Accumulate(ref r, mats[w.boneIndex2], w.weight2);
            if (w.weight3 > 0) Accumulate(ref r, mats[w.boneIndex3], w.weight3);
            float sum = w.weight0 + w.weight1 + w.weight2 + w.weight3;
            if (sum < .0001f) return mats[w.boneIndex0];
            return r;
        }

        private static void Accumulate(ref Matrix4x4 r, Matrix4x4 m, float w)
        {
            for (int i = 0; i < 16; i++) r[i] += m[i] * w;
        }
    }

    public sealed class GoreCapLoop
    {
        public Vector3 Center, Normal;
        public float Radius;
        public int KeptBone = -1, DetachedBone = -1;
        public readonly List<Vector3> Rim = new();
        public readonly List<int> KeptRim = new(), DetachedRim = new();
    }

    public sealed class GoreCutResult
    {
        public GoreMeshData Kept, Detached;
        public readonly List<GoreCapLoop> Loops = new();
        public int KeptFallbackBone = -1, DetachedFallbackBone = -1;
    }

    public static class GoreCutter
    {
        private static readonly (float scale, float depth, float uv)[] Rings =
        {
            (1.00f, .00f, .49f),
            (.90f, -.07f, .43f),
            (.62f, -.20f, .33f),
            (.24f, -.12f, .16f),
            (.19f, .30f, .115f),
        };
        private const float CenterDepth = .24f;

        public static GoreCutResult Cut(GoreMeshData src, uint detach, Plane? plane, GibPart planePart, int seed)
        {
            int n = src.VertexCount;
            float unit = src.Unit;
            var s = new float[n];
            for (int i = 0; i < n; i++) s[i] = Field(src, i, detach, plane, planePart, seed, unit);

            uint planeBit = plane.HasValue ? GibParts.Bit(planePart) : 0;
            return CutField(src, s, (src.Parts & ~detach) | planeBit, (detach & src.Parts) | planeBit,
                seed, plane.HasValue && planePart == GibPart.Torso);
        }

        internal static GoreCutResult Slice(GoreMeshData src, Plane plane, Transform[] bones, Matrix4x4 localToWorld, int seed)
        {
            int count = src.VertexCount;
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var tangents = src.HasTangents ? new Vector4[count] : null;
            src.Skin(bones, localToWorld, positions, normals, tangents);
            var distances = new float[count];
            uint kept = 0, detached = 0;
            for (int i = 0; i < count; i++)
            {
                float distance = plane.GetDistanceToPoint(positions[i]);
                distances[i] = distance == 0f ? -1e-6f : distance;
                uint part = GibParts.Bit(src.BoneParts[src.Weights[i].boneIndex0]);
                if (distance > 0f) detached |= part;
                else kept |= part;
            }
            if (kept == 0 || detached == 0) return null;

            var posed = src.Clone();
            var toLocal = localToWorld.inverse;
            for (int i = 0; i < count; i++)
            {
                posed.Positions[i] = toLocal.MultiplyPoint3x4(positions[i]);
                posed.Normals[i] = toLocal.MultiplyVector(normals[i]).normalized;
                if (tangents != null)
                {
                    var tangent = tangents[i];
                    Vector3 dir = toLocal.MultiplyVector(new Vector3(tangent.x, tangent.y, tangent.z)).normalized;
                    posed.Tangents[i] = new Vector4(dir.x, dir.y, dir.z, tangent.w);
                }
            }
            for (int i = 0; i < posed.Bindposes.Length; i++)
                posed.Bindposes[i] = i < bones.Length && bones[i] ? bones[i].worldToLocalMatrix * localToWorld : Matrix4x4.identity;
            return CutField(posed, distances, kept, detached, seed, false, clipFlesh: true);
        }

        private static GoreCutResult CutField(GoreMeshData src, float[] s, uint keptParts, uint detParts, int seed, bool spine,
            bool clipFlesh = false)
        {
            int n = src.VertexCount;
            float unit = src.Unit;
            var weld = new int[n];
            var weldIds = new Dictionary<Vector3Int, int>();
            float q = 20000f / unit;
            for (int i = 0; i < n; i++)
            {
                var p = src.Positions[i];
                var key = new Vector3Int(Mathf.RoundToInt(p.x * q), Mathf.RoundToInt(p.y * q), Mathf.RoundToInt(p.z * q));
                if (!weldIds.TryGetValue(key, out int id)) weldIds[key] = id = weldIds.Count;
                weld[i] = id;
            }

            var work = src.Clone();
            for (int sIdx = 0; sIdx < work.Submeshes.Length; sIdx++) work.Submeshes[sIdx].Clear();
            work.Flesh.Clear();
            int subCount = src.Submeshes.Length;
            var keptTris = new List<int>[subCount + 1];
            var detTris = new List<int>[subCount + 1];
            for (int i = 0; i <= subCount; i++) { keptTris[i] = new List<int>(); detTris[i] = new List<int>(); }

            var edgeVerts = new Dictionary<long, int>();
            var chainKeyOf = new Dictionary<int, long>();
            var gradientOf = new Dictionary<int, Vector3>();
            var segments = new List<(int from, int to)>();

            int Inter(int i, int j)
            {
                long key = i < j ? ((long)i << 32) | (uint)j : ((long)j << 32) | (uint)i;
                if (edgeVerts.TryGetValue(key, out int v)) return v;
                float t = s[i] / (s[i] - s[j]);
                v = LerpVertex(work, src, i, j, t);
                edgeVerts[key] = v;
                int a = weld[i], b = weld[j];
                chainKeyOf[v] = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                var kept = s[i] > 0 ? src.Positions[j] : src.Positions[i];
                var gone = s[i] > 0 ? src.Positions[i] : src.Positions[j];
                gradientOf[v] = gone - kept;
                return v;
            }

            for (int sub = 0; sub < subCount + (clipFlesh ? 1 : 0); sub++)
            {
                var tris = sub == subCount ? src.Flesh : src.Submeshes[sub];
                for (int t = 0; t + 2 < tris.Count; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    bool da = s[a] > 0, db = s[b] > 0, dc = s[c] > 0;
                    if (da == db && db == dc)
                    {
                        var list = da ? detTris[sub] : keptTris[sub];
                        list.Add(a); list.Add(b); list.Add(c);
                        continue;
                    }
                    int l, m, o;
                    if (da != db && da != dc) { l = a; m = b; o = c; }
                    else if (db != da && db != dc) { l = b; m = c; o = a; }
                    else { l = c; m = a; o = b; }
                    bool loneDetached = s[l] > 0;
                    int plm = Inter(l, m), plo = Inter(l, o);
                    var loneList = loneDetached ? detTris[sub] : keptTris[sub];
                    var otherList = loneDetached ? keptTris[sub] : detTris[sub];
                    loneList.Add(l); loneList.Add(plm); loneList.Add(plo);
                    otherList.Add(plm); otherList.Add(m); otherList.Add(o);
                    otherList.Add(plm); otherList.Add(o); otherList.Add(plo);
                    segments.Add(loneDetached ? (plo, plm) : (plm, plo));
                }
            }

            var result = new GoreCutResult();

            var loops = ChainLoops(segments, chainKeyOf);
            var keptFlesh = keptTris[subCount];
            var detFlesh = detTris[subCount];
            var keptDominant = new float[src.Bindposes.Length];
            var detDominant = new float[src.Bindposes.Length];
            var rng = new System.Random(seed);
            foreach (var loop in loops)
            {
                if (loop.Count < 3) continue;
                var cap = new GoreCapLoop();
                Vector3 center = Vector3.zero, grad = Vector3.zero, newell = Vector3.zero;
                foreach (int v in loop) { center += work.Positions[v]; grad += gradientOf[v]; }
                center /= loop.Count;
                for (int i = 0; i < loop.Count; i++)
                {
                    var p0 = work.Positions[loop[i]] - center;
                    var p1 = work.Positions[loop[(i + 1) % loop.Count]] - center;
                    newell += Vector3.Cross(p0, p1);
                }
                var normal = newell.sqrMagnitude > 1e-12f ? newell.normalized : grad.normalized;
                if (Vector3.Dot(normal, grad) < 0) normal = -normal;
                if (normal.sqrMagnitude < .5f) normal = Vector3.up;
                float radius = 0f;
                foreach (int v in loop) radius += Vector3.Distance(work.Positions[v], center);
                radius = Mathf.Max(radius / loop.Count, unit * .004f);
                cap.Center = center; cap.Normal = normal; cap.Radius = radius;
                foreach (int v in loop) cap.Rim.Add(work.Positions[v]);
                cap.KeptBone = Dominant(src, work, loop, keptParts, keptDominant);
                cap.DetachedBone = Dominant(src, work, loop, detParts, detDominant);

                BuildCap(work, loop, cap, normal, cap.KeptBone, keptFlesh, cap.KeptRim, rng, spine);
                BuildCap(work, loop, cap, -normal, cap.DetachedBone, detFlesh, cap.DetachedRim, rng, spine);
                result.Loops.Add(cap);
            }

            result.KeptFallbackBone = ArgMax(keptDominant, src, keptParts);
            result.DetachedFallbackBone = ArgMax(detDominant, src, detParts);
            var oldFlesh = clipFlesh ? null : src.Flesh;
            result.Kept = Compact(work, keptTris, oldFlesh, true, s, keptParts, result.KeptFallbackBone, result.Loops, false);
            result.Detached = Compact(work, detTris, oldFlesh, false, s, detParts, result.DetachedFallbackBone, result.Loops, true);
            return result;
        }

        private static float Field(GoreMeshData d, int i, uint detach, Plane? plane, GibPart planePart, int seed, float unit)
        {
            var w = d.Weights[i];
            var p = d.Positions[i];
            float sum = 0, total = 0;
            void Add(int bone, float weight)
            {
                if (weight <= 0f || bone < 0 || bone >= d.BoneParts.Length) return;
                var part = d.BoneParts[bone];
                float f = GibParts.Has(detach, part) ? 1f : -1f;
                if (plane.HasValue && part == planePart)
                {
                    float rag = planePart == GibPart.Torso ? .09f : .045f;
                    float dist = plane.Value.GetDistanceToPoint(p) + (Noise(p * (9f / unit), seed + 17) - .5f) * unit * rag;
                    f = Mathf.Clamp(dist / (unit * .02f), -1f, 1f);
                }
                sum += weight * f;
                total += weight;
            }
            Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
            if (total <= 0f) return -1f;
            float value = sum / total + (Noise(p * (22f / unit), seed) - .5f) * .32f;
            return Mathf.Abs(value) < 1e-4f ? -1e-4f : value;
        }

        private static int LerpVertex(GoreMeshData work, GoreMeshData src, int i, int j, float t)
        {
            work.Positions.Add(Vector3.Lerp(src.Positions[i], src.Positions[j], t));
            work.Normals.Add(Vector3.Lerp(src.Normals[i], src.Normals[j], t).normalized);
            work.Uv0.Add(Vector2.Lerp(src.Uv0[i], src.Uv0[j], t));
            if (work.HasTangents)
            {
                var a = src.Tangents[i]; var b = src.Tangents[j];
                var v = Vector3.Lerp(a, b, t).normalized;
                work.Tangents.Add(new Vector4(v.x, v.y, v.z, t < .5f ? a.w : b.w));
            }
            if (work.HasColors) work.Colors.Add(Color32.Lerp(src.Colors[i], src.Colors[j], t));
            if (work.HasUv1) work.Uv1.Add(Vector2.Lerp(src.Uv1[i], src.Uv1[j], t));
            work.Weights.Add(MixWeights(src.Weights[i], src.Weights[j], t));
            return work.Positions.Count - 1;
        }

        private static BoneWeight MixWeights(BoneWeight a, BoneWeight b, float t)
        {
            var bones = new int[8];
            var ws = new float[8];
            int count = 0;
            void Put(int bone, float w)
            {
                if (w <= 0f) return;
                for (int k = 0; k < count; k++) if (bones[k] == bone) { ws[k] += w; return; }
                bones[count] = bone; ws[count] = w; count++;
            }
            Put(a.boneIndex0, a.weight0 * (1 - t)); Put(a.boneIndex1, a.weight1 * (1 - t)); Put(a.boneIndex2, a.weight2 * (1 - t)); Put(a.boneIndex3, a.weight3 * (1 - t));
            Put(b.boneIndex0, b.weight0 * t); Put(b.boneIndex1, b.weight1 * t); Put(b.boneIndex2, b.weight2 * t); Put(b.boneIndex3, b.weight3 * t);
            return TopFour(bones, ws, count);
        }

        private static BoneWeight TopFour(int[] bones, float[] ws, int count)
        {
            for (int i = 0; i < count; i++)
                for (int k = i + 1; k < count; k++)
                    if (ws[k] > ws[i]) { (ws[k], ws[i]) = (ws[i], ws[k]); (bones[k], bones[i]) = (bones[i], bones[k]); }
            float sum = 0;
            for (int i = 0; i < Mathf.Min(4, count); i++) sum += ws[i];
            var r = new BoneWeight();
            if (count == 0 || sum <= 0) return r;
            if (count > 0) { r.boneIndex0 = bones[0]; r.weight0 = ws[0] / sum; }
            if (count > 1) { r.boneIndex1 = bones[1]; r.weight1 = ws[1] / sum; }
            if (count > 2) { r.boneIndex2 = bones[2]; r.weight2 = ws[2] / sum; }
            if (count > 3) { r.boneIndex3 = bones[3]; r.weight3 = ws[3] / sum; }
            return r;
        }

        private static List<List<int>> ChainLoops(List<(int from, int to)> segments, Dictionary<int, long> keyOf)
        {
            var byFrom = new Dictionary<long, int>();
            var toKeys = new HashSet<long>();
            for (int i = 0; i < segments.Count; i++)
            {
                long k = keyOf[segments[i].from];
                if (!byFrom.ContainsKey(k)) byFrom[k] = i;
                toKeys.Add(keyOf[segments[i].to]);
            }
            var used = new bool[segments.Count];
            var loops = new List<List<int>>();
            void Follow(int start)
            {
                var loop = new List<int>();
                int cur = start;
                while (cur >= 0 && !used[cur])
                {
                    used[cur] = true;
                    loop.Add(segments[cur].from);
                    cur = byFrom.TryGetValue(keyOf[segments[cur].to], out int next) ? next : -1;
                }
                if (loop.Count > 0) loops.Add(loop);
            }
            for (int i = 0; i < segments.Count; i++)
                if (!used[i] && !toKeys.Contains(keyOf[segments[i].from])) Follow(i);
            for (int i = 0; i < segments.Count; i++)
                if (!used[i]) Follow(i);
            return loops;
        }

        private static int Dominant(GoreMeshData src, GoreMeshData work, List<int> loop, uint parts, float[] totals)
        {
            var local = new float[src.Bindposes.Length];
            foreach (int v in loop)
            {
                var w = work.Weights[v];
                void Add(int b, float x) { if (x > 0 && GibParts.Has(parts, src.BoneParts[b])) { local[b] += x; totals[b] += x; } }
                Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
            }
            return ArgMax(local, src, parts);
        }

        private static int ArgMax(float[] totals, GoreMeshData src, uint parts)
        {
            int best = -1; float bestW = 0;
            for (int i = 0; i < totals.Length; i++) if (totals[i] > bestW) { bestW = totals[i]; best = i; }
            if (best >= 0) return best;
            for (int i = 0; i < src.BoneParts.Length; i++) if (GibParts.Has(parts, src.BoneParts[i])) return i;
            return 0;
        }

        private static void BuildCap(GoreMeshData work, List<int> loop, GoreCapLoop cap, Vector3 outward, int bone,
            List<int> flesh, List<int> rimOut, System.Random rng, bool spine)
        {
            var center = cap.Center;
            float r = cap.Radius;
            var u = Vector3.Cross(outward, Mathf.Abs(outward.y) < .9f ? Vector3.up : Vector3.right).normalized;
            var v = Vector3.Cross(outward, u);
            var solid = new BoneWeight { boneIndex0 = Mathf.Max(0, bone), weight0 = 1f };
            int count = loop.Count;
            bool closed = true;
            int rings = Rings.Length;
            var ids = new int[rings, count];
            var jitter = new float[count];
            for (int i = 0; i < count; i++) jitter[i] = (float)rng.NextDouble();
            for (int k = 0; k < rings; k++)
            {
                var (scale, depth, uvR) = Rings[k];
                if (spine && k >= 3) { scale *= 1.35f; depth *= .6f; }
                for (int i = 0; i < count; i++)
                {
                    var rim = work.Positions[loop[i]];
                    var radial = rim - center;
                    float wobble = k == 2 ? .85f + jitter[i] * .3f : 1f;
                    var p = center + radial * (scale * wobble) + outward * (depth * r);
                    float ang = Mathf.Atan2(Vector3.Dot(radial, v), Vector3.Dot(radial, u));
                    var uv = new Vector2(.5f + Mathf.Cos(ang) * uvR, .5f + Mathf.Sin(ang) * uvR);
                    var nrm = k >= 3 ? (radial.normalized * .8f + outward * .6f).normalized : outward;
                    var weight = k == 0 ? work.Weights[loop[i]] : solid;
                    ids[k, i] = work.AddVertex(p, nrm, uv, weight);
                    if (k == 0) rimOut.Add(ids[k, i]);
                }
            }
            int c = work.AddVertex(center + outward * (CenterDepth * r), outward, new Vector2(.5f, .5f), solid);

            void Tri(int a, int b, int d, Vector3 want)
            {
                var pa = work.Positions[a];
                var face = Vector3.Cross(work.Positions[b] - pa, work.Positions[d] - pa);
                if (Vector3.Dot(face, want) < 0) (b, d) = (d, b);
                flesh.Add(a); flesh.Add(b); flesh.Add(d);
            }

            int segs = closed ? count : count - 1;
            for (int k = 0; k + 1 < rings; k++)
            {
                for (int i = 0; i < segs; i++)
                {
                    int j = (i + 1) % count;
                    var want = outward;
                    if (k == 3)
                    {
                        var mid = (work.Positions[ids[k, i]] + work.Positions[ids[k, j]]) * .5f - center;
                        want = mid - outward * Vector3.Dot(mid, outward);
                    }
                    Tri(ids[k, i], ids[k, j], ids[k + 1, j], want);
                    Tri(ids[k, i], ids[k + 1, j], ids[k + 1, i], want);
                }
            }
            for (int i = 0; i < segs; i++) Tri(ids[rings - 1, i], ids[rings - 1, (i + 1) % count], c, outward);
        }

        private static GoreMeshData Compact(GoreMeshData work, List<int>[] sideTris, List<int> oldFlesh, bool keptSide,
            float[] s, uint allowed, int fallbackBone, List<GoreCapLoop> loops, bool detachedSide)
        {
            int subCount = work.Submeshes.Length;
            var dst = work.CloneEmpty();
            var map = new Dictionary<int, int>();
            int Map(int i)
            {
                if (map.TryGetValue(i, out int j)) return j;
                j = dst.AddVertexFrom(work, i);
                dst.Weights[j] = Restrict(work.Weights[i], work.BoneParts, allowed, fallbackBone);
                map[i] = j;
                return j;
            }
            for (int sub = 0; sub < subCount; sub++)
                foreach (int i in sideTris[sub]) dst.Submeshes[sub].Add(Map(i));
            for (int t = 0; oldFlesh != null && t + 2 < oldFlesh.Count; t += 3)
            {
                int a = oldFlesh[t], b = oldFlesh[t + 1], c = oldFlesh[t + 2];
                float avg = (s[a] + s[b] + s[c]) / 3f;
                if ((avg > 0) == keptSide) continue;
                dst.Flesh.Add(Map(a)); dst.Flesh.Add(Map(b)); dst.Flesh.Add(Map(c));
            }
            foreach (int i in sideTris[subCount]) dst.Flesh.Add(Map(i));
            foreach (var loop in loops)
            {
                var rim = detachedSide ? loop.DetachedRim : loop.KeptRim;
                for (int k = 0; k < rim.Count; k++) rim[k] = map.TryGetValue(rim[k], out int j) ? j : -1;
            }
            dst.RecomputeParts();
            return dst;
        }

        private static BoneWeight Restrict(BoneWeight w, GibPart[] parts, uint allowed, int fallback)
        {
            var bones = new int[4];
            var ws = new float[4];
            int count = 0;
            void Keep(int b, float x) { if (x > 0 && b < parts.Length && GibParts.Has(allowed, parts[b])) { bones[count] = b; ws[count] = x; count++; } }
            Keep(w.boneIndex0, w.weight0); Keep(w.boneIndex1, w.weight1); Keep(w.boneIndex2, w.weight2); Keep(w.boneIndex3, w.weight3);
            if (count == 0) return new BoneWeight { boneIndex0 = Mathf.Max(0, fallback), weight0 = 1f };
            return TopFour(bones, ws, count);
        }

        public static float Noise(Vector3 p, int seed)
        {
            int x0 = Mathf.FloorToInt(p.x), y0 = Mathf.FloorToInt(p.y), z0 = Mathf.FloorToInt(p.z);
            float fx = p.x - x0, fy = p.y - y0, fz = p.z - z0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
            float H(int x, int y, int z)
            {
                unchecked
                {
                    uint h = (uint)(x * 374761393 + y * 668265263 + z * 1442695041 + seed * 1274126177);
                    h = (h ^ (h >> 13)) * 1274126177u;
                    return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
                }
            }
            float L(float a, float b, float t) => a + (b - a) * t;
            return L(L(L(H(x0, y0, z0), H(x0 + 1, y0, z0), fx), L(H(x0, y0 + 1, z0), H(x0 + 1, y0 + 1, z0), fx), fy),
                     L(L(H(x0, y0, z0 + 1), H(x0 + 1, y0, z0 + 1), fx), L(H(x0, y0 + 1, z0 + 1), H(x0 + 1, y0 + 1, z0 + 1), fx), fy), fz);
        }
    }

    public sealed class GoreTendon : MonoBehaviour
    {
        private const float Stiffness = 120f, Damping = 5f, Slack = .04f, SnapSpeed = 6.5f, Grace = .3f, DangleTime = 6f;

        private readonly Rope[] ropes = new Rope[2];
        private readonly float[] widths = new float[2];
        private Transform kept, detached;
        private Vector3 keptLocal, detachedLocal, lastKept, lastDetached, keptVelocity, detachedVelocity;
        private float rest, maxLength, snapSpeed, age, brokenAt = -1f;
        private bool tracked;

        public bool Broken => brokenAt >= 0f;

        public static GoreTendon Create(Transform keptAnchor, Vector3[] keptPoints, Transform detachedAnchor, Vector3[] detachedPoints,
            float breakScale)
        {
            if (!keptAnchor || !detachedAnchor || GoreFX.ActiveStrands >= 24) return null;
            var go = new GameObject("Gore tendon");
            var t = go.AddComponent<GoreTendon>();
            t.kept = keptAnchor;
            t.detached = detachedAnchor;
            t.keptLocal = keptAnchor.InverseTransformPoint((keptPoints[0] + keptPoints[1]) * .5f);
            t.detachedLocal = detachedAnchor.InverseTransformPoint((detachedPoints[0] + detachedPoints[1]) * .5f);
            float length = Vector3.Distance(t.KeptPoint, t.DetachedPoint);
            t.rest = length + Slack;
            t.maxLength = t.rest + Random.Range(.35f, .6f) * Mathf.Max(.3f, breakScale);
            t.snapSpeed = SnapSpeed * Mathf.Max(.3f, breakScale);
            for (int i = 0; i < 2; i++)
            {
                t.ropes[i] = MakeRope(go.transform, keptAnchor, keptPoints[i], detachedAnchor, detachedPoints[i], i == 0 ? .045f : .034f);
                t.widths[i] = t.ropes[i].Width;
            }
            return t;
        }

        private static Rope MakeRope(Transform parent, Transform a, Vector3 worldA, Transform b, Vector3 worldB, float width)
        {
            var go = new GameObject("Muscle rope");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var rope = go.AddComponent<Rope>();
            rope.StartPoint = a;
            rope.StartLocalOffset = a.InverseTransformPoint(worldA);
            rope.EndPoint = b;
            rope.EndLocalOffset = b.InverseTransformPoint(worldB);
            rope.Segments = 10;
            rope.Width = width * Random.Range(.85f, 1.15f);
            rope.TextureScale = 6f;
            rope.GravityScale = .7f;
            rope.Energy = .96f;
            rope.SolverIterations = 6;
            rope.EnableWindForces = false;
            rope.RopeMaterial = GoreAssets.Muscle;
            go.SetActive(true);
            rope.SetupHangDistance(Slack);
            if (go.TryGetComponent<LineRenderer>(out var line))
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return rope;
        }

        private Vector3 KeptPoint => kept.TransformPoint(keptLocal);
        private Vector3 DetachedPoint => detached.TransformPoint(detachedLocal);

        private void OnEnable() => GoreFX.ActiveStrands++;
        private void OnDisable() => GoreFX.ActiveStrands--;

        private void FixedUpdate()
        {
            if (Broken) return;
            if (!kept || !detached) { Snap(); return; }
            float dt = Time.fixedDeltaTime;
            age += dt;
            var a = KeptPoint;
            var b = DetachedPoint;
            if (tracked)
            {
                keptVelocity = (a - lastKept) / dt;
                detachedVelocity = (b - lastDetached) / dt;
            }
            lastKept = a;
            lastDetached = b;
            tracked = true;

            var keptBody = kept.GetComponentInParent<Rigidbody>();
            var detachedBody = detached.GetComponentInParent<Rigidbody>();
            var va = keptBody && !keptBody.isKinematic ? keptBody.GetPointVelocity(a) : keptVelocity;
            var vb = detachedBody && !detachedBody.isKinematic ? detachedBody.GetPointVelocity(b) : detachedVelocity;

            var delta = b - a;
            float distance = delta.magnitude;
            if (distance > maxLength) { Snap(); return; }
            if (distance < 1e-4f) return;
            var dir = delta / distance;
            float separating = Vector3.Dot(vb - va, dir);
            if (age > Grace && separating > snapSpeed && distance > rest) { Snap(); return; }
            if (distance <= rest) return;

            var force = dir * (Stiffness * (distance - rest) + Damping * Mathf.Max(0f, separating));
            if (detachedBody && !detachedBody.isKinematic) detachedBody.AddForceAtPosition(-force, b);
            if (keptBody && !keptBody.isKinematic) keptBody.AddForceAtPosition(force, a);
        }

        private void Snap()
        {
            if (Broken) return;
            brokenAt = Time.time;
            var mid = kept && detached ? (KeptPoint + DetachedPoint) * .5f : transform.position;
            GoreAudio.Play("gore_strand_snap", mid, .8f, 1f, 25f, 0f, null, .12f);
            if (kept && detached) GoreFX.Droplets(mid, Random.onUnitSphere, 14, .4f, 1.6f);
            if (ropes[0])
            {
                ropes[0].EndPoint = null;
                ropes[0].EndDetached = true;
                ropes[0].LockEndPoint = false;
            }
            if (ropes[1]) ropes[1].DetachPoint(0);
            Destroy(gameObject, DangleTime);
        }

        private void LateUpdate()
        {
            if (!Broken) return;
            float fade = Mathf.Clamp01(1f - (Time.time - brokenAt) / DangleTime);
            for (int i = 0; i < ropes.Length; i++)
                if (ropes[i]) ropes[i].Width = widths[i] * Mathf.Lerp(.2f, 1f, fade);
        }
    }

    public sealed class RagdollCamera : MonoBehaviour
    {
        public static RagdollCamera Active { get; private set; }

        private Transform target;
        private Vector3 eyeOffset;
        private Quaternion eyeRotation = Quaternion.identity;
        private Camera cam, main;
        private AudioListener mainListener;
        private bool listenerWasOn, ownsMainMask;
        private int savedMask;

        public Camera Camera => cam;
        public Transform Target => target;

        public static RagdollCamera Begin(Transform head, Vector3 eyeOffset, Quaternion eyeRotation, bool blankMainCamera)
        {
            End(true);
            var main = Camera.main;
            var go = new GameObject("GPhys Ragdoll Camera");
            var rc = go.AddComponent<RagdollCamera>();
            rc.target = head;
            rc.eyeOffset = eyeOffset;
            rc.eyeRotation = eyeRotation;
            rc.main = main;
            var cam = go.AddComponent<Camera>();
            cam.stereoTargetEye = StereoTargetEyeMask.Both;
            cam.depth = 100;
            cam.nearClipPlane = .02f;
            if (main)
            {
                cam.fieldOfView = main.fieldOfView;
                cam.farClipPlane = main.farClipPlane;
                cam.clearFlags = main.clearFlags;
                cam.backgroundColor = main.backgroundColor;
                cam.cullingMask = main.cullingMask;
                cam.allowHDR = main.allowHDR;
                rc.mainListener = main.GetComponent<AudioListener>();
                if (rc.mainListener) { rc.listenerWasOn = rc.mainListener.enabled; rc.mainListener.enabled = false; }
                if (blankMainCamera)
                {
                    rc.ownsMainMask = true;
                    rc.savedMask = main.cullingMask;
                    main.cullingMask = 0;
                }
            }
            go.AddComponent<AudioListener>();
            rc.cam = cam;
            Active = rc;
            rc.Snap();
            return rc;
        }

        public void ReleaseMainMask()
        {
            if (!ownsMainMask) return;
            ownsMainMask = false;
            if (main) main.cullingMask = savedMask;
        }

        public void Retarget(Transform head, Vector3 eyeOffset, Quaternion eyeRotation)
        {
            target = head;
            this.eyeOffset = eyeOffset;
            this.eyeRotation = eyeRotation;
            Snap();
        }

        internal void Retarget(Transform head) => Retarget(head, eyeOffset, eyeRotation);

        public static void End(bool restoreListener)
        {
            var rc = Active;
            if (!rc) return;
            Active = null;
            rc.ReleaseMainMask();
            if (restoreListener && rc.mainListener) rc.mainListener.enabled = true;
            Destroy(rc.gameObject);
        }

        private void OnEnable()
        {
            Application.onBeforeRender += Snap;
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            Camera.onPreCull += PreCull;
        }

        private void OnDisable()
        {
            Application.onBeforeRender -= Snap;
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            Camera.onPreCull -= PreCull;
            if (Active == this) Active = null;
        }

        private void BeforeCamera(ScriptableRenderContext context, Camera c) { if (c == cam) Snap(); }
        private void PreCull(Camera c) { if (c == cam) Snap(); }
        private void LateUpdate() => Snap();

        private void Snap()
        {
            if (!target) return;
            var rot = target.rotation;
            transform.SetPositionAndRotation(target.position + rot * eyeOffset, rot * eyeRotation);
        }
    }
}
