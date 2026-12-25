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
using System.Threading.Tasks;
using GPhys.Abstracts;
using GPhys.Types.Blobulator;
using GPhys.Types.Gore;
using GPhys.Types.Maps;
using GPhys.Types.Monster;
using GPhys.Types.Networking;
using GorillaLocomotion;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using Object = UnityEngine.Object;

namespace GPhys.Types.Filmmaker
{
    public sealed class FilmGPhysHost : FilmDefaultHost
    {
        private const string HarmonyId = "gphys.filmmaker.host";
        private static Harmony harmony;
        public static bool InputBlocked { get; private set; }

        private bool savedOverrides;
        private bool oldOverrideCentre, oldOverrideCentreValue, oldOverrideShow, oldOverrideShowValue;
        private CursorLockMode oldLock;
        private bool oldVisible;
        private readonly UniversalRenderPipeline.SingleCameraRequest request = new UniversalRenderPipeline.SingleCameraRequest();
        private static readonly string[] LocalBodyParts = { "gorilla_new", "rig", "GPhys Gib Body" };

        public FilmGPhysHost()
        {
            InstallPatches();
            FilmTemplates.PuppetCreated = AddSkinnedFixers;
            FilmTemplates.CloneHook = ShowWholeGorillas;
            FilmAssets.ShaderResolver = name => name switch
            {
                PaintBlobMaterial.ShaderName => PaintBlobMaterial.GetShader(),
                PaintMapSystem.ShaderName => PaintMapSystem.GetShader(),
                Ep3BlobMaterial.ShaderName => Ep3BlobMaterial.GetShader(),
                Ep3BlobMaterial.ArmShaderName => Ep3BlobMaterial.GetArmShader(),
                _ => null
            };
        }

        private static void AddSkinnedFixers(GameObject root)
        {
            foreach (var skinned in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (skinned != null && skinned.GetComponent<SkinnedMeshRendererFixer>() == null)
                    skinned.gameObject.AddComponent<SkinnedMeshRendererFixer>();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var material = renderer.sharedMaterial;
                if (material == null || !material.HasProperty("_ReflectionTexLeft") || !material.IsKeywordEnabled("_INTERIOR_LAYER")) continue;
                var displacement = renderer.GetComponent<VisualDisplacement>();
                if (displacement == null) displacement = renderer.gameObject.AddComponent<VisualDisplacement>();
                displacement.m_MatchCameraResolution = true;
            }
        }

        public override bool IsDesktop => !XRSettings.isDeviceActive || HEVSuit.Instance != null && HEVSuit.Instance.isPCOrConsoleMode;

        public override bool IsVR => !IsDesktop;

        public override bool RecordGestureHeld
        {
            get
            {
                var input = ControllerInputPoller.instance;
                return input != null && input.leftControllerSecondaryButton && input.rightControllerSecondaryButton;
            }
        }

        private GameViewRenderMode? savedMirror;

        public override void SetEditorShowing(bool showing)
        {
            if (showing)
            {
                if (!XRSettings.isDeviceActive || savedMirror != null) return;
                savedMirror = XRSettings.gameViewRenderMode;
                XRSettings.gameViewRenderMode = GameViewRenderMode.None;
            }
            else if (savedMirror != null)
            {
                if (XRSettings.isDeviceActive) XRSettings.gameViewRenderMode = savedMirror.Value;
                savedMirror = null;
            }
        }

        public override Camera SourceCamera
        {
            get
            {
                var player = GTPlayer.Instance;
                if (player != null && player.mainCamera != null && player.mainCamera.enabled) return player.mainCamera;
                return Camera.main != null ? Camera.main : player != null ? player.mainCamera : null;
            }
        }

        private readonly List<GNPC> npcs = new List<GNPC>();
        private readonly List<GVehicle> vehicles = new List<GVehicle>();
        private readonly List<GWeapon> weapons = new List<GWeapon>();
        private readonly List<DecalPiece> decals = new List<DecalPiece>();
        private readonly List<VRRig> rigBuffer = new List<VRRig>();
        private readonly HashSet<GameObject> listed = new HashSet<GameObject>();
        private float searchedAt = float.NegativeInfinity;
        private const float TakeSearchSeconds = 30f;

        private static bool InTake
        {
            get
            {
                var controller = FilmmakerController.Instance;
                return controller != null && (controller.Mode == FilmMode.Recording || controller.Mode == FilmMode.Countdown);
            }
        }

        public override void OnRecordingStarted()
        {
            SearchScene();
            unclassified.Clear();
            goreBuiltAt = float.NegativeInfinity;
        }

        private void SearchScene()
        {
            searchedAt = Time.unscaledTime;
            npcs.Clear();
            vehicles.Clear();
            weapons.Clear();
            npcs.AddRange(Object.FindObjectsByType<GNPC>(FindObjectsSortMode.None));
            vehicles.AddRange(Object.FindObjectsByType<GVehicle>(FindObjectsSortMode.None));
            weapons.AddRange(Object.FindObjectsByType<GWeapon>(FindObjectsSortMode.None));
        }

        public override void CollectCandidates(List<FilmCandidate> candidates)
        {
            if (!InTake || Time.unscaledTime - searchedAt > TakeSearchSeconds) SearchScene();
            listed.Clear();
            foreach (var npc in npcs) Add(candidates, npc, FilmTrackKind.Npc);
            var spawned = Plugin.SpawnedGNPCs_GNPCType;
            if (spawned != null)
                for (int i = 0; i < spawned.Count; i++) Add(candidates, spawned[i], FilmTrackKind.Npc);
            var created = Plugin.Instance?.createdObjects;
            if (created != null)
                foreach (var obj in created)
                    if (obj && obj.TryGetComponent<Objects.Ragdoll>(out var doll))
                        Add(candidates, doll, FilmTrackKind.Ragdoll);
            foreach (var vehicle in vehicles) Add(candidates, vehicle, FilmTrackKind.Vehicle);
            foreach (var weapon in weapons) Add(candidates, weapon, FilmTrackKind.Weapon);
            decals.Clear();
            DecalInstance.CollectPieces(decals);
            foreach (var decal in decals)
            {
                if (decal == null || !decal.gameObject.activeInHierarchy || !listed.Add(decal.gameObject)) continue;
                candidates.Add(new FilmCandidate { root = decal.gameObject, kind = FilmTrackKind.Decal, label = "Decal", sourceKey = "" });
            }
            CollectBlobulator(candidates);
            CollectRigs();
            foreach (var rig in rigBuffer)
                if (rig != null && rig.gameObject.activeInHierarchy && listed.Add(rig.gameObject)) candidates.Add(RigCandidate(rig));
            CollectGore(candidates);
        }

        private void CollectBlobulator(List<FilmCandidate> candidates)
        {
            foreach (var blob in BlobulatorSystem.Renderers)
            {
                if (blob == null || blob.SurfaceObject == null) continue;
                var surface = blob.SurfaceObject.GetComponent<Renderer>();
                FilmDynamicSurface.Attach(surface, true);
                var simulation = blob.GetComponentInParent<Ep3BlobSimulation>();
                if (simulation != null)
                {
                    var arms = simulation.transform.Find("Ep3 blob arms");
                    if (arms != null)
                    {
                        FilmDynamicSurface.Attach(arms.GetComponent<Renderer>(), true);
                        if (arms.gameObject.activeInHierarchy && !HasCandidateAncestor(arms, candidates) && listed.Add(arms.gameObject))
                            candidates.Add(new FilmCandidate { root = arms.gameObject, kind = FilmTrackKind.Effect,
                                label = "Ep3 blob arms", sourceKey = "" });
                    }
                }
                if (blob.SurfaceObject.activeInHierarchy && listed.Add(blob.SurfaceObject))
                    candidates.Add(new FilmCandidate { root = blob.SurfaceObject, kind = FilmTrackKind.Effect,
                        label = blob.name, sourceKey = "" });
            }
            foreach (var paint in Object.FindObjectsByType<PaintMapReceiver>(FindObjectsSortMode.None))
            {
                if (paint.Shell == null) continue;
                FilmDynamicSurface.Attach(paint.Shell.GetComponent<Renderer>(), false, "_PaintMap");
                if (paint.Shell.activeInHierarchy && listed.Add(paint.Shell))
                    candidates.Add(new FilmCandidate { root = paint.Shell, kind = FilmTrackKind.Decal,
                        label = "Gel paint", sourceKey = "" });
            }
        }

        private static bool HasCandidateAncestor(Transform surface, List<FilmCandidate> candidates)
        {
            foreach (var candidate in candidates)
                if (candidate.root != null && surface.IsChildOf(candidate.root.transform)) return true;
            return false;
        }

        private void Add(List<FilmCandidate> candidates, Component c, FilmTrackKind kind)
        {
            if (c == null || !c.gameObject.activeInHierarchy || !listed.Add(c.gameObject)) return;
            candidates.Add(Candidate(c, kind));
        }

        private static FilmCandidate Candidate(Component c, FilmTrackKind kind) => new FilmCandidate
        {
            root = c.gameObject,
            kind = kind,
            label = Label(c.gameObject, c.GetType().Name),
            sourceKey = FilmTemplates.CleanName(c.gameObject.name)
        };

        private void CollectRigs()
        {
            rigBuffer.Clear();
            var local = GorillaTagger.Instance != null ? GorillaTagger.Instance.offlineVRRig : null;
            if (local != null) rigBuffer.Add(local);
            try
            {
                var rigs = VRRigCache.ActiveRigs;
                if (rigs != null)
                    for (int i = 0; i < rigs.Count; i++) rigBuffer.Add(rigs[i]);
            }
            catch (Exception swallowed) { Log.Chatty($"FilmGPhysHost.CollectRigs shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            foreach (var ghost in GhostPlayers.All)
                if (ghost != null && ghost.Rig != null) rigBuffer.Add(ghost.Rig);
        }

        private static FilmCandidate RigCandidate(VRRig rig)
        {
            bool local = rig.isOfflineVRRig;
            string name = SafePlayerName(rig);
            return new FilmCandidate
            {
                root = rig.gameObject,
                kind = FilmTrackKind.Player,
                label = local ? "You" + (string.IsNullOrEmpty(name) ? "" : " (" + name + ")") : string.IsNullOrEmpty(name) ? "Player" : name,
                sourceKey = "",
                forceActive = local ? LocalBodyParts : null
            };
        }

        private readonly HashSet<Transform> unclassified = new HashSet<Transform>();
        private float unclassifiedClearedAt;

        public override bool TryClassify(Transform found, out FilmCandidate candidate)
        {
            candidate = default;
            if (found == null) return false;
            if (Time.unscaledTime - unclassifiedClearedAt > 10f)
            {
                unclassifiedClearedAt = Time.unscaledTime;
                unclassified.Clear();
            }
            if (unclassified.Contains(found)) return false;
            var npc = found.GetComponentInParent<GNPC>();
            if (npc != null) { candidate = Candidate(npc, FilmTrackKind.Npc); return true; }
            var doll = found.GetComponentInParent<Objects.Ragdoll>();
            if (doll != null) { candidate = Candidate(doll, FilmTrackKind.Ragdoll); return true; }
            var vehicle = found.GetComponentInParent<GVehicle>();
            if (vehicle != null) { candidate = Candidate(vehicle, FilmTrackKind.Vehicle); return true; }
            var weapon = found.GetComponentInParent<GWeapon>();
            if (weapon != null) { candidate = Candidate(weapon, FilmTrackKind.Weapon); return true; }
            var rig = found.GetComponentInParent<VRRig>();
            if (rig != null) { candidate = RigCandidate(rig); return true; }
            unclassified.Add(found);
            return false;
        }

        private const byte SourceRole = 0, FaceRole = 1, OverlayRole = 2;
        private readonly Dictionary<Renderer, (GibBody body, byte role)> goreRoles = new Dictionary<Renderer, (GibBody, byte)>();
        private readonly List<(GibBody body, Renderer source, Renderer face, Renderer overlay)> goreBodies =
            new List<(GibBody, Renderer, Renderer, Renderer)>();
        private float goreBuiltAt = float.NegativeInfinity;
        private int goreCheckedFrame = -1;

        private static bool Whole(GibBody body) => body.Active && body.CutMask == 0 && !body.IsPrePulling && !body.Holding && body.Proxy == null;

        public override bool RendererShown(Renderer renderer)
        {
            if (renderer == null) return false;
            RefreshGoreRoles();
            if (goreRoles.Count > 0 && goreRoles.TryGetValue(renderer, out var entry) && entry.body != null && Whole(entry.body))
                return entry.role != OverlayRole && renderer.enabled;
            return FilmRecorder.Shown(renderer);
        }

        private void RefreshGoreRoles()
        {
            int frame = Time.frameCount;
            if (frame == goreCheckedFrame) return;
            goreCheckedFrame = frame;
            bool rebuild = goreBodies.Count != GorillaGibber.AllBodies.Count || Time.unscaledTime - goreBuiltAt > 0.5f;
            for (int i = 0; !rebuild && i < goreBodies.Count; i++)
            {
                var (body, source, face, overlay) = goreBodies[i];
                rebuild = body == null || body.Source != source || body.Face != face || body.Overlay != overlay;
            }
            if (!rebuild) return;
            goreBuiltAt = Time.unscaledTime;
            goreRoles.Clear();
            goreBodies.Clear();
            foreach (var body in GorillaGibber.AllBodies)
            {
                if (body == null) continue;
                goreBodies.Add((body, body.Source, body.Face, body.Overlay));
                if (body.Source != null) goreRoles[body.Source] = (body, SourceRole);
                if (body.Face != null) goreRoles[body.Face] = (body, FaceRole);
                if (body.Overlay != null) goreRoles[body.Overlay] = (body, OverlayRole);
            }
        }

        private static void ShowWholeGorillas(GameObject source, GameObject clone)
        {
            var body = source != null ? source.GetComponent<GibBody>() : null;
            if (body == null || !Whole(body)) return;
            void Unforce(Renderer live)
            {
                if (live == null) return;
                var copy = FilmTemplates.SamePlace(source.transform, live.transform, clone.transform);
                var renderer = copy != null ? copy.GetComponent<Renderer>() : null;
                if (renderer != null && renderer.GetType() == live.GetType()) renderer.forceRenderingOff = false;
            }
            Unforce(body.Source);
            Unforce(body.Face);
            if (body.Overlay != null)
            {
                var copy = FilmTemplates.SamePlace(source.transform, body.Overlay.transform, clone.transform);
                var renderer = copy != null ? copy.GetComponent<SkinnedMeshRenderer>() : null;
                if (renderer != null) renderer.enabled = false;
            }
        }

        private static void CollectGore(List<FilmCandidate> candidates)
        {
            foreach (var piece in GibRegistry.Pieces)
            {
                if (piece == null || !piece.gameObject.activeInHierarchy) continue;
                candidates.Add(new FilmCandidate
                {
                    root = piece.gameObject,
                    kind = FilmTrackKind.Ragdoll,
                    label = piece.Corpse ? "Corpse" : "Gib",
                    sourceKey = ""
                });
            }
        }

        private static string SafePlayerName(VRRig rig)
        {
            try { return rig.playerNameVisible; }
            catch (Exception) { return ""; }
        }

        private static string Label(GameObject go, string fallback)
        {
            string name = FilmTemplates.CleanName(go.name);
            return string.IsNullOrEmpty(name) ? fallback : name;
        }

        public override void CollectExcludedRoots(List<Transform> roots)
        {
            base.CollectExcludedRoots(roots);
            void Add(Component c) { if (c != null) roots.Add(c.transform); }
            Add(GTPlayer.Instance);
            Add(Plugin.Instance);
            Add(SourceCamera);
            Add(HEVSuit.Instance);
            Add(FilmmakerController.Instance);
        }

        private readonly Dictionary<VRRig, Photon.Voice.Unity.Speaker> speakers = new Dictionary<VRRig, Photon.Voice.Unity.Speaker>();

        public override void CollectVoices(List<FilmVoiceSource> voices)
        {
            AudioSource anySpeaker = null;
            CollectRigs();
            foreach (var rig in rigBuffer)
            {
                if (rig == null || rig.isOfflineVRRig || !rig.gameObject.activeInHierarchy || IsLocalPlayer(rig)) continue;
                var speaker = SpeakerOf(rig);
                if (speaker == null || !speaker.isActiveAndEnabled) continue;
                var source = speaker.GetComponent<AudioSource>();
                if (source == null) continue;
                if (anySpeaker == null) anySpeaker = source;
                string name = SafePlayerName(rig);
                voices.Add(new FilmVoiceSource
                {
                    id = "speaker:" + speaker.GetInstanceID(),
                    label = string.IsNullOrEmpty(name) ? "Player" : name,
                    speaker = source,
                    anchor = HeadOf(rig)
                });
            }
            var local = GorillaTagger.Instance != null ? GorillaTagger.Instance.offlineVRRig : null;
            if (local != null)
                voices.Add(new FilmVoiceSource { id = "local", label = "You", local = true, anchor = HeadOf(local), microphone = LocalMicrophone(), settingsFrom = anySpeaker });
        }

        private Photon.Voice.Unity.Speaker SpeakerOf(VRRig rig)
        {
            if (speakers.TryGetValue(rig, out var known) && known != null && known.transform.IsChildOf(rig.transform)) return known;
            Photon.Voice.Unity.Speaker found = null;
            var container = rig.GetComponent<RigContainer>();
            if (container != null && container.SpeakerHead != null)
                found = container.SpeakerHead.GetComponentInChildren<Photon.Voice.Unity.Speaker>(true);
            if (found == null) found = rig.GetComponentInChildren<Photon.Voice.Unity.Speaker>(true);
            if (found == null && container != null && container.transform != rig.transform)
                found = container.GetComponentInChildren<Photon.Voice.Unity.Speaker>(true);
            speakers[rig] = found;
            return found;
        }

        public override bool IsVoiceSpeaker(AudioSource source) => source != null && source.GetComponent<Photon.Voice.Unity.Speaker>() != null;

        private static bool IsLocalPlayer(VRRig rig)
        {
            try { return rig.OwningNetPlayer != null && rig.OwningNetPlayer.IsLocal; }
            catch (Exception) { return false; }
        }

        private static Transform HeadOf(VRRig rig)
        {
            if (rig == null) return null;
            if (rig.head != null && rig.head.rigTarget != null) return rig.head.rigTarget;
            return rig.headMesh != null ? rig.headMesh.transform : rig.transform;
        }

        private static IFilmMicrophone LocalMicrophone()
        {
            Photon.Voice.Unity.Recorder recorder = null;
            try { recorder = GorillaTagger.Instance != null ? GorillaTagger.Instance.myRecorder : null; }
            catch (Exception swallowed) { Log.Chatty($"FilmGPhysHost.LocalMicrophone shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            if (recorder != null && recorder.InputSource is Photon.Voice.Unity.MicWrapper wrapper && wrapper.Mic != null)
            {
                string device = null;
                try { device = Traverse.Create(wrapper).Field("device").GetValue<string>(); }
                catch (Exception swallowed) { Log.Chatty($"FilmGPhysHost.LocalMicrophone shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                return new FilmUnityMicrophone(device, wrapper.Mic);
            }
            string chosen = null;
            try { chosen = recorder != null ? recorder.UnityMicrophoneDevice : null; }
            catch (Exception swallowed) { Log.Chatty($"FilmGPhysHost.LocalMicrophone shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            return new FilmUnityMicrophone(chosen, null, () =>
            {
                var now = GorillaTagger.Instance != null ? GorillaTagger.Instance.myRecorder : null;
                return !(now != null && now.InputSource is Photon.Voice.Unity.MicWrapper);
            });
        }

        public override bool IsExcluded(Transform transform)
        {
            if (transform == null) return true;
            if (base.IsExcluded(transform)) return true;
            var player = GTPlayer.Instance;
            if (player != null && IsUnder(transform, player.transform)) return true;
            var plugin = Plugin.Instance;
            if (plugin != null && IsUnder(transform, plugin.transform)) return true;
            var camera = SourceCamera;
            if (camera != null && IsUnder(transform, camera.transform)) return true;
            var hev = HEVSuit.Instance;
            if (hev != null && IsUnder(transform, hev.transform)) return true;
            if (FilmmakerController.Instance != null && IsUnder(transform, FilmmakerController.Instance.transform)) return true;
            return false;
        }

        private readonly Dictionary<string, GameObject> studioModels = new Dictionary<string, GameObject>();

        private GameObject FilmModel(GameObject prefab)
        {
            string key = FilmTemplates.CleanName(prefab.name);
            if (studioModels.TryGetValue(key, out var cached) && cached) return cached;
            string face = key switch
            {
                "Citizen_P" => "cit_group01_male_01",
                "CitizenRefugee_P" => "cit_group02_male_01",
                "CitizenRebel_P" => "cit_group03_male_01",
                "CitizenMedic_P" => "cit_group03m_male_01",
                "BarneyCalhounNpc_P" => "BarneyFace",
                "AlyxVance_P" => "AlyxFace",
                "EliVance_P" => "EliFace",
                "IsaacKleiner_P" => "KleinerFace",
                "JudithMossman_P" => "MossmanFace",
                "WallaceBreen_P" => "BreenFace",
                "GMan_P" => "GManFace",
                "ArneMagnusson_P" => "MagnussonFace",
                "OdessaCubbage_P" => "OdessaFace",
                "Monk_P" => "MonkFace",
                "Vortigaunt" => "VortigauntFace",
                "MetrocopPistol_P" or "MetrocopSmg1_P" or "MetrocopStunstick_P" => "MetropoliceFace",
                "CombineSoldier_P" or "CombineSoldierRifleman_P" or "CombineSniper_P" => "CombineSoldierFace",
                "CombineSoldierShotgunner_P" => "CombineSoldierShotgunFace",
                "CombineSoldierElite_P" => "CombineEliteFace",
                "CombineSoldierPrisonGuard_P" or "CombineSoldierPrisonRifleman_P" => "CombinePrisonGuardFace",
                "CombineSoldierPrisonShotgunner_P" => "CombinePrisonGuardShotgunFace",
                "Advisor_P" => "AdvisorFace",
                "Zombie_P" => "ZombieClassicFace",
                "ZombieTorso_P" => "ZombieClassicTorsoFace",
                "FastZombie_P" => "ZombieFastFace",
                "FastZombieTorso_P" => "ZombieFastTorsoFace",
                "PoisonZombie_P" => "ZombiePoisonFace",
                _ => null
            };
            if (face == null) return prefab;
            var model = Studio.StudioAssets.Face(face);
            if (model == null) return null;
            var root = new GameObject(key);
            root.transform.SetParent(FilmTemplates.Container, false);
            var child = new GameObject("model").transform;
            child.SetParent(root.transform, false);
            model.Build(child);
            studioModels[key] = root;
            return root;
        }

        public override GameObject ResolvePrefab(string sourceKey)
        {
            if (string.IsNullOrEmpty(sourceKey)) return null;
            var plugin = Plugin.Instance;
            if (plugin != null && plugin.allPrefabs != null)
            {
                foreach (var entry in plugin.allPrefabs)
                {
                    if (entry?.Prefab == null) continue;
                    if (FilmTemplates.CleanName(entry.Prefab.name) == sourceKey) return FilmModel(entry.Prefab);
                }
                foreach (var entry in plugin.allPrefabs)
                    if (entry?.Prefab != null && entry.Info != null && entry.Info.NickName == sourceKey) return FilmModel(entry.Prefab);
            }
            return base.ResolvePrefab(sourceKey);
        }

        protected override string BundleLabel(AssetBundle bundle)
        {
            var plugin = Plugin.Instance;
            if (plugin != null)
            {
                if (bundle == plugin.AssetBundle) return "GPhys";
                if (bundle == plugin.MonsterBundle) return "GPhys: Be The Monster";
                if (bundle == plugin.ImpressionBundle) return "GPhys: First Impression";
            }
            return "Bundle: " + bundle.name;
        }

        public override void ListSpawnables(List<FilmSpawnable> spawnables)
        {
            var plugin = Plugin.Instance;
            if (plugin == null || plugin.allPrefabs == null) return;
            var seen = new HashSet<string>();
            foreach (var entry in plugin.allPrefabs)
            {
                if (entry?.Prefab == null) continue;
                string key = FilmTemplates.CleanName(entry.Prefab.name);
                if (!seen.Add(key)) continue;
                spawnables.Add(new FilmSpawnable
                {
                    key = key,
                    label = entry.Info != null && !string.IsNullOrEmpty(entry.Info.NickName) ? entry.Info.NickName : key,
                    category = entry.Info != null && !string.IsNullOrEmpty(entry.Info.ObjectType) ? entry.Info.ObjectType : "Other"
                });
            }
        }

        private const string GPhysPrefix = "gphys:";

        public override string BaseMapTitle => "Gorilla Tag (main)";
        protected override string BuildSceneGroup => "Gorilla Tag";

        public override string MapsUnavailableReason
        {
            get
            {
                var manager = MapManager.Instance;
                if (manager == null) return null;
                if (manager.isInAMap || !manager.CanChangeMap)
                    return "Leave the GPhys map you are in first: the Filmmaker loads maps from the Gorilla Tag world.";
                return null;
            }
        }

        public override void ListMaps(List<FilmMapInfo> maps, Scene baseScene)
        {
            foreach (var item in MapManager.Maps)
            {
                if (item == null || !MapManager.IsAvailable(item)) continue;
                maps.Add(new FilmMapInfo
                {
                    id = GPhysPrefix + item.Title,
                    title = item.Title,
                    group = "GPhys: " + (string.IsNullOrEmpty(item.Collection) ? "Maps" : item.Collection),
                    icon = item.Icon
                });
            }
            base.ListMaps(maps, baseScene);
        }

        public override FilmMapHandle CreateMap(string id)
        {
            if (id != null && id.StartsWith(GPhysPrefix, StringComparison.Ordinal))
            {
                string title = id.Substring(GPhysPrefix.Length);
                foreach (var item in MapManager.Maps)
                    if (item != null && string.Equals(item.Title, title, StringComparison.OrdinalIgnoreCase))
                        return MapManager.IsAvailable(item) ? new FilmGMapHandle(item) : null;
                return null;
            }
            return base.CreateMap(id);
        }

        public override void SetBaseEnvironmentVisible(bool visible)
        {
            if (!visible)
            {
                BaseEnvironment.Clear();
                var environment = GameObject.Find("Environment Objects");
                if (environment != null)
                {
                    BaseEnvironment.Add(environment);
                    var reflections = MapCubemapBaker.RootFor(environment.scene);
                    if (reflections) BaseEnvironment.Add(reflections);
                }
                var manager = MapManager.Instance;
                if (manager != null && manager.zones != null)
                    foreach (var zone in manager.zones)
                        if (zone != null) BaseEnvironment.Add(zone);
            }
            base.SetBaseEnvironmentVisible(visible);
        }

        public override bool TryGetPlayerPose(out Vector3 position, out Quaternion rotation)
        {
            var player = GTPlayer.Instance;
            if (player == null)
            {
                position = default;
                rotation = Quaternion.identity;
                return false;
            }
            position = player.transform.position;
            rotation = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);
            return true;
        }

        public override void MovePlayer(Vector3 position, Quaternion rotation)
        {
            var player = GTPlayer.Instance;
            if (player != null) player.TeleportTo(position, rotation, false);
        }

        private sealed class FilmGMapHandle : FilmMapHandle
        {
            private readonly MapItem item;
            private GMap map;

            public FilmGMapHandle(MapItem item)
            {
                this.item = item;
                Title = item.Title;
            }

            public override async Task LoadAsync(Action<string> status)
            {
                map = item.CreateMap() ?? throw new InvalidOperationException(item.Title + " could not be created.");
                status?.Invoke("Loading " + Title);
                Scene = await map.LoadForFilmAsync(status);
            }

            public override async Task UnloadAsync()
            {
                if (map == null) return;
                SetVisible(true);
                await map.UnloadRoomAsync(true);
                map = null;
            }

            public override void SetVisible(bool visible)
            {
                bool changed = visible != Visible;
                base.SetVisible(visible);
                if (changed && map != null) map.SetFilmVisible(visible);
            }

            public override bool TryGetSpawn(out Vector3 position, out Quaternion rotation)
            {
                if (map != null && map.spawnPos != Vector3.zero)
                {
                    position = map.spawnPos;
                    rotation = Quaternion.identity;
                    return true;
                }
                return base.TryGetSpawn(out position, out rotation);
            }

            public override bool MovePlayerToSpawn(IFilmHost host)
            {
                if (map == null) return false;
                map.TeleportToFilmSpawn();
                return true;
            }
        }

        public override void SetGameInputBlocked(bool blocked)
        {
            InputBlocked = blocked;
            var hev = HEVSuit.Instance;
            if (hev != null)
            {
                if (blocked && !savedOverrides)
                {
                    oldOverrideCentre = hev.overrideMouseCentre;
                    oldOverrideCentreValue = hev.overrideMouseCentreValue;
                    oldOverrideShow = hev.overrideShowMouse;
                    oldOverrideShowValue = hev.overrideShowMouseValue;
                    oldLock = Cursor.lockState;
                    oldVisible = Cursor.visible;
                    savedOverrides = true;
                }
                if (blocked)
                {
                    hev.overrideMouseCentre = true;
                    hev.overrideMouseCentreValue = false;
                    hev.overrideShowMouse = true;
                    hev.overrideShowMouseValue = false;
                }
                else if (savedOverrides)
                {
                    hev.overrideMouseCentre = oldOverrideCentre;
                    hev.overrideMouseCentreValue = oldOverrideCentreValue;
                    hev.overrideShowMouse = oldOverrideShow;
                    hev.overrideShowMouseValue = oldOverrideShowValue;
                }
            }
            if (blocked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (savedOverrides)
            {
                Cursor.lockState = oldLock;
                Cursor.visible = oldVisible;
                savedOverrides = false;
            }
        }

        private static void InstallPatches()
        {
            if (harmony != null) return;
            harmony = new Harmony(HarmonyId);
            var prefix = new HarmonyMethod(AccessTools.Method(typeof(FilmGPhysHost), nameof(SkipWhileEditing)));
            foreach (var name in new[] { "HandleInput", "TryInteract" })
            {
                var method = AccessTools.Method(typeof(HEVSuit), name);
                if (method == null) { Log.Warn("[GPhys Filmmaker] HEVSuit." + name + " not found; desktop controls stay active while editing."); continue; }
                try { harmony.Patch(method, prefix: prefix); }
                catch (Exception e) { Log.Warn("[GPhys Filmmaker] Could not patch HEVSuit." + name + ": " + e.Message); }
            }
        }

        private static bool SkipWhileEditing() => !InputBlocked;

        private readonly HashSet<VRRig> gibbedRigs = new HashSet<VRRig>();
        private readonly HashSet<GibPiece> filmPieces = new();
        private bool? localOverlayBeforeGibs;

        private bool holdingGore;

        public override string GibUnavailableReason => null;

        public override bool GibPlayer(GameObject player, FilmGib gib, out string error)
        {
            error = GibUnavailableReason;
            if (error != null) return false;
            var rig = player != null ? player.GetComponent<VRRig>() : null;
            if (rig == null)
            {
                error = "That is not a player.";
                return false;
            }
            var body = GorillaGibber.Get(rig, true);
            if (body == null)
            {
                error = "This player's body is not ready for gore yet (their cosmetics are still loading).";
                return false;
            }
            bool wasActive = body.Active;
            uint previousCuts = body.CutMask;
            if (body.Holding || body.Proxy || body.IsPrePulling || !body.Activate())
            {
                error = "The player is down, being pulled, or still loading cosmetics.";
                return false;
            }
            var before = new HashSet<GibPiece>(GibRegistry.Pieces);
            bool completed = false;
            bool alreadyFilming = body.Filming;
            body.Filming = true;
            if (!holdingGore)
            {
                holdingGore = true;
                GorillaGibber.FilmHolds++;
            }
            if (rig.isOfflineVRRig && localOverlayBeforeGibs == null)
            {
                localOverlayBeforeGibs = GorillaGibber.LocalOverlayVisible;
                GorillaGibber.SetLocalOverlayVisible(true);
            }
            var lethal = body.OnLethalCut;
            body.OnLethalCut = null;
            try
            {
                var centre = body.Source != null ? body.Source.bounds.center : rig.transform.position;
                var side = rig.transform.right;
                int seed = UnityEngine.Random.Range(1, int.MaxValue);
                var kick = Vector3.up * 2.5f + UnityEngine.Random.insideUnitSphere * 1.5f;
                bool dies;
                switch (gib)
                {
                    case FilmGib.Explode:
                        var origin = centre - Vector3.up * 0.2f + UnityEngine.Random.insideUnitSphere * 0.2f;
                        if (body.Blast(origin, 2f, true, _ => true) == 0)
                        {
                            error = "The body could not be blown apart (its mesh may be unreadable).";
                            return false;
                        }
                        dies = true;
                        break;
                    case FilmGib.RipInHalf:
                        if (body.ApplyCut(GibCut.Waist, kick, seed) == null) return Failed(out error);
                        dies = true;
                        break;
                    case FilmGib.Head:
                        if (body.ApplyCut(GibCut.Head, Vector3.up * 4f + UnityEngine.Random.insideUnitSphere, seed) == null) return Failed(out error);
                        dies = true;
                        break;
                    case FilmGib.LeftArm:
                        if (body.ApplyCut(GibCut.ArmL, -side * 3f + Vector3.up * 1.5f, seed) == null) return Failed(out error);
                        dies = false;
                        break;
                    default:
                        if (body.ApplyCut(GibCut.ArmR, side * 3f + Vector3.up * 1.5f, seed) == null) return Failed(out error);
                        dies = false;
                        break;
                }
                if (dies)
                {
                    if (!body.Die(body.CurrentVelocity + kick * 0.3f, null, true, seed)) return Failed(out error);
                    body.HoldDeath(3600f);
                }
                goreCheckedFrame = -1;
                goreBuiltAt = float.NegativeInfinity;
                var spawned = new List<FilmCandidate>();
                foreach (var piece in GibRegistry.Pieces)
                {
                    if (!piece || before.Contains(piece)) continue;
                    filmPieces.Add(piece);
                    spawned.Add(new FilmCandidate { root = piece.gameObject, kind = FilmTrackKind.Ragdoll,
                        label = piece.Corpse ? "Corpse" : "Gib", sourceKey = "" });
                }
                gibbedRigs.Add(rig);
                completed = true;
                try { FilmmakerController.Instance?.Recorder?.RecordPlayerGib(player, !dies, spawned); }
                catch (Exception e) { Log.Warn("[GPhys Filmmaker] Could not immediately capture gib pieces: " + e.Message); }
                return true;
            }
            finally
            {
                body.OnLethalCut = lethal;
                if (!completed)
                {
                    foreach (var piece in GibRegistry.Pieces)
                        if (piece && !before.Contains(piece)) Object.Destroy(piece.gameObject);
                    body.Filming = alreadyFilming;
                    if (!alreadyFilming && (!wasActive || previousCuts == 0 && body.CutMask != 0)) body.Deactivate();
                    if (!alreadyFilming && rig.isOfflineVRRig && localOverlayBeforeGibs.HasValue)
                    {
                        GorillaGibber.SetLocalOverlayVisible(localOverlayBeforeGibs.Value);
                        localOverlayBeforeGibs = null;
                    }
                    if (gibbedRigs.Count == 0) EndGibs();
                }
            }
        }

        private static bool Failed(out string error)
        {
            error = "That part is already gone, or the body could not be cut.";
            return false;
        }

        public override void EndGibs()
        {
            foreach (var rig in gibbedRigs)
            {
                if (!rig) continue;
                var body = GorillaGibber.Get(rig, false);
                if (!body || !body.Filming) continue;
                body.Filming = false;
                body.Deactivate();
            }
            gibbedRigs.Clear();
            foreach (var piece in filmPieces) if (piece) Object.Destroy(piece.gameObject);
            filmPieces.Clear();
            if (localOverlayBeforeGibs != null) GorillaGibber.SetLocalOverlayVisible(localOverlayBeforeGibs.Value);
            localOverlayBeforeGibs = null;
            if (holdingGore)
            {
                holdingGore = false;
                GorillaGibber.FilmHolds = Mathf.Max(0, GorillaGibber.FilmHolds - 1);
            }
        }

        public const string MonsterKey = "gphys:chainsaw-monster";
        public const string SawSwitch = "Chainsaw";

        private sealed class MonsterPuppet
        {
            public MonsterLook look;
            public HashSet<SkinnedMeshRenderer> original;
            public readonly List<(Transform t, Vector3 position)> added = new List<(Transform, Vector3)>();
            public bool settled;
        }

        private readonly Dictionary<GameObject, MonsterPuppet> monsterPuppets = new Dictionary<GameObject, MonsterPuppet>();

        public override void ListSpecialSets(List<FilmSpecialSet> sets)
        {
            sets.Add(new FilmSpecialSet { key = MonsterKey, label = "Chainsaw Monster" });
        }

        public override bool TryGetSpecialSetSource(string key, out FilmCandidate source, out string error)
        {
            source = default;
            error = null;
            if (key != MonsterKey) return base.TryGetSpecialSetSource(key, out source, out error);
            var rig = GorillaTagger.Instance != null ? GorillaTagger.Instance.offlineVRRig : null;
            if (rig == null)
            {
                error = "The chainsaw monster is built on your gorilla, which is not loaded yet.";
                return false;
            }
            source = new FilmCandidate { root = rig.gameObject, kind = FilmTrackKind.Npc, label = "Chainsaw Monster", sourceKey = MonsterKey, forceActive = LocalBodyParts };
            return true;
        }

        public override void PreparePuppet(FilmPuppetData data, GameObject root)
        {
            if (data != null && root != null && data.kind == FilmTrackKind.Player) ReportFace(data, root);
            if (data == null || root == null || data.sourceKey != MonsterKey) return;
            PruneMonsters();
            var rig = GorillaTagger.Instance != null ? GorillaTagger.Instance.offlineVRRig : null;
            SkinnedMeshRenderer body = null;
            Renderer face = null;
            if (rig != null)
            {
                var liveBody = rig.bodyRenderer && rig.bodyRenderer.ActiveBody ? rig.bodyRenderer.ActiveBody : rig.mainSkin;
                Renderer liveFace = rig.bodyRenderer && rig.bodyRenderer.faceRenderer ? rig.bodyRenderer.faceRenderer : rig.faceSkin;
                body = Same(rig.transform, liveBody ? liveBody.transform : null, root.transform)?.GetComponent<SkinnedMeshRenderer>();
                face = Same(rig.transform, liveFace ? liveFace.transform : null, root.transform)?.GetComponent<Renderer>();
            }
            var skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (body == null)
                foreach (var candidate in skinned)
                    if (candidate.sharedMesh != null && candidate.enabled && (body == null || candidate.bones.Length > body.bones.Length)) body = candidate;
            if (body == null) return;
            if (face == null)
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name.IndexOf("face", StringComparison.OrdinalIgnoreCase) >= 0) { face = r; break; }
            Transform head = face != null ? face.transform.parent : null;
            if (head == null)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (MonsterModel.BoneKey(t.name) == "head") { head = t; break; }
            var hide = new List<Renderer>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r != body) hide.Add(r);
            var puppet = new MonsterPuppet { original = new HashSet<SkinnedMeshRenderer>(skinned) };
            puppet.look = MonsterLook.Apply(root, body, face, head, null, hide);
            monsterPuppets[root] = puppet;
        }

        private readonly HashSet<string> facesReported = new HashSet<string>();

        private void ReportFace(FilmPuppetData data, GameObject root)
        {
            if (!facesReported.Add(data.id)) return;
            try
            {
                var rig = GorillaTagger.Instance != null ? GorillaTagger.Instance.offlineVRRig : null;
                string faceName = rig != null && rig.bodyRenderer != null && rig.bodyRenderer.faceRenderer != null ? rig.bodyRenderer.faceRenderer.name : "";
                var parts = new List<string>();
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    string name = r.name;
                    bool face = name.IndexOf("face", StringComparison.OrdinalIgnoreCase) >= 0 || name == faceName;
                    if (!face && name != "GPhys Gib Body" && !(r is SkinnedMeshRenderer && name.StartsWith("gorilla", StringComparison.OrdinalIgnoreCase))) continue;
                    var material = r.sharedMaterial;
                    parts.Add($"{name}: {(r.enabled ? "on" : "off")}{(r.forceRenderingOff ? " forced off" : "")}{(r.gameObject.activeInHierarchy ? "" : " inactive")}" +
                        $", layer {LayerMask.LayerToName(r.gameObject.layer)}, material {(material != null ? material.name + " (" + (material.shader != null ? material.shader.name : "no shader") + ")" : "none")}");
                }
                Log.Info("[GPhys Filmmaker] Animation set " + data.name + " face check: " + (parts.Count == 0 ? "no face or body renderers found" : string.Join("; ", parts)));
            }
            catch (Exception e)
            {
                Log.Info("[GPhys Filmmaker] Face check failed: " + e.Message);
            }
        }

        private static Transform Same(Transform root, Transform target, Transform copyRoot)
        {
            if (root == null || target == null || copyRoot == null) return null;
            var names = new List<string>();
            for (var t = target; t != root; t = t.parent)
            {
                if (t == null) return null;
                names.Add(t.name);
            }
            names.Reverse();
            return names.Count == 0 ? copyRoot : copyRoot.Find(string.Join("/", names));
        }

        private void PruneMonsters()
        {
            var gone = new List<GameObject>();
            foreach (var pair in monsterPuppets) if (pair.Key == null) gone.Add(pair.Key);
            foreach (var key in gone) monsterPuppets.Remove(key);
        }

        public override void PosePuppet(FilmPuppetData data, GameObject root, float t)
        {
            if (root == null || !monsterPuppets.TryGetValue(root, out var puppet) || puppet.look == null) return;
            puppet.look.RefreshNow();
            if (!puppet.settled && puppet.look.Model != null)
            {
                puppet.settled = true;
                AddSkinnedFixers(root);
                foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (!puppet.original.Contains(skin)) puppet.added.Add((skin.transform, skin.transform.localPosition));
            }
            foreach (var (transform, position) in puppet.added)
                if (transform != null) transform.localPosition = position;
            var saw = puppet.look.Saw;
            if (saw == null) return;
            if (saw.enabled) saw.enabled = false;
            var sw = data.FindSwitch(SawSwitch);
            float since = 1000f, running = 0f;
            bool on = sw != null && sw.StateAt(t, out since, out running);
            saw.PoseForFilm(on, since, running);
        }

        public override string[] PuppetSwitches(FilmPuppetData data) =>
            data != null && data.sourceKey == MonsterKey ? new[] { SawSwitch } : Array.Empty<string>();

        public override AudioClip PuppetSwitchSound(FilmPuppetData data, string switchName, string cue)
        {
            if (data == null || data.sourceKey != MonsterKey || switchName != SawSwitch) return null;
            switch (cue)
            {
                case "on": return MonsterAudio.Clip("monster_saw_revup");
                case "off": return MonsterAudio.Clip("monster_saw_revdown");
                case "loop": return MonsterAudio.Clip("monster_saw_run");
                default: return null;
            }
        }

        public override void ConfigureFilmCamera(Camera camera, bool postProcessing)
        {
            base.ConfigureFilmCamera(camera, postProcessing);
            int mirrorOnly = LayerMask.NameToLayer("MirrorOnly");
            if (mirrorOnly >= 0) camera.cullingMask |= 1 << mirrorOnly;
            try
            {
                var data = camera.GetUniversalAdditionalCameraData();
                if (data == null) return;
                data.renderType = CameraRenderType.Base;
                data.renderPostProcessing = postProcessing;
                data.antialiasing = postProcessing ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
                data.antialiasingQuality = AntialiasingQuality.High;
                data.allowXRRendering = false;
                data.volumeLayerMask = ~0;
                data.requiresDepthTexture = postProcessing;
            }
            catch (Exception e)
            {
                Log.Warn("[GPhys Filmmaker] URP camera setup failed: " + e.Message);
            }
        }

        public override IFilmPostFx CreatePostFx() => new FilmUrpPostFx();

        public override void RenderCamera(Camera camera, RenderTexture target)
        {
            try
            {
                if (RenderPipeline.SupportsRenderRequest(camera, request))
                {
                    request.destination = target;
                    RenderPipeline.SubmitRenderRequest(camera, request);
                    return;
                }
            }
            catch (Exception e)
            {
                Log.Warn("[GPhys Filmmaker] Render request failed, falling back to Camera.Render: " + e.Message);
            }
            base.RenderCamera(camera, target);
        }

        public override void Notify(string message)
        {
            base.Notify(message);
            try { NotificationSystem.Instance?.ShowNotification(NotificationSystem.NotificationType.Generic, message, 3f); }
            catch (Exception swallowed) { Log.Chatty($"FilmGPhysHost.Notify shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
        }
    }

    public sealed class FilmUrpPostFx : IFilmPostFx
    {
        private GameObject root;
        private Volume volume;
        private VolumeProfile profile;
        private Bloom bloom;
        private ColorAdjustments color;
        private WhiteBalance whiteBalance;
        private Vignette vignette;
        private FilmGrain grain;
        private ChromaticAberration chromatic;
        private LensDistortion distortion;
        private MotionBlur motionBlur;
        private Tonemapping tonemapping;
        private DepthOfField depthOfField;

        public bool Supported => GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset && volume != null;

        public FilmUrpPostFx()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)) return;
            root = new GameObject("GPhys Filmmaker Volume") { hideFlags = HideFlags.DontSave };
            Object.DontDestroyOnLoad(root);
            volume = root.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10000f;
            volume.weight = 1f;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.DontSave;
            volume.sharedProfile = profile;
            bloom = Add<Bloom>();
            color = Add<ColorAdjustments>();
            whiteBalance = Add<WhiteBalance>();
            vignette = Add<Vignette>();
            grain = Add<FilmGrain>();
            chromatic = Add<ChromaticAberration>();
            distortion = Add<LensDistortion>();
            motionBlur = Add<MotionBlur>();
            tonemapping = Add<Tonemapping>();
            depthOfField = Add<DepthOfField>();
            volume.enabled = false;
        }

        private T Add<T>() where T : VolumeComponent
        {
            var component = profile.Add<T>(true);
            component.active = true;
            return component;
        }

        public void Apply(FilmEffects fx, float t, FilmCameraData camera, bool active)
        {
            if (volume == null) return;
            volume.enabled = active && fx.enabled;
            if (!volume.enabled) return;

            bloom.intensity.value = Mathf.Max(0f, fx.bloomIntensity.Evaluate(t));
            bloom.threshold.value = Mathf.Max(0f, fx.bloomThreshold.Evaluate(t));
            bloom.scatter.value = Mathf.Clamp01(fx.bloomScatter.Evaluate(t));

            color.postExposure.value = fx.exposure.Evaluate(t);
            color.contrast.value = Mathf.Clamp(fx.contrast.Evaluate(t), -100f, 100f);
            color.saturation.value = Mathf.Clamp(fx.saturation.Evaluate(t), -100f, 100f);
            color.hueShift.value = Mathf.Clamp(fx.hueShift.Evaluate(t), -180f, 180f);
            var filter = fx.colorFilter.Evaluate(t);
            filter.a = 1f;
            color.colorFilter.value = filter;

            whiteBalance.temperature.value = Mathf.Clamp(fx.temperature.Evaluate(t), -100f, 100f);
            whiteBalance.tint.value = Mathf.Clamp(fx.tint.Evaluate(t), -100f, 100f);

            vignette.intensity.value = Mathf.Clamp01(fx.vignette.Evaluate(t));
            vignette.smoothness.value = Mathf.Clamp(fx.vignetteSmoothness.Evaluate(t), 0.01f, 1f);

            float grainAmount = Mathf.Clamp01(fx.grain.Evaluate(t));
            grain.active = grainAmount > 0.001f;
            grain.type.value = FilmGrainLookup.Medium3;
            grain.intensity.value = grainAmount;
            grain.response.value = 0.8f;

            chromatic.intensity.value = Mathf.Clamp01(fx.chromaticAberration.Evaluate(t));
            distortion.intensity.value = Mathf.Clamp(fx.lensDistortion.Evaluate(t), -1f, 1f);

            float blur = Mathf.Clamp01(fx.motionBlur.Evaluate(t));
            motionBlur.active = blur > 0.001f;
            motionBlur.intensity.value = blur;
            motionBlur.quality.value = MotionBlurQuality.High;

            tonemapping.mode.value = fx.tonemapping == 0 ? TonemappingMode.None : fx.tonemapping == 1 ? TonemappingMode.Neutral : TonemappingMode.ACES;

            if (camera != null && camera.depthOfField)
            {
                depthOfField.active = true;
                depthOfField.mode.value = DepthOfFieldMode.Bokeh;
                depthOfField.focusDistance.value = Mathf.Max(0.1f, camera.focusDistance.Evaluate(t));
                depthOfField.aperture.value = Mathf.Clamp(camera.aperture.Evaluate(t), 1f, 32f);
                float fov = Mathf.Clamp(camera.fov.Evaluate(t), 1f, 179f);
                depthOfField.focalLength.value = Mathf.Clamp(12f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), 1f, 300f);
            }
            else
            {
                depthOfField.active = false;
                depthOfField.mode.value = DepthOfFieldMode.Off;
            }
        }

        public void Dispose()
        {
            if (profile != null) Object.Destroy(profile);
            if (root != null) Object.Destroy(root);
            profile = null;
            root = null;
            volume = null;
        }
    }
}
