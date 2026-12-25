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
using System.Globalization;
using System.IO;
using System.Linq;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.GameModes;
using GPhys.Types.Gore;
using GPhys.Types.Objects;
using GorillaLocomotion;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using Random = UnityEngine.Random;

namespace GPhys.Types.Monster
{
    public sealed class ChainsawMonster : MonoBehaviour
    {
        public const float Size = 1.4f;
        private const float GrowRate = .8f, StateInterval = 1.5f, RemoteTimeout = 6f;

        private static readonly Dictionary<VRRig, ChainsawMonster> monsters = new();
        public static ChainsawMonster Local { get; private set; }
        private static ChainsawMonster localEntry;
        public static IEnumerable<ChainsawMonster> All => monsters.Values;

        public VRRig Rig { get; private set; }
        public bool IsLocal { get; private set; }
        public bool SawOn { get; private set; }
        public bool Cutting { get; private set; }
        public float CurrentScale { get; private set; } = 1f;
        public bool Leaving { get; private set; }
        public Chainsaw Saw => look ? look.Saw : null;

        private MonsterLook look;
        private Transform grip;
        private string owner;
        private float lastHeard, nextState, nextHide, sawExtend;
        private bool sentSaw, sentCut, wasGrab, roundForm;
        private readonly float[] nextStep = new float[2];
        private readonly Dictionary<VRRig, float> nextPlayerCut = new();
        private readonly Dictionary<GibPiece, float> pieceClaims = new();
        private readonly Dictionary<GibPiece, float> nextPieceCut = new();
        private float nextNpcHit, nextPropHit, sliceBudget = 4f;
        private readonly Collider[] hits = new Collider[48];
        private VRRig held;
        private bool heldBody, heldLeft;
        private readonly Dictionary<VRRig, Transform[]> armBones = new();

        public static bool IsMonster(VRRig rig) => rig && monsters.TryGetValue(rig, out var m) && m && !m.Leaving;

        private static bool LocalAllowed => !PhotonNetwork.InRoom || ModdingLockedMeasures.isInModdedLobby;

        public static ChainsawMonster Become(VRRig rig, bool local) => Become(rig, local, false);

        private static ChainsawMonster Become(VRRig rig, bool local, bool roundForm)
        {
            if (!rig) return null;
            if (monsters.TryGetValue(rig, out var existing) && existing)
            {
                if (!existing.Leaving && existing.roundForm == roundForm) return existing;
                existing.Finish();
            }
            var m = rig.gameObject.AddComponent<ChainsawMonster>();
            m.Rig = rig;
            m.IsLocal = local;
            m.roundForm = roundForm;
            m.CurrentScale = Mathf.Max(1f, rig.ScaleMultiplier);
            m.lastHeard = Time.time;
            m.owner = rig.Creator?.UserId;
            monsters[rig] = m;
            if (local) Local = localEntry = m;
            m.Dress();
            m.look?.Saw?.StartEngine(true);
            if (local) m.SendState();
            return m;
        }

        internal static ChainsawMonster BeginRound(VRRig rig)
        {
            if (!LocalAllowed || !rig || MonsterModel.Load() == null) return null;
            var form = Become(rig, true, true);
            if (!form || !form.Saw || form.look.Model == null)
            {
                if (form) form.Leave();
                return null;
            }
            NpcPossession.Active?.Release();
            if (HEVSuit.Instance) HEVSuit.Instance.NoHoldable();
            return form;
        }

        public void Leave()
        {
            if (Leaving) return;
            Leaving = true;
            if (Saw) Saw.StopEngineAt(Saw.transform.position);
            if (IsLocal)
            {
                Release(Vector3.zero);
                SawOn = false;
                SendState();
                if (Local == this) Local = null;
            }
            Undress();
        }

        private void Finish()
        {
            if (monsters.TryGetValue(Rig, out var m) && m == this) monsters.Remove(Rig);
            if (Local == this) Local = null;
            if (localEntry == this) localEntry = null;
            Undress();
            Destroy(this);
        }

        private void OnDestroy()
        {
            if (Rig && monsters.TryGetValue(Rig, out var m) && m == this) monsters.Remove(Rig);
            if (Local == this) Local = null;
            if (localEntry == this) localEntry = null;
            if (IsLocal) Release(Vector3.zero);
            Undress();
            if (grip) Destroy(grip.gameObject);
        }

        private SkinnedMeshRenderer BodyRenderer()
        {
            var body = Rig.bodyRenderer ? Rig.bodyRenderer.ActiveBody : null;
            return body ? body : Rig.mainSkin;
        }

        private Renderer FaceRenderer() =>
            Rig.bodyRenderer && Rig.bodyRenderer.faceRenderer ? Rig.bodyRenderer.faceRenderer : Rig.faceSkin;

        private void Dress()
        {
            var hand = Rig.rightHand?.rigTarget;
            if (hand)
            {
                grip = new GameObject("Monster grip").transform;
                grip.SetParent(hand, false);
                grip.localRotation = Quaternion.Inverse(Quaternion.Euler(Rig.rightHand.trackingRotationOffset));
                grip.localPosition = -Rig.rightHand.trackingPositionOffset;
            }
            var face = FaceRenderer();
            var head = face ? face.transform.parent : Rig.head?.rigTarget;
            look = MonsterLook.Apply(gameObject, BodyRenderer(), face, head, grip, Cosmetics());
            HideGibOverlay();
        }

        private void Undress()
        {
            if (!look) return;
            var body = look.Body;
            look.Undress();
            look = null;
            var gib = Rig ? GorillaGibber.Get(Rig, false) : null;
            if (gib && gib.Active && body) body.forceRenderingOff = true;
        }

        private IEnumerable<Renderer> Cosmetics()
        {
            var list = new List<Renderer>();
            try
            {
                foreach (var entry in GibRigCosmetics.EquippedRenderers(Rig))
                    if (entry.Renderer) list.Add(entry.Renderer);
            }
            catch (Exception ex) { GPhys.Log.Warn("[Monster] Could not list cosmetics: " + ex.Message); }
            return list;
        }

        private void HideGibOverlay()
        {
            var gib = GorillaGibber.Get(Rig, false);
            if (look && gib && gib.Overlay) look.HideRenderer(gib.Overlay);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (!Rig || (!IsLocal && owner != null && Rig.Creator?.UserId != owner)) { Finish(); return; }
            CurrentScale = Mathf.MoveTowards(CurrentScale, Leaving ? 1f : Size, dt * GrowRate);
            if (Leaving)
            {
                if (Mathf.Approximately(CurrentScale, 1f)) Finish();
                return;
            }
            if (look)
            {
                var body = BodyRenderer();
                if (body && body != look.Body) look.SetBody(body);
                if (Time.time >= nextHide)
                {
                    nextHide = Time.time + .5f;
                    look.HideAll(Cosmetics());
                    HideGibOverlay();
                }
            }
            if (IsLocal) LocalUpdate(dt);
            else if (Time.time - lastHeard > RemoteTimeout || roundForm && BeTheMonster.Active?.AcceptsChainsawRig(owner) != true) Leave();
            if (Saw)
            {
                Saw.Running = SawOn;
                Saw.Cutting = Cutting;
            }
        }

        private void LocalUpdate(float dt)
        {
            var match = BeTheMonster.Active;
            if (!LocalAllowed || DeathMGR.alreadyDed ||
                (roundForm ? match?.LocalChainsawCanAttack != true : match is { InRound: true }))
            {
                SawOn = false;
                Cutting = false;
                wasGrab = false;
                Release(Vector3.zero);
            }
            else
            {
                ReadInput(out bool saw, out bool grab);
                SawOn = saw;
                Cutting = SawOn && Saw && Saw.Deployed && CutTick();
                GrabTick(grab);
            }
            sawExtend = Mathf.MoveTowards(sawExtend, SawOn ? 1f : 0f, dt * 4f);
            sliceBudget = Mathf.Min(4f, sliceBudget + dt * 4f);
            if (SawOn != sentSaw || Cutting != sentCut || Time.time >= nextState) SendState();
        }

        private static bool Desktop => HEVSuit.IsDesktop;

        private void ReadInput(out bool saw, out bool grab)
        {
            if (!Desktop)
            {
                saw = ControllerInputPoller.TriggerFloat(XRNode.RightHand) > .5f;
                grab = ControllerInputPoller.TriggerFloat(XRNode.LeftHand) > .5f;
                return;
            }
            bool menu = Plugin.Instance && Plugin.Instance.menuEnabled;
            var mouse = Mouse.current;
            saw = !menu && mouse != null && mouse.leftButton.isPressed;
            grab = false;
        }

        private bool CutTick()
        {
            var a = Saw.BladeStart;
            var b = Saw.BladeEnd;
            float r = Saw.BladeRadius;
            var plane = new Plane(Saw.BladeNormal, (a + b) * .5f);
            var throwDir = (Saw.ChainDirection + Vector3.up * .3f).normalized;
            bool cutting = false;
            bool gore = LocalAllowed;

            var rigs = GlobalPlayerManager.Instance?.ActiveRigs ?? VRRigCache.ActiveRigs;
            foreach (var rig in rigs)
            {
                if (!rig || rig == Rig || rig.isOfflineVRRig || rig.isLocal || !rig.gameObject.activeInHierarchy) continue;
                if (rig.Creator is Networking.GhostNetPlayer player)
                {
                    if (Networking.GhostPlayers.FindGhost(player.UserId)?.CanTakeDamage != true || !CanTargetGhostInRound(player.UserId)) continue;
                }
                else if (!CanTargetInRound(rig.Creator?.UserId)) continue;
                if (nextPlayerCut.TryGetValue(rig, out float next) && Time.time < next) { if (Touches(rig, a, b, r * 1.5f, out _)) cutting = true; continue; }
                if (!Touches(rig, a, b, r, out var part)) continue;
                cutting = true;
                nextPlayerCut[rig] = Time.time + .45f;
                CutPlayer(rig, part, plane, throwDir, gore);
            }

            int n = Physics.OverlapCapsuleNonAlloc(a, b, r, hits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i];
                if (!c || c.transform.IsChildOf(Rig.transform) || (GTPlayer.Instance && c.transform.IsChildOf(GTPlayer.Instance.transform))) continue;
                if (c.GetComponentInParent<VRRig>()) continue;
                var piece = c.GetComponentInParent<GibPiece>();
                if (piece)
                {
                    cutting = true;
                    if (gore) CutPiece(piece, plane, throwDir);
                    continue;
                }
                var npc = c.GetComponentInParent<GNPC>();
                if (npc)
                {
                    if (npc.IsDead) continue;
                    cutting = true;
                    if (Time.time >= nextNpcHit)
                    {
                        nextNpcHit = Time.time + .1f;
                        var point = c.ClosestPoint((a + b) * .5f);
                        RetroPlayerTargets.DamageTarget(npc.transform, 20f, GTHealth.DamageType.Slash, "Chainsaw monster", null);
                        if (npc.CanBleed) GoreFX.Droplets(point, throwDir, 10, .6f, 2.4f);
                    }
                    continue;
                }
                cutting = true;
                var rb = c.attachedRigidbody;
                if (rb && !rb.isKinematic && Time.time >= nextPropHit && PhysNetworking.TakeForGrab(rb))
                {
                    nextPropHit = Time.time + .05f;
                    rb.AddForceAtPosition(throwDir * 6f, c.ClosestPoint(b), ForceMode.Impulse);
                }
            }
            return cutting;
        }

        private enum Part { None, Head, Torso, UpperArmL, ForearmL, UpperArmR, ForearmR }

        private Transform[] Bones(VRRig rig)
        {
            if (armBones.TryGetValue(rig, out var bones) && bones != null && bones[0]) return bones;
            Transform Find(string name)
            {
                foreach (var t in rig.GetComponentsInChildren<Transform>(true))
                    if (t.name == name && !t.GetComponentInParent<Renderer>()) return t;
                return null;
            }
            bones = new[] { Find("body"), Find("upper_arm.L"), Find("forearm.L"), Find("upper_arm.R"), Find("forearm.R") };
            armBones[rig] = bones;
            return bones;
        }

        private static float SegmentDistance(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            float best = float.MaxValue;
            for (int i = 0; i <= 6; i++)
            {
                var p = Vector3.Lerp(c, d, i / 6f);
                var q = ClosestOnSegment(a, b, p);
                best = Mathf.Min(best, (p - q).sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }

        private static Vector3 ClosestOnSegment(Vector3 a, Vector3 b, Vector3 p)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return a + ab * t;
        }

        private bool Touches(VRRig rig, Vector3 a, Vector3 b, float r, out Part part)
        {
            float s = Mathf.Max(.2f, rig.scaleFactor);
            var bones = Bones(rig);
            float best = float.MaxValue;
            var found = Part.None;
            uint intact = GorillaGibber.Get(rig, false)?.IntactParts ?? GibParts.All;
            void Test(Part p, GibPart limb, Vector3 c, Vector3 d, float radius)
            {
                if (!GibParts.Has(intact, limb)) return;
                float dist = SegmentDistance(a, b, c, d) - radius;
                if (dist < r * .35f && dist < best) { best = dist; found = p; }
            }
            var head = rig.head?.rigTarget ? rig.head.rigTarget.position : rig.transform.position + Vector3.up * .3f * s;
            var body = bones[0] ? bones[0].position : rig.bodyTransform ? rig.bodyTransform.position : rig.transform.position;
            Test(Part.Head, GibPart.Head, head, head + rig.transform.up * .12f * s, .1f * s);
            Test(Part.Torso, GibPart.Torso, body + rig.transform.up * .14f * s, body - rig.transform.up * .14f * s, .13f * s);
            if (bones[1] && bones[2]) Test(Part.UpperArmL, GibPart.UpperArmL, bones[1].position, bones[2].position, .045f * s);
            if (bones[2] && rig.leftHandTransform) Test(Part.ForearmL, GibPart.ForearmL, bones[2].position, rig.leftHandTransform.position, .045f * s);
            if (bones[3] && bones[4]) Test(Part.UpperArmR, GibPart.UpperArmR, bones[3].position, bones[4].position, .045f * s);
            if (bones[4] && rig.rightHandTransform) Test(Part.ForearmR, GibPart.ForearmR, bones[4].position, rig.rightHandTransform.position, .045f * s);
            part = found;
            return part != Part.None;
        }

        private void CutPlayer(VRRig rig, Part part, Plane plane, Vector3 throwDir, bool gore)
        {
            var impulse = throwDir * 3.5f;
            float damage = 35f;
            if (gore)
            {
                switch (part)
                {
                    case Part.ForearmL: GorillaGibber.Cut(rig, GibCut.ForearmL, impulse); break;
                    case Part.ForearmR: GorillaGibber.Cut(rig, GibCut.ForearmR, impulse); break;
                    case Part.UpperArmL: GorillaGibber.Cut(rig, GibCut.ArmL, impulse); break;
                    case Part.UpperArmR: GorillaGibber.Cut(rig, GibCut.ArmR, impulse); break;
                    case Part.Head:
                        if (Mathf.Abs(Vector3.Dot(plane.normal, rig.transform.up)) > .6f) GorillaGibber.Cut(rig, GibCut.Head, impulse);
                        else GorillaGibber.Slice(rig, plane, impulse);
                        damage = 500f;
                        break;
                    default:
                        GorillaGibber.Slice(rig, plane, impulse);
                        damage = 500f;
                        break;
                }
            }
            else if (part is Part.Head or Part.Torso) damage = 500f;
            if (rig.Creator is { } victim)
            {
                if (BeTheMonster.Active is { InRound: true })
                {
                    if (!Networking.GhostPlayers.TryDamageLocal(victim.UserId, damage, "Chainsaw monster"))
                        Send("hit", victim.UserId + ";" + F(damage));
                }
                else PhysNetworking.SendNetwEvent("harmplayer", victim.UserId, damage.ToString(CultureInfo.InvariantCulture), "Chainsaw monster");
            }
            var at = rig.bodyTransform ? rig.bodyTransform.position : rig.transform.position;
            GoreFX.Droplets(at, throwDir, 24, .8f, 3f);
            Haptic(.9f, .12f);
        }

        private void CutPiece(GibPiece piece, Plane plane, Vector3 throwDir)
        {
            if (nextPieceCut.TryGetValue(piece, out float next) && Time.time < next) return;
            if (!piece.NetLocal)
            {
                if (!pieceClaims.ContainsKey(piece) && PhysNetworking.ClaimGib(piece)) pieceClaims[piece] = Time.time;
                return;
            }
            if (pieceClaims.TryGetValue(piece, out float claimed) && Time.time - claimed < .15f) return;
            pieceClaims.Remove(piece);
            if (sliceBudget < 1f) return;
            sliceBudget -= 1f;
            nextPieceCut[piece] = Time.time + .35f;
            var pieces = piece.Slice(plane, throwDir * 2.5f);
            foreach (var p in pieces) if (p) nextPieceCut[p] = Time.time + .35f;
            if (pieces.Count > 0)
            {
                GoreFX.Droplets(plane.ClosestPointOnPlane(piece.transform.position), throwDir, 14, .6f, 2.4f);
                Haptic(.6f, .08f);
            }
        }

        private void Haptic(float strength, float duration)
        {
            if (!IsLocal || Desktop || !GorillaTagger.Instance) return;
            GorillaTagger.Instance.StartVibration(false, strength, duration);
        }

        private static bool CanTargetInRound(string player) => BeTheMonster.Active is not { InRound: true } mode ||
            mode.CanChainsawHit(PhysNetworking.LocalNetworkId, player);

        private static bool CanTargetGhostInRound(string player) => BeTheMonster.Active is not { InRound: true } mode ||
            mode.CanChainsawHitGhost(PhysNetworking.LocalNetworkId, player);

        private void GrabTick(bool grab)
        {
            if (grab && !wasGrab && !held) TryGrab();
            if (!grab && wasGrab && held) Release(ThrowVelocity());
            wasGrab = grab;
            if (held && (!held.gameObject.activeInHierarchy || held.Creator == null || !CanTargetInRound(held.Creator.UserId))) Release(Vector3.zero);
        }

        private Vector3 ThrowVelocity()
        {
            var tracker = GTPlayer.Instance ? GTPlayer.Instance.GetHandVelocityTracker(true) : null;
            return tracker != null ? Vector3.ClampMagnitude(tracker.GetAverageVelocity(true), 20f) : Vector3.zero;
        }

        private void TryGrab()
        {
            var hand = Rig.leftHandTransform ? Rig.leftHandTransform.position : Rig.transform.position;
            float reach = .2f * CurrentScale;
            VRRig best = null;
            float bestDist = float.MaxValue;
            bool bestBody = true, bestLeft = false;
            foreach (var rig in VRRigCache.ActiveRigs)
            {
                if (!rig || rig == Rig || rig.isOfflineVRRig || rig.isLocal || rig.Creator == null || IsMonster(rig) || !CanTargetInRound(rig.Creator.UserId)) continue;
                float s = Mathf.Max(.2f, rig.scaleFactor);
                void Consider(Vector3 point, float radius, bool body, bool left)
                {
                    float d = Vector3.Distance(hand, point) - radius;
                    if (d < reach && d < bestDist) { bestDist = d; best = rig; bestBody = body; bestLeft = left; }
                }
                if (rig.bodyTransform) Consider(rig.bodyTransform.position, .15f * s, true, false);
                if (rig.leftHandTransform) Consider(rig.leftHandTransform.position, .05f * s, false, true);
                if (rig.rightHandTransform) Consider(rig.rightHandTransform.position, .05f * s, false, false);
            }
            if (!best) return;
            held = best;
            heldBody = bestBody;
            heldLeft = bestLeft;
            held.ApplyLocalGrabOverride(heldBody, heldLeft, Rig.leftHandHoldsPlayer ? Rig.leftHandHoldsPlayer.transform : Rig.leftHandTransform);
            Send("grab", held.Creator.UserId + ";" + (heldBody ? "b" : heldLeft ? "l" : "r") + ";1");
            Haptic(.5f, .08f);
            if (!Desktop && GorillaTagger.Instance) GorillaTagger.Instance.StartVibration(true, .5f, .08f);
        }

        private void Release(Vector3 velocity)
        {
            if (!held) return;
            var rig = held;
            held = null;
            if (rig.Creator != null) Send("drop", rig.Creator.UserId + ";" + Vec(velocity));
            rig.ClearLocalGrabOverride();
            rig.ApplyLocalTrajectoryOverride(velocity);
        }

        private static VRRig heldBy;
        private static float heldSince;

        private static void BeGrabbed(VRRig monster, bool body, bool left, bool withLeft)
        {
            var me = VRRig.LocalRig;
            if (!me || !GTPlayer.Instance || !monster) return;
            if (heldBy && heldBy != monster) BeDropped(heldBy, Vector3.zero);
            me.GrabbedByPlayer(monster, body, left, withLeft);
            heldBy = monster;
            heldSince = Time.time;
        }

        private static void BeDropped(VRRig monster, Vector3 velocity)
        {
            var me = VRRig.LocalRig;
            if (!me || heldBy != monster) return;
            heldBy = null;
            if (monster) me.DroppedByPlayer(monster, Vector3.ClampMagnitude(velocity, 20f));
            else ForceLetGo();
        }

        private static void ForceLetGo()
        {
            var player = GTPlayer.Instance;
            var me = VRRig.LocalRig;
            if (player && player.isClimbing && player.CurrentClimber) player.EndClimbing(player.CurrentClimber, false);
            if (me)
            {
                me.grabbedRopeIndex = -1;
                me.grabbedRopeOffset = Vector3.zero;
            }
        }

        private static void HeldWatchdog()
        {
            if (heldBy == null && !ReferenceEquals(heldBy, null))
            {
                heldBy = null;
                ForceLetGo();
                return;
            }
            if (!heldBy) return;
            var player = GTPlayer.Instance;
            bool stillOn = player && player.isClimbing &&
                           (player.CurrentClimbable == heldBy.leftHandHoldsPlayer || player.CurrentClimbable == heldBy.rightHandHoldsPlayer);
            if (!IsMonster(heldBy) || !heldBy.gameObject.activeInHierarchy || (!stillOn && Time.time - heldSince > 1f))
                BeDropped(heldBy, Vector3.zero);
        }

        private void LocalStep(bool left, float speed)
        {
            int i = left ? 0 : 1;
            if (Time.time < nextStep[i] || speed < .4f) return;
            nextStep[i] = Time.time + .2f;
            var hand = left ? Rig.leftHandTransform : Rig.rightHandTransform;
            var pos = hand ? hand.position : Rig.transform.position;
            float volume = Mathf.Clamp01(.45f + speed * .2f);
            PlayStep(pos, volume);
            Send("step", Vec(pos) + ";" + F(volume));
        }

        private static void PlayStep(Vector3 pos, float volume) =>
            MonsterAudio.Play(MonsterAudio.Pick("monster_step"), pos, volume, 3f, 80f, Random.Range(.9f, 1.04f));

        private void SendState()
        {
            if (!IsLocal) return;
            sentSaw = SawOn;
            sentCut = Cutting;
            nextState = Time.time + StateInterval;
            Send("state", (Leaving ? "0" : "1") + ";" + (SawOn ? "1" : "0") + ";" + (Cutting ? "1" : "0") + ";" + (roundForm ? "1" : "0"));
        }

        private static void Send(string action, string data) => PhysNetworking.SendMonsterPacket(action, data);

        internal static void Receive(string sender, string action, string data)
        {
            var rig = PhysNetworking.FindGibRig(sender);
            if (!rig) return;
            var f = (data ?? "").Split(';');
            monsters.TryGetValue(rig, out var m);
            switch (action)
            {
                case "state":
                    if (f.Length < 3) return;
                    if (f[0] == "1")
                    {
                        bool matchForm = f.Length > 3 && f[3] == "1";
                        var mode = BeTheMonster.Active;
                        if (matchForm ? mode?.AcceptsChainsawRig(sender) != true : mode is { InRound: true }) return;
                        if (!m || m.Leaving || m.roundForm != matchForm) m = Become(rig, false, matchForm);
                        if (!m) return;
                        m.lastHeard = Time.time;
                        m.SawOn = f[1] == "1";
                        m.Cutting = f[2] == "1";
                    }
                    else if (m && !m.Leaving) m.Leave();
                    break;
                case "step":
                    if (m && !m.Leaving && f.Length >= 2 && TryVec(f[0], out var pos) && TryF(f[1], out float vol) &&
                        (pos - rig.transform.position).sqrMagnitude < 25f)
                        PlayStep(pos, Mathf.Clamp01(vol));
                    break;
                case "hit":
                    if (f.Length == 2 && f[0] == PhysNetworking.LocalNetworkId && LocalAllowed && GTHealth.Instance &&
                        BeTheMonster.Active?.CanChainsawHit(sender, f[0]) == true && TryF(f[1], out var damage) && damage is > 0f and <= 500f)
                        GTHealth.Instance.Damage(damage, GTHealth.DamageType.Slash, "Chainsaw monster");
                    break;
                case "grab":
                    if (m && !m.Leaving && f.Length >= 3 && f[0] == PhysNetworking.LocalNetworkId && LocalAllowed &&
                        (BeTheMonster.Active is not { InRound: true } round || round.CanChainsawHit(sender, f[0])))
                        BeGrabbed(rig, f[1] == "b", f[1] == "l", f[2] == "1");
                    break;
                case "drop":
                    if (f.Length >= 2 && f[0] == PhysNetworking.LocalNetworkId && heldBy == rig)
                        BeDropped(rig, TryVec(f[1], out var v) ? v : Vector3.zero);
                    break;
            }
        }

        internal static void Tick() => HeldWatchdog();

        private static string F(float v) => v.ToString("F3", CultureInfo.InvariantCulture);
        private static string Vec(Vector3 v) => F(v.x) + "," + F(v.y) + "," + F(v.z);

        private static bool TryF(string s, out float v) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool TryVec(string s, out Vector3 v)
        {
            v = default;
            var p = (s ?? "").Split(',');
            if (p.Length != 3 || !TryF(p[0], out float x) || !TryF(p[1], out float y) || !TryF(p[2], out float z)) return false;
            v = new Vector3(x, y, z);
            return true;
        }

        public static void RegisterCommands(Action<string, Action<object[]>> register)
        {
            MonsterBundleAssets.Hook();
            register("monster", args =>
            {
                string mode = args.Length > 0 ? args[0]?.ToString()?.ToLowerInvariant() : "toggle";
                bool on = mode == "on" || mode == "1" || (mode != "off" && mode != "0" && (!Local || Local.Leaving));
                if (BeTheMonster.Active is { InRound: true })
                {
                    Log("Use Be The Monster's picker to choose the chainsaw monster during a match.");
                    return;
                }
                if (on)
                {
                    if (!LocalAllowed) { Log("The chainsaw monster only works in modded lobbies (or offline)."); return; }
                    if (Become(VRRig.LocalRig, true)) Log(Desktop
                        ? "You are the chainsaw monster (desktop test mode: left mouse runs the saw)."
                        : "You are the chainsaw monster: right trigger runs the saw, left trigger grabs.");
                }
                else if (Local)
                {
                    Local.Leave();
                    Log("You are no longer the chainsaw monster.");
                }
            });
        }

        private static void Log(string message)
        {
            if (GConsole.Instance) GConsole.Instance.Log(message);
            else GPhys.Log.Info(message);
        }

        [HarmonyPatch(typeof(SizeManager), nameof(SizeManager.InvokeFixedUpdate))]
        private static class MonsterSize
        {
            private static void Postfix(SizeManager __instance)
            {
                if (monsters.Count == 0) return;
                if (__instance.myType == SizeManager.SizeChangerType.LocalOffline)
                {
                    if (localEntry && __instance.targetPlayer) __instance.targetPlayer.SetScaleMultiplier(localEntry.CurrentScale);
                    return;
                }
                var rig = __instance.targetRig;
                if (!rig) return;
                if (monsters.TryGetValue(rig, out var m) && m) rig.ScaleMultiplier = m.CurrentScale;
                else if (localEntry && rig.Creator != null && rig.Creator.IsLocal) rig.ScaleMultiplier = localEntry.CurrentScale;
            }
        }

        [HarmonyPatch]
        private static class MonsterSteps
        {
            private static System.Reflection.MethodBase TargetMethod() => AccessTools.Method(typeof(VRRig), "SetHandEffectData");

            private static void Postfix(VRRig __instance, bool isDownTap, bool isLeftHand, float handTapSpeed)
            {
                if (!isDownTap || !__instance || !__instance.isOfflineVRRig) return;
                var m = Local;
                if (m && !m.Leaving) m.LocalStep(isLeftHand, handTapSpeed);
            }
        }

        [HarmonyPatch]
        private static class MonsterDesktopHands
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(GTPlayer.HandState), nameof(GTPlayer.HandState.FirstIteration));
                yield return AccessTools.Method(typeof(GTPlayer.HandState), nameof(GTPlayer.HandState.FinalizeHandPosition));
            }

            private static void Prefix(ref GTPlayer.HandState __instance, out bool __state)
            {
                __state = __instance.isHolding;
                var m = Local;
                if (!m || m.Leaving || !Desktop || !__instance.controllerTransform) return;
                m.PlaceDesktopHand(__instance.controllerTransform, __instance.isLeftHand);
                __instance.isHolding = true;
            }

            private static void Postfix(ref GTPlayer.HandState __instance, bool __state) => __instance.isHolding = __state;
        }

        private void PlaceDesktopHand(Transform controller, bool left)
        {
            var cam = GorillaTagger.Instance && GorillaTagger.Instance.mainCamera ? GorillaTagger.Instance.mainCamera.GetComponent<Camera>() : Camera.main;
            if (!cam) return;
            var ct = cam.transform;
            var up = Vector3.up;
            var fwd = Vector3.ProjectOnPlane(ct.forward, up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(ct.up, up);
            fwd.Normalize();
            var right = Vector3.Cross(up, fwd);
            float s = CurrentScale;
            if (left)
            {
                controller.position = ct.position + (-right * .44f - up * .5f + fwd * .05f) * s;
                controller.rotation = Quaternion.LookRotation(fwd, up) * Quaternion.Euler(0f, 0f, -55f);
            }
            else
            {
                float depth = Mathf.Lerp(.36f, .72f, sawExtend) * s;
                controller.position = cam.ViewportToWorldPoint(new Vector3(.8f, .2f, depth));
                controller.rotation = ct.rotation * Quaternion.Euler(Mathf.Lerp(12f, 4f, sawExtend), -12f, 0f);
            }
        }
    }

    internal static class MonsterBundleAssets
    {
        private static AssetBundle indexed;
        private static string modelPath;
        private static readonly Dictionary<string, string> sounds = new(StringComparer.OrdinalIgnoreCase);

        private static AssetBundle Bundle => Plugin.Instance != null ? Plugin.Instance.MonsterBundle : null;

        public static void Hook()
        {
            GoreHost.LoadClip = Sound;
            GoreHost.ClipNames = () => SoundNames("gore_");
            MonsterHost.LoadClip = Sound;
            MonsterHost.ClipNames = () => SoundNames("monster_");
            MonsterHost.LoadBaked = LoadBaked;
        }

        private static UnityEngine.Object[] LoadBaked(string container)
        {
            Index();
            return indexed && modelPath != null && Path.GetFileNameWithoutExtension(modelPath) == container
                ? indexed.LoadAssetWithSubAssets(modelPath) : null;
        }

        private static void Index()
        {
            var bundle = Bundle;
            if (!bundle || bundle == indexed) return;
            indexed = bundle;
            modelPath = null;
            sounds.Clear();
            foreach (var path in bundle.GetAllAssetNames())
            {
                string name = Path.GetFileNameWithoutExtension(path);
                if (path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) && name == MonsterBaked.Container)
                    modelPath = path;
                if (path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) &&
                    (path.Contains("/audio/") || path.Contains("/sounds/")))
                    sounds[name] = path;
            }
            if (modelPath == null)
                MonsterHost.Log?.Invoke("[Monster] The bethemonster bundle is missing chainsaw_monster.asset. Rebuild the bundle with the baked model.");
        }

        private static IEnumerable<string> SoundNames(string prefix)
        {
            Index();
            return sounds.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray();
        }

        private static AudioClip Sound(string name)
        {
            Index();
            return Bundle && sounds.TryGetValue(name, out var path) ? indexed.LoadAsset<AudioClip>(path) : null;
        }
    }

    public sealed class Chainsaw : MonoBehaviour
    {
        public bool Running { get; set; }
        public bool Cutting { get; set; }
        public float Throttle { get; private set; }
        public bool Deployed => Running && bar && deployment >= 1f;

        public Vector3 BladeStart => bar ? bar.TransformPoint(model.BladeStart) : transform.position;
        public Vector3 BladeEnd => bar ? bar.TransformPoint(model.BladeEnd) : transform.position;
        public float BladeRadius => bar ? bar.TransformVector(Vector3.forward * model.BladeRadius).magnitude : 0f;
        public Vector3 BladeNormal => bar ? bar.right : transform.right;
        public Vector3 ChainDirection => bar ? bar.up : transform.forward;

        private static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");
        private static readonly int MainTexST = Shader.PropertyToID("_MainTex_ST");
        private MonsterModel model;
        private Transform pieces, bar, sprocket;
        private MeshRenderer chain;
        private MaterialPropertyBlock chainProperties;
        private Quaternion sprocketRest;
        private float deployment, chainOffset, sprocketAngle, startedAt;
        private bool poseExtending;
        private AudioSource idle, run, cut, oneShots;
        private bool wasRunning, engineOn;

        public static Chainsaw Create(Transform grip, int layer)
        {
            var go = new GameObject("Monster chainsaw") { layer = layer };
            go.transform.SetParent(grip, false);
            var saw = go.AddComponent<Chainsaw>();
            saw.idle = MonsterAudio.Source(go, 1.2f, 30f, true);
            saw.run = MonsterAudio.Source(go, 1.6f, 45f, true);
            saw.cut = MonsterAudio.Source(go, 1.4f, 40f, true);
            saw.oneShots = MonsterAudio.Source(go, 1.6f, 45f, false);
            saw.idle.volume = saw.run.volume = saw.cut.volume = 0f;
            saw.AttachLoops();
            return saw;
        }

        internal void AttachModel(MonsterModel baked, Transform bone, Matrix4x4 bind)
        {
            transform.SetParent(bone, false);
            transform.localPosition = bind.MultiplyPoint3x4(Vector3.zero);
            transform.localRotation = Quaternion.LookRotation(bind.MultiplyVector(Vector3.forward), bind.MultiplyVector(Vector3.up));
            transform.localScale = Vector3.one * bind.MultiplyVector(Vector3.right).magnitude;
            if (pieces && model == baked) return;
            if (pieces) Destroy(pieces.gameObject);
            model = baked;
            bar = sprocket = null;
            chain = null;
            pieces = new GameObject("Saw pieces") { layer = gameObject.layer }.transform;
            pieces.SetParent(transform, false);

            var transforms = new Dictionary<string, Transform>();
            foreach (var piece in model.SawPieces)
            {
                var go = new GameObject(piece.Name) { layer = gameObject.layer };
                transforms.Add(piece.Name, go.transform);
                go.AddComponent<MeshFilter>().sharedMesh = piece.Mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                var materials = new Material[piece.Roles.Length];
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = piece.Roles[i] == "chain" ? model.Chain : model.Material;
                renderer.sharedMaterials = materials;
                if (piece.Name == "Chain") chain = renderer;
            }
            foreach (var piece in model.SawPieces)
            {
                var pieceTransform = transforms[piece.Name];
                pieceTransform.SetParent(piece.Parent.Length == 0 ? pieces : transforms[piece.Parent], false);
                pieceTransform.SetLocalPositionAndRotation(piece.Position, piece.Rotation);
            }
            transforms.TryGetValue("Bar", out bar);
            if (transforms.TryGetValue("Sprocket", out sprocket)) sprocketRest = sprocket.localRotation;
            chainProperties = new MaterialPropertyBlock();
            model.Deploy.SampleAnimation(pieces.gameObject, deployment * model.Deploy.length);
        }

        private void AttachLoops()
        {
            void Attach(AudioSource source, string clip)
            {
                if (source.clip) return;
                source.clip = MonsterAudio.Clip(clip);
                if (source.clip) source.Play();
            }
            Attach(idle, "monster_saw_idle");
            Attach(run, "monster_saw_run");
            Attach(cut, "monster_saw_cut");
        }

        public void StartEngine(bool withPull)
        {
            if (engineOn) return;
            engineOn = true;
            startedAt = Time.time + (withPull ? 1.9f : 0f);
            if (withPull) PlayOneShot("monster_saw_start", .9f);
        }

        public void StopEngineAt(Vector3 position)
        {
            if (!engineOn) return;
            MonsterAudio.Play(MonsterAudio.Clip("monster_saw_stop"), position, .8f, 1.5f, 40f);
        }

        private void PlayOneShot(string clip, float volume)
        {
            var c = MonsterAudio.Clip(clip);
            if (!c) return;
            oneShots.pitch = Random.Range(.97f, 1.03f);
            oneShots.PlayOneShot(c, Mathf.Clamp01(volume * MonsterHost.Volume()));
        }

        internal void PoseForFilm(bool running, float sinceSwitch, float runSeconds)
        {
            Running = running;
            Throttle = running ? 1f : 0f;
            if (!pieces || model == null) return;
            var action = running ? model.Deploy : model.Retract;
            float length = action != null ? action.length : 0f;
            float progress = length > 0f ? Mathf.Clamp01(sinceSwitch / length) : 1f;
            deployment = running ? progress : 1f - progress;
            poseExtending = running;
            if (action != null) action.SampleAnimation(pieces.gameObject, progress * length);
            float travel = runSeconds * 1.2f;
            if (chain)
            {
                chainOffset = Mathf.Repeat(-travel * model.ChainRepeats, 1f);
                var st = new Vector4(1f, 1f, chainOffset, 0f);
                chainProperties.SetVector(BaseMapST, st);
                chainProperties.SetVector(MainTexST, st);
                chain.SetPropertyBlock(chainProperties);
            }
            if (sprocket && model.SprocketRadius > 0f)
            {
                sprocketAngle = Mathf.Repeat(travel / model.SprocketRadius * Mathf.Rad2Deg, 360f);
                sprocket.localRotation = sprocketRest * Quaternion.AngleAxis(sprocketAngle, Vector3.right);
            }
        }

        private void Update()
        {
            if (!idle.clip || !run.clip || !cut.clip) AttachLoops();
            float dt = Time.deltaTime;
            bool live = engineOn && Time.time >= startedAt;
            bool running = live && Running;
            if (running != wasRunning && live)
            {
                PlayOneShot(running ? "monster_saw_revup" : "monster_saw_revdown", running ? .85f : .7f);
                wasRunning = running;
            }
            Throttle = Mathf.MoveTowards(Throttle, running ? 1f : 0f, dt * (running ? 3.2f : 1.6f));
            float bog = running && Cutting ? 1f : 0f;

            float master = MonsterHost.Volume();
            float targetIdle = live ? Mathf.Lerp(.42f, .05f, Throttle) : 0f;
            float targetRun = live ? Throttle * Throttle : 0f;
            idle.volume = Mathf.MoveTowards(idle.volume, targetIdle * master, dt * 2f);
            run.volume = Mathf.MoveTowards(run.volume, targetRun * master, dt * 4f);
            cut.volume = Mathf.MoveTowards(cut.volume, bog * .95f * master, dt * (bog > 0f ? 10f : 3f));
            float wobble = Mathf.PerlinNoise(Time.time * 3.1f, 0.37f) - .5f;
            run.pitch = Mathf.Lerp(.86f, 1f, Throttle) - bog * .07f + wobble * .04f;
            idle.pitch = 1f + wobble * .03f;

            if (!pieces) return;
            if (running != poseExtending || (running ? deployment < 1f : deployment > 0f))
            {
                poseExtending = running;
                var action = running ? model.Deploy : model.Retract;
                deployment = Mathf.MoveTowards(deployment, running ? 1f : 0f, dt / action.length);
                action.SampleAnimation(pieces.gameObject, (running ? deployment : 1f - deployment) * action.length);
            }
            if (!running) return;
            float travel = dt * Throttle * (bog > 0f ? .7f : 1.2f);
            if (chain)
            {
                chainOffset = Mathf.Repeat(chainOffset - travel * model.ChainRepeats, 1f);
                var st = new Vector4(1f, 1f, chainOffset, 0f);
                chainProperties.SetVector(BaseMapST, st);
                chainProperties.SetVector(MainTexST, st);
                chain.SetPropertyBlock(chainProperties);
            }
            if (sprocket && model.SprocketRadius > 0f)
            {
                sprocketAngle = Mathf.Repeat(sprocketAngle + travel / model.SprocketRadius * Mathf.Rad2Deg, 360f);
                sprocket.localRotation = sprocketRest * Quaternion.AngleAxis(sprocketAngle, Vector3.right);
            }
        }
    }

    public sealed class MonsterModel
    {
        public const string MeshName = "Chainsaw monster", AlbedoName = "Chainsaw monster albedo", NormalName = "Chainsaw monster normal",
            RigName = "Chainsaw monster rig";

        public const string ChainTextureName = "Chainsaw chain albedo";
        public const string DeployName = "Saw deploy", RetractName = "Saw retract";

        public static string PieceMeshName(string piece) => piece switch
        {
            "Palm" => "Chainsaw body",
            "Chain" => "Chainsaw chain",
            _ => "Chainsaw " + piece
        };

        internal sealed class SawPiece
        {
            public string Name, Parent;
            public Vector3 Position;
            public Quaternion Rotation;
            public Mesh Mesh;
            public string[] Roles;
        }

        internal string[] Roles { get; private set; } = Array.Empty<string>();
        internal List<SawPiece> SawPieces { get; } = new();
        internal int SawBone { get; private set; }
        internal Vector3 BladeStart { get; private set; }
        internal Vector3 BladeEnd { get; private set; }
        internal float BladeRadius { get; private set; }
        internal float ChainRepeats { get; private set; }
        internal float SprocketRadius { get; private set; }
        internal AnimationClip Deploy { get; private set; }
        internal AnimationClip Retract { get; private set; }
        internal Material Blood { get; private set; }
        internal Material Chain { get; private set; }
        internal float Slim { get; private set; } = .85f;
        internal float TorsoZ { get; private set; } = -.046f;
        internal float CutWeight { get; private set; } = .5f;
        internal float CutHeadWeight { get; private set; } = .99f;
        internal float CutMinZ { get; private set; } = .03f;
        internal Vector2[] CutOutline { get; private set; } = Array.Empty<Vector2>();

        public Mesh Mesh { get; private set; }
        public Material Material { get; private set; }
        public Matrix4x4[] BindPoses { get; private set; }
        public string[] BoneNames { get; private set; } = Array.Empty<string>();
        public int HeadBone { get; private set; } = -1;
        public Vector3 FacePoint { get; private set; }
        public Vector4[] Eyes { get; private set; } = Array.Empty<Vector4>();

        private static MonsterModel loaded;

        public static MonsterModel Load()
        {
            if (loaded != null && loaded.Mesh) return loaded;
            var mesh = MonsterBaked.Get<Mesh>(MeshName);
            var albedo = MonsterBaked.Get<Texture2D>(AlbedoName);
            var rig = MonsterBaked.Get<TextAsset>(RigName);
            if (!mesh || !albedo || !rig) return null;
            var model = new MonsterModel { Mesh = mesh, BindPoses = mesh.bindposes };
            string saw = null;
            var eyes = new List<Vector4>();
            float F(string v) => float.Parse(v, CultureInfo.InvariantCulture);
            foreach (var raw in rig.text.Split('\n'))
            {
                var line = raw.Trim();
                int space = line.IndexOf(' ');
                if (space < 0) continue;
                string key = line.Substring(0, space), rest = line.Substring(space + 1);
                var v = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                switch (key)
                {
                    case "bones": model.BoneNames = Array.ConvertAll(rest.Split('|'), BoneKey); break;
                    case "roles": model.Roles = rest.Split('|'); break;
                    case "saw": saw = BoneKey(rest); break;
                    case "blade":
                        model.BladeStart = new Vector3(F(v[0]), F(v[1]), F(v[2]));
                        model.BladeEnd = new Vector3(F(v[3]), F(v[4]), F(v[5]));
                        model.BladeRadius = F(v[6]);
                        break;
                    case "chain": model.ChainRepeats = F(v[0]); break;
                    case "sprocket": model.SprocketRadius = F(v[0]); break;
                    case "slim": model.Slim = F(v[0]); model.TorsoZ = F(v[1]); break;
                    case "cutweight": model.CutWeight = F(v[0]); break;
                    case "cuthead": model.CutHeadWeight = F(v[0]); model.CutMinZ = F(v[1]); break;
                    case "cut":
                        model.CutOutline = new Vector2[v.Length / 2];
                        for (int i = 0; i < model.CutOutline.Length; i++)
                            model.CutOutline[i] = new Vector2(F(v[2 * i]), F(v[2 * i + 1]));
                        break;
                    case "piece":
                        var p = rest.Split('|');
                        model.SawPieces.Add(new SawPiece
                        {
                            Name = p[0], Parent = p[1],
                            Position = new Vector3(F(p[2]), F(p[3]), F(p[4])),
                            Rotation = new Quaternion(F(p[5]), F(p[6]), F(p[7]), F(p[8])),
                            Mesh = MonsterBaked.Get<Mesh>(PieceMeshName(p[0])),
                            Roles = p[9..]
                        });
                        break;
                    case "head": model.HeadBone = int.Parse(rest, CultureInfo.InvariantCulture); break;
                    case "face": model.FacePoint = new Vector3(F(v[0]), F(v[1]), F(v[2])); break;
                    case "eye": eyes.Add(new Vector4(F(v[0]), F(v[1]), F(v[2]), F(v[3]))); break;
                }
            }
            model.Eyes = eyes.ToArray();
            if (model.BoneNames.Length != model.BindPoses.Length || model.HeadBone < 0 || model.HeadBone >= model.BoneNames.Length)
            {
                MonsterHost.Log?.Invoke("[Monster] The baked monster's rig description does not match its mesh.");
                return null;
            }
            model.SawBone = Array.IndexOf(model.BoneNames, saw);
            model.Deploy = MonsterBaked.Get<AnimationClip>(DeployName);
            model.Retract = MonsterBaked.Get<AnimationClip>(RetractName);
            var chain = MonsterBaked.Get<Texture2D>(ChainTextureName);
            if (model.SawBone < 0 || model.Roles.Length != mesh.subMeshCount || !model.Deploy || !model.Retract || !chain ||
                model.SawPieces.Exists(piece => !piece.Mesh || piece.Mesh.subMeshCount != piece.Roles.Length))
                return null;
            model.Material = MonsterMaterials.Lit(MeshName, albedo, Color.white, .5f);
            model.Chain = Cutout("Chainsaw chain", chain, .35f);
            model.Blood = Cutout("Chainsaw monster blood", albedo, .45f);
            MonsterHost.Log?.Invoke($"[Monster] Loaded the baked monster: {mesh.vertexCount} vertices, {albedo.width}px textures.");
            return loaded = model;
        }

        private static Material Cutout(string name, Texture2D texture, float smoothness)
        {
            var material = MonsterMaterials.Lit(name, texture, Color.white, smoothness);
            if (material.HasProperty("_AlphaClip")) material.SetFloat("_AlphaClip", 1f);
            if (material.HasProperty("_Mode")) material.SetFloat("_Mode", 1f);
            if (material.HasProperty("_Cutoff")) material.SetFloat("_Cutoff", .5f);
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            return material;
        }

        public Transform[] MapBones(Transform[] source)
        {
            if (source == null) return null;
            var byName = new Dictionary<string, Transform>();
            foreach (var t in source)
                if (t)
                    byName[BoneKey(t.name)] = t;
            var bones = new Transform[BoneNames.Length];
            for (int i = 0; i < bones.Length; i++)
                if (!byName.TryGetValue(BoneNames[i], out bones[i]))
                {
                    MonsterHost.Log?.Invoke($"[Monster] The rig has no bone {BoneNames[i]}; showing the plain body.");
                    return null;
                }
            return bones;
        }

        public static string BoneKey(string name) => (name ?? "").ToLowerInvariant().Replace("_new", "").Trim();

        public static Material Plain => plain ? plain : plain = MonsterMaterials.Lit("Chainsaw monster (plain)", null, new Color(.16f, .15f, .15f), .2f);

        private static Material plain;
    }

    internal static class MonsterBody
    {
        public static Mesh Copy(SkinnedMeshRenderer body, MonsterModel model)
        {
            var mesh = body.sharedMesh;
            if (!mesh || !mesh.isReadable) return null;
            var positions = mesh.vertices;
            var normals = mesh.normals;
            var weights = mesh.boneWeights;
            if (weights.Length != positions.Length) return null;
            var bind = mesh.bindposes;
            var bones = Array.ConvertAll(body.bones, bone => MonsterModel.BoneKey(bone ? bone.name : null));
            if (bind.Length != bones.Length) return null;
            var joint = Array.ConvertAll(bind, pose => pose.inverse.MultiplyPoint3x4(Vector3.zero));
            var axes = new Vector3[bones.Length];
            var arm = new bool[bones.Length];
            var gone = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                string name = bones[i];
                gone[i] = name == "forearm.r" || name == "hand.r" || (name.EndsWith(".r", StringComparison.Ordinal) &&
                    (name.StartsWith("palm.", StringComparison.Ordinal) || name.StartsWith("f_", StringComparison.Ordinal) ||
                     name.StartsWith("thumb.", StringComparison.Ordinal)));
                string child = name.StartsWith("upper_arm.", StringComparison.Ordinal) ? "forearm." + name[name.Length - 1] :
                    name.StartsWith("forearm.", StringComparison.Ordinal) ? "hand." + name[name.Length - 1] : null;
                int index = child == null ? -1 : Array.IndexOf(bones, child);
                if (index < 0) continue;
                axes[i] = (joint[index] - joint[i]).normalized;
                arm[i] = axes[i].sqrMagnitude > 0f;
            }

            var result = UnityEngine.Object.Instantiate(mesh);
            result.name = "Monster trimmed body";
            var slimmed = new Vector3[positions.Length];
            var newNormals = normals.Length == positions.Length ? new Vector3[positions.Length] : null;
            var removedWeight = new float[positions.Length];
            var cutsFace = new bool[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                var w = weights[i];
                var p = positions[i];
                var n = newNormals != null ? normals[i] : Vector3.zero;
                Vector3 position = Vector3.zero, normal = Vector3.zero;
                float total = 0f, headWeight = 0f, cutWeight = 0f;
                Accumulate(w.boneIndex0, w.weight0);
                Accumulate(w.boneIndex1, w.weight1);
                Accumulate(w.boneIndex2, w.weight2);
                Accumulate(w.boneIndex3, w.weight3);
                slimmed[i] = total > 0f ? position / total : p;
                if (newNormals != null) newNormals[i] = total > 0f ? normal.normalized : n;
                removedWeight[i] = cutWeight;
                cutsFace[i] = headWeight >= model.CutHeadWeight && p.z >= model.CutMinZ;

                void Accumulate(int bone, float weight)
                {
                    if (weight <= 0f) return;
                    if (gone[bone]) cutWeight += weight;
                    if (bones[bone] == "head") headWeight += weight;
                    var point = p;
                    var direction = n;
                    if (bones[bone] == "body")
                    {
                        point.x *= model.Slim;
                        point.z = model.TorsoZ + (point.z - model.TorsoZ) * model.Slim;
                        direction.x /= model.Slim;
                        direction.z /= model.Slim;
                    }
                    else if (arm[bone])
                    {
                        var axis = axes[bone];
                        var centre = joint[bone] + axis * Vector3.Dot(p - joint[bone], axis);
                        var along = axis * Vector3.Dot(n, axis);
                        point = centre + (p - centre) * model.Slim;
                        direction = along + (n - along) / model.Slim;
                    }
                    position += point * weight;
                    normal += direction * weight;
                    total += weight;
                }
            }
            result.vertices = slimmed;
            if (newNormals != null) result.normals = newNormals;
            Trim(result, (a, b, c) =>
                (removedWeight[a] + removedWeight[b] + removedWeight[c]) / 3f > model.CutWeight ||
                (cutsFace[a] && cutsFace[b] && cutsFace[c] && Intersects(positions[a], positions[b], positions[c], model.CutOutline)));
            return result;
        }

        public static Mesh CopyFace(Mesh mesh, Matrix4x4 faceToBind, Vector2[] outline)
        {
            if (!mesh || !mesh.isReadable || outline.Length < 3) return null;
            var positions = Array.ConvertAll(mesh.vertices, p => faceToBind.MultiplyPoint3x4(p));
            var result = UnityEngine.Object.Instantiate(mesh);
            result.name = "Monster trimmed face";
            Trim(result, (a, b, c) => Contains((positions[a] + positions[b] + positions[c]) / 3f, outline));
            return result;
        }

        private static void Trim(Mesh mesh, Func<int, int, int, bool> remove)
        {
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
                int[] indices = mesh.GetTriangles(sub);
                var kept = new List<int>(indices.Length);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                    if (remove(a, b, c)) continue;
                    kept.Add(a);
                    kept.Add(b);
                    kept.Add(c);
                }
                mesh.SetTriangles(kept, sub, false);
            }
            mesh.RecalculateBounds();
        }

        private static bool Contains(Vector2 point, Vector2[] outline)
        {
            bool inside = false;
            for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
            {
                var a = outline[i];
                var b = outline[j];
                if ((a.y > point.y) != (b.y > point.y) && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        private static bool Intersects(Vector2 a, Vector2 b, Vector2 c, Vector2[] outline)
        {
            if (Contains(a, outline) || Contains(b, outline) || Contains(c, outline)) return true;
            float area = Cross(a, b, c);
            for (int i = 0; i < outline.Length; i++)
            {
                var p = outline[i];
                var q = outline[(i + 1) % outline.Length];
                float ab = Cross(a, b, p), bc = Cross(b, c, p), ca = Cross(c, a, p);
                if ((area > 0f && ab >= 0f && bc >= 0f && ca >= 0f) ||
                    (area < 0f && ab <= 0f && bc <= 0f && ca <= 0f) ||
                    Crosses(a, b, p, q) || Crosses(b, c, p, q) || Crosses(c, a, p, q))
                    return true;
            }
            return false;
        }

        private static float Cross(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);

        private static bool Crosses(Vector2 a, Vector2 b, Vector2 p, Vector2 q) =>
            (Cross(a, b, p) > 0f) != (Cross(a, b, q) > 0f) && (Cross(p, q, a) > 0f) != (Cross(p, q, b) > 0f);
    }

    public sealed class MonsterLook : MonoBehaviour
    {
        public SkinnedMeshRenderer Body { get; private set; }
        public Chainsaw Saw { get; private set; }
        public Transform Face { get; private set; }
        public Transform[] Eyes { get; private set; } = Array.Empty<Transform>();
        public MonsterModel Model { get; private set; }

        private SkinnedMeshRenderer skin, bodyCopy;
        private Renderer face, faceCopy;
        private Mesh bodyMesh, faceMesh;
        private Transform head;
        private Transform grip;
        private readonly Dictionary<Renderer, bool> hidden = new();

        public static MonsterLook Apply(GameObject host, SkinnedMeshRenderer body, Renderer face, Transform head, Transform grip,
            IEnumerable<Renderer> alsoHide = null)
        {
            var look = host.AddComponent<MonsterLook>();
            look.Dress(body, face, head, grip, alsoHide);
            return look;
        }

        private void Dress(SkinnedMeshRenderer body, Renderer faceRenderer, Transform headBone, Transform grip, IEnumerable<Renderer> alsoHide)
        {
            Body = body;
            face = faceRenderer;
            head = headBone;
            this.grip = grip;
            if (grip) Saw = Chainsaw.Create(grip, body ? body.gameObject.layer : grip.gameObject.layer);
            if (body) SwapBody(body);
            if (face) Hide(face);
            if (alsoHide != null) foreach (var r in alsoHide) if (r) Hide(r);
        }

        private void Hide(Renderer r)
        {
            if (!r || hidden.ContainsKey(r) || r == skin || r == bodyCopy || r == faceCopy) return;
            hidden[r] = r.forceRenderingOff;
            r.forceRenderingOff = true;
        }

        public void HideRenderer(Renderer r) => Hide(r);

        public void HideAll(IEnumerable<Renderer> renderers)
        {
            if (renderers == null) return;
            foreach (var r in renderers) Hide(r);
        }

        public void SetBody(SkinnedMeshRenderer body)
        {
            if (!body || body == Body) return;
            if (Body && hidden.TryGetValue(Body, out bool was)) { Body.forceRenderingOff = was; hidden.Remove(Body); }
            DestroySkinCopies();
            if (Face) Destroy(Face.gameObject);
            foreach (var eye in Eyes) if (eye) Destroy(eye.gameObject);
            Eyes = Array.Empty<Transform>();
            Model = null;
            nextTry = 0f;
            Body = body;
            SwapBody(body);
        }

        private void SwapBody(SkinnedMeshRenderer body)
        {
            var go = new GameObject("Monster skin") { layer = body.gameObject.layer };
            go.transform.SetParent(body.transform.parent, false);
            go.transform.SetLocalPositionAndRotation(body.transform.localPosition, body.transform.localRotation);
            go.transform.localScale = body.transform.localScale;
            skin = go.AddComponent<SkinnedMeshRenderer>();
            skin.bones = body.bones;
            skin.rootBone = body.rootBone;
            skin.sharedMesh = body.sharedMesh;
            skin.localBounds = body.localBounds;
            skin.updateWhenOffscreen = true;
            skin.shadowCastingMode = body.shadowCastingMode;
            skin.quality = SkinQuality.Bone4;
            var mats = new Material[Mathf.Max(1, body.sharedMesh ? body.sharedMesh.subMeshCount : 1)];
            for (int i = 0; i < mats.Length; i++) mats[i] = MonsterModel.Plain;
            skin.sharedMaterials = mats;
            Hide(body);
            Refresh();
        }

        private float nextTry;

        internal void RefreshNow() => Refresh();

        private void Refresh()
        {
            if (!skin || Model != null || Time.unscaledTime < nextTry) return;
            nextTry = Time.unscaledTime + 1f;
            var model = MonsterModel.Load();
            var bones = model?.MapBones(Body ? Body.bones : null);
            if (bones == null) return;
            Model = model;
            skin.sharedMesh = model.Mesh;
            skin.bones = bones;
            var headBone = bones[model.HeadBone] ? bones[model.HeadBone] : head;
            var headBind = model.BindPoses[model.HeadBone];
            bodyMesh = MonsterBody.Copy(Body, model);
            if (bodyMesh) bodyCopy = CopySkin(Body, bodyMesh, "Monster gorilla body");
            else MonsterHost.Log?.Invoke("[Monster] The source body mesh could not be trimmed.");
            CopyFace(headBone, headBind, model.CutOutline);
            UpdateSkinMaterials();
            BuildFace(headBone, headBind);
            if (!Saw) Saw = Chainsaw.Create(grip ? grip : bones[model.SawBone], skin.gameObject.layer);
            Saw.AttachModel(model, bones[model.SawBone], model.BindPoses[model.SawBone]);
        }

        private static Transform CopyTransform(Renderer source, string name)
        {
            var copy = new GameObject(name) { layer = source.gameObject.layer }.transform;
            copy.SetParent(source.transform.parent, false);
            copy.SetLocalPositionAndRotation(source.transform.localPosition, source.transform.localRotation);
            copy.localScale = source.transform.localScale;
            return copy;
        }

        private static SkinnedMeshRenderer CopySkin(SkinnedMeshRenderer source, Mesh mesh, string name)
        {
            var copy = CopyTransform(source, name).gameObject.AddComponent<SkinnedMeshRenderer>();
            copy.sharedMesh = mesh;
            copy.bones = source.bones;
            copy.rootBone = source.rootBone;
            copy.localBounds = source.localBounds;
            copy.updateWhenOffscreen = true;
            copy.quality = SkinQuality.Bone4;
            copy.shadowCastingMode = source.shadowCastingMode;
            return copy;
        }

        private void CopyFace(Transform headBone, Matrix4x4 headBind, Vector2[] outline)
        {
            if (!face) return;
            var smr = face as SkinnedMeshRenderer;
            var filter = face.GetComponent<MeshFilter>();
            var mesh = smr ? smr.sharedMesh : filter ? filter.sharedMesh : null;
            var faceToBind = headBind.inverse * headBone.worldToLocalMatrix * face.transform.localToWorldMatrix;
            faceMesh = MonsterBody.CopyFace(mesh, faceToBind, outline);
            if (!faceMesh) return;
            if (smr)
                faceCopy = CopySkin(smr, faceMesh, "Monster gorilla face");
            else
            {
                var go = CopyTransform(face, "Monster gorilla face").gameObject;
                go.AddComponent<MeshFilter>().sharedMesh = faceMesh;
                faceCopy = go.AddComponent<MeshRenderer>();
                faceCopy.shadowCastingMode = face.shadowCastingMode;
            }
        }

        private void UpdateSkinMaterials()
        {
            var sourceBodyMaterials = Body.sharedMaterials;
            var sourceFaceMaterials = face ? face.sharedMaterials : Array.Empty<Material>();
            if (bodyCopy) bodyCopy.sharedMaterials = sourceBodyMaterials;
            if (faceCopy) faceCopy.sharedMaterials = sourceFaceMaterials;
            var bodyMaterial = sourceBodyMaterials.Length > 0 ? sourceBodyMaterials[0] : MonsterModel.Plain;
            var faceMaterial = sourceBodyMaterials.Length > 1 ? sourceBodyMaterials[^1] : bodyMaterial;
            var materials = new Material[Model.Roles.Length];
            for (int i = 0; i < materials.Length; i++)
                materials[i] = Model.Roles[i] switch
                {
                    "blood" => Model.Blood,
                    "skin_body" => bodyMaterial,
                    "skin_face" => faceMaterial,
                    _ => Model.Material
                };
            skin.sharedMaterials = materials;
        }

        private void DestroySkinCopies()
        {
            if (skin) Destroy(skin.gameObject);
            if (bodyCopy) Destroy(bodyCopy.gameObject);
            if (faceCopy) Destroy(faceCopy.gameObject);
            if (bodyMesh) Destroy(bodyMesh);
            if (faceMesh) Destroy(faceMesh);
            skin = bodyCopy = null;
            faceCopy = null;
            bodyMesh = faceMesh = null;
        }

        private void BuildFace(Transform bone, Matrix4x4 bind)
        {
            if (!bone) return;
            Face = new GameObject("Monster face") { layer = skin.gameObject.layer }.transform;
            Face.SetParent(bone, false);
            Face.localPosition = bind.MultiplyPoint3x4(Model.FacePoint);
            Face.localRotation = Quaternion.LookRotation(bind.MultiplyVector(Vector3.forward), bind.MultiplyVector(Vector3.up));
            float scale = bind.MultiplyVector(Vector3.right).magnitude;
            Eyes = new Transform[Model.Eyes.Length];
            for (int i = 0; i < Eyes.Length; i++)
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                var col = eye.GetComponent<Collider>();
                if (col) Destroy(col);
                eye.name = "Monster optic";
                eye.layer = skin.gameObject.layer;
                var t = eye.transform;
                t.SetParent(bone, false);
                var e = Model.Eyes[i];
                t.localPosition = bind.MultiplyPoint3x4(new Vector3(e.x, e.y, e.z));
                t.localScale = Vector3.one * (e.w * 2f * scale);
                var r = eye.GetComponent<MeshRenderer>();
                r.sharedMaterial = OpticMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Eyes[i] = t;
            }
        }

        private static Material opticMaterial;
        private static Material OpticMaterial => opticMaterial ? opticMaterial : opticMaterial = MonsterMaterials.Unlit("Monster optic", new Color(1f, .16f, .08f));

        private void LateUpdate()
        {
            Refresh();
            foreach (var r in hidden.Keys) if (r && !r.forceRenderingOff) r.forceRenderingOff = true;
        }

        public void Undress()
        {
            foreach (var pair in hidden) if (pair.Key) pair.Key.forceRenderingOff = pair.Value;
            hidden.Clear();
            DestroySkinCopies();
            if (Face) Destroy(Face.gameObject);
            foreach (var eye in Eyes) if (eye) Destroy(eye.gameObject);
            if (Saw) Destroy(Saw.gameObject);
            Destroy(this);
        }

        private void OnDestroy()
        {
            foreach (var pair in hidden) if (pair.Key) pair.Key.forceRenderingOff = pair.Value;
            hidden.Clear();
            DestroySkinCopies();
            if (Face) Destroy(Face.gameObject);
            foreach (var eye in Eyes) if (eye) Destroy(eye.gameObject);
            if (Saw) Destroy(Saw.gameObject);
        }
    }

    public static class MonsterAudio
    {
        private static readonly Dictionary<string, AudioClip> clips = new();
        private static readonly Dictionary<string, int> variants = new();
        private static readonly Dictionary<string, int> last = new();
        private static readonly HashSet<string> reported = new();

        public static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var clip) && clip) return clip;
            clip = null;
            try { clip = MonsterHost.LoadClip?.Invoke(name); }
            catch (Exception ex) { MonsterHost.Log?.Invoke($"[Monster] Could not load sound {name}: {ex.Message}"); }
            if (clip) clips[name] = clip;
            else if (reported.Add(name)) MonsterHost.Log?.Invoke($"[Monster] Sound {name} is not available (yet).");
            return clip;
        }

        public static AudioClip Pick(string group)
        {
            if (!variants.TryGetValue(group, out int count) || count == 0)
            {
                count = 0;
                foreach (var name in MonsterHost.ClipNames?.Invoke() ?? Array.Empty<string>())
                    if (name.StartsWith(group + "_", StringComparison.OrdinalIgnoreCase) && int.TryParse(name.Substring(group.Length + 1), out int n))
                        count = Math.Max(count, n);
                variants[group] = count;
            }
            if (count == 0) return Clip(group);
            int pick = Random.Range(1, count + 1);
            if (count > 1 && last.TryGetValue(group, out int prev) && prev == pick) pick = pick % count + 1;
            last[group] = pick;
            return Clip(group + "_" + pick);
        }

        public static AudioSource Source(GameObject host, float minDistance, float maxDistance, bool loop)
        {
            var src = host.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 1f;
            src.dopplerLevel = 0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            return src;
        }

        public static AudioSource Play(AudioClip clip, Vector3 position, float volume, float minDistance, float maxDistance, float pitch = 1f)
        {
            if (!clip) return null;
            var go = new GameObject("Monster sound " + clip.name);
            go.transform.position = position;
            var src = Source(go, minDistance, maxDistance, false);
            src.clip = clip;
            src.volume = Mathf.Clamp01(volume * MonsterHost.Volume());
            src.pitch = pitch;
            src.Play();
            UnityEngine.Object.Destroy(go, clip.length / Mathf.Max(.1f, pitch) + .2f);
            return src;
        }
    }

    public static class MonsterHost
    {
        public static Func<Shader> LitShader = () => Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        public static Func<Shader> UnlitShader = () => Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        public static Func<string, UnityEngine.Object[]> LoadBaked = _ => null;
        public static Func<string, AudioClip> LoadClip = _ => null;
        public static Func<IEnumerable<string>> ClipNames = () => Array.Empty<string>();
        public static Func<float> Volume = () => 1f;
        public static Action<string> Log = Debug.Log;
    }

    public static class MonsterBaked
    {
        public const string Container = "chainsaw_monster";
        private static Dictionary<string, UnityEngine.Object> objects;

        public static T Get<T>(string name) where T : UnityEngine.Object
        {
            if (objects == null)
            {
                var all = MonsterHost.LoadBaked?.Invoke(Container);
                if (all == null || all.Length == 0) return null;
                objects = new Dictionary<string, UnityEngine.Object>();
                foreach (var o in all)
                    if (o)
                        objects[o.GetType().Name + "/" + o.name] = o;
            }
            if (!objects.TryGetValue(typeof(T).Name + "/" + name, out var found)) return null;
            if (!found) objects = null;
            return found ? found as T : null;
        }
    }

    internal static class MNoise
    {
        private static readonly int[] P = new int[512];

        static MNoise()
        {
            var rng = new System.Random(52731);
            var p = new int[256];
            for (int i = 0; i < 256; i++) p[i] = i;
            for (int i = 255; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (p[i], p[j]) = (p[j], p[i]);
            }
            for (int i = 0; i < 512; i++) P[i] = p[i & 255];
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        private static float Grad(int hash, float x, float y, float z)
        {
            int h = hash & 15;
            float u = h < 8 ? x : y;
            float v = h < 4 ? y : h == 12 || h == 14 ? x : z;
            return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        public static float Perlin(float x, float y, float z)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y), zi = (int)Math.Floor(z);
            x -= xi; y -= yi; z -= zi;
            xi &= 255; yi &= 255; zi &= 255;
            float u = Fade(x), v = Fade(y), w = Fade(z);
            int a = P[xi] + yi, aa = P[a] + zi, ab = P[a + 1] + zi;
            int b = P[xi + 1] + yi, ba = P[b] + zi, bb = P[b + 1] + zi;
            return Lerp(
                Lerp(Lerp(Grad(P[aa], x, y, z), Grad(P[ba], x - 1, y, z), u),
                    Lerp(Grad(P[ab], x, y - 1, z), Grad(P[bb], x - 1, y - 1, z), u), v),
                Lerp(Lerp(Grad(P[aa + 1], x, y, z - 1), Grad(P[ba + 1], x - 1, y, z - 1), u),
                    Lerp(Grad(P[ab + 1], x, y - 1, z - 1), Grad(P[bb + 1], x - 1, y - 1, z - 1), u), v), w);
        }

        public static float Fbm(float x, float y, float z, int octaves)
        {
            float sum = 0f, amp = .5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Perlin(x, y, z);
                norm += amp;
                x = x * 2.03f + 17.1f; y = y * 2.03f + 3.7f; z = z * 2.03f + 9.3f;
                amp *= .5f;
            }
            return sum / norm * 1.6f;
        }

        public static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }

    public static class MonsterMaterials
    {
        public static Material Lit(string name, Texture2D albedo, Color tint, float smoothness, float metallic = 0f, Texture2D normal = null,
            bool smoothnessInAlpha = false)
        {
            var m = new Material(MonsterHost.LitShader()) { name = name };
            if (albedo)
            {
                m.mainTexture = albedo;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", albedo);
            }
            SetColor(m, tint);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (smoothnessInAlpha)
            {
                if (m.HasProperty("_SmoothnessTextureChannel")) m.SetFloat("_SmoothnessTextureChannel", 1f);
                m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
            if (normal && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", normal);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            return m;
        }

        public static Material Unlit(string name, Color color)
        {
            var m = new Material(MonsterHost.UnlitShader()) { name = name };
            SetColor(m, color);
            return m;
        }

        public static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        internal static Texture2D Texture(string name, int w, int h, Color32[] pixels, bool linear, TextureWrapMode wrap, int mipCount = -1,
            bool readable = false)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipCount, linear)
            {
                name = name,
                wrapMode = wrap,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            tex.SetPixels32(pixels);
            tex.Apply(true, !readable);
            return tex;
        }

        internal static Color32 Pack(Color c, float alpha)
        {
            return new Color32((byte)(Mathf.Clamp01(c.r) * 255f + .5f), (byte)(Mathf.Clamp01(c.g) * 255f + .5f),
                (byte)(Mathf.Clamp01(c.b) * 255f + .5f), (byte)(Mathf.Clamp01(alpha) * 255f + .5f));
        }

        internal static Color32 PackNormal(Vector3 n) =>
            new((byte)((n.x * .5f + .5f) * 255f + .5f), (byte)((n.y * .5f + .5f) * 255f + .5f), (byte)((n.z * .5f + .5f) * 255f + .5f), 255);
    }

    public sealed class MeshKit
    {
        private readonly List<Vector3> verts = new();
        private readonly List<Vector3> normals = new();
        private readonly List<Vector2> uvs = new();
        private readonly List<List<int>> subs = new();

        private List<int> Sub(int i)
        {
            while (subs.Count <= i) subs.Add(new List<int>());
            return subs[i];
        }

        private static Vector2 BoxUv(Vector3 p, Vector3 n, float scale)
        {
            var a = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            if (a.x >= a.y && a.x >= a.z) return new Vector2(p.z, p.y) * scale;
            if (a.y >= a.z) return new Vector2(p.x, p.z) * scale;
            return new Vector2(p.x, p.y) * scale;
        }

        public void RoundedBox(int sub, Vector3 center, Vector3 size, Quaternion rot, float roundness = .25f, int res = 14, float uvScale = 4f)
        {
            int start = verts.Count;
            var e = Mathf.Clamp(roundness, .05f, 1f);
            var half = size * .5f;
            for (int i = 0; i <= res; i++)
            {
                float v = Mathf.Lerp(-Mathf.PI * .5f, Mathf.PI * .5f, i / (float)res);
                for (int j = 0; j <= res * 2; j++)
                {
                    float u = Mathf.Lerp(-Mathf.PI, Mathf.PI, j / (float)(res * 2));
                    float cv = Mathf.Cos(v), sv = Mathf.Sin(v), cu = Mathf.Cos(u), su = Mathf.Sin(u);
                    float Pw(float x, float p) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), p);
                    var p = new Vector3(half.x * Pw(cv, e) * Pw(cu, e), half.y * Pw(sv, e), half.z * Pw(cv, e) * Pw(su, e));
                    float Pn(float x, float p) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 2f - p);
                    var n = new Vector3(Pn(cv, e) * Pn(cu, e) / half.x, Pn(sv, e) / half.y, Pn(cv, e) * Pn(su, e) / half.z).normalized;
                    var wp = center + rot * p;
                    var wn = rot * n;
                    verts.Add(wp);
                    normals.Add(wn.sqrMagnitude > 0f ? wn : rot * Vector3.up);
                    uvs.Add(BoxUv(p, n, uvScale));
                }
            }
            var t = Sub(sub);
            int row = res * 2 + 1;
            for (int i = 0; i < res; i++)
            for (int j = 0; j < res * 2; j++)
            {
                int a = start + i * row + j, b = a + 1, c = a + row, d = c + 1;
                t.AddRange(new[] { a, c, b, b, c, d });
            }
        }

        public void Tube(int sub, IList<Vector3> path, float radius, int sides = 10, bool closed = false, bool caps = true, float uvScale = 4f)
        {
            int n = path.Count;
            if (n < 2) return;
            int start = verts.Count;
            Vector3 prevNormal = Vector3.zero;
            float along = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 prev = path[closed ? (i - 1 + n) % n : Mathf.Max(0, i - 1)];
                Vector3 next = path[closed ? (i + 1) % n : Mathf.Min(n - 1, i + 1)];
                var dir = (next - prev).normalized;
                if (i == 0) prevNormal = Vector3.Cross(dir, Mathf.Abs(dir.y) < .9f ? Vector3.up : Vector3.right).normalized;
                var normal = Vector3.ProjectOnPlane(prevNormal, dir).normalized;
                prevNormal = normal;
                var binormal = Vector3.Cross(dir, normal);
                if (i > 0) along += Vector3.Distance(path[i], path[i - 1]);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    var o = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                    verts.Add(path[i] + o * radius);
                    normals.Add(o);
                    uvs.Add(new Vector2(s / (float)sides, along * uvScale));
                }
            }
            var t = Sub(sub);
            int ring = sides + 1;
            int segCount = closed ? n : n - 1;
            for (int i = 0; i < segCount; i++)
            {
                int i2 = (i + 1) % n;
                for (int s = 0; s < sides; s++)
                {
                    int a = start + i * ring + s, b = a + 1, c = start + i2 * ring + s, d = c + 1;
                    t.AddRange(new[] { a, c, b, b, c, d });
                }
            }
            if (!closed && caps)
            {
                Cap(sub, path[0], (path[0] - path[1]).normalized, radius, sides);
                Cap(sub, path[n - 1], (path[n - 1] - path[n - 2]).normalized, radius, sides);
            }
        }

        private void Cap(int sub, Vector3 center, Vector3 outward, float radius, int sides)
        {
            int c = verts.Count;
            verts.Add(center); normals.Add(outward); uvs.Add(new Vector2(.5f, .5f));
            var a1 = Vector3.Cross(outward, Mathf.Abs(outward.y) < .9f ? Vector3.up : Vector3.right).normalized;
            var a2 = Vector3.Cross(outward, a1);
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                verts.Add(center + (a1 * Mathf.Cos(a) + a2 * Mathf.Sin(a)) * radius);
                normals.Add(outward);
                uvs.Add(new Vector2(Mathf.Cos(a) * .5f + .5f, Mathf.Sin(a) * .5f + .5f));
            }
            var t = Sub(sub);
            for (int s = 0; s < sides; s++) t.AddRange(new[] { c, c + 1 + s, c + 2 + s });
        }

        public void Cylinder(int sub, Vector3 a, Vector3 b, float radius, int sides = 16) =>
            Tube(sub, new[] { a, b }, radius, sides, false, true);

        public void Extrude(int sub, IList<Vector2> outline, Vector3 origin, Vector3 right, Vector3 up, float depth, float uvScale = 4f)
        {
            int n = outline.Count;
            var forward = Vector3.Cross(right, up).normalized;
            Vector3 P(Vector2 q, float z) => origin + right * q.x + up * q.y + forward * z;
            float signedArea = 0f;
            for (int i = 0; i < n; i++)
            {
                var a = outline[i]; var b = outline[(i + 1) % n];
                signedArea += a.x * b.y - b.x * a.y;
            }
            bool ccw = signedArea > 0f;
            var t = Sub(sub);
            for (int i = 0; i < n; i++)
            {
                var a = outline[i]; var b = outline[(i + 1) % n];
                var edge = (b - a).normalized;
                var out2 = ccw ? new Vector2(edge.y, -edge.x) : new Vector2(-edge.y, edge.x);
                var nrm = (right * out2.x + up * out2.y).normalized;
                int s = verts.Count;
                verts.Add(P(a, -depth * .5f)); verts.Add(P(b, -depth * .5f)); verts.Add(P(a, depth * .5f)); verts.Add(P(b, depth * .5f));
                for (int k = 0; k < 4; k++) normals.Add(nrm);
                float u0 = i / (float)n * uvScale, u1 = (i + 1) / (float)n * uvScale;
                uvs.Add(new Vector2(u0, 0)); uvs.Add(new Vector2(u1, 0)); uvs.Add(new Vector2(u0, depth * uvScale)); uvs.Add(new Vector2(u1, depth * uvScale));
                if (ccw) t.AddRange(new[] { s, s + 1, s + 2, s + 2, s + 1, s + 3 });
                else t.AddRange(new[] { s, s + 2, s + 1, s + 2, s + 3, s + 1 });
            }
            var order = Triangulate(outline);
            for (int side = 0; side < 2; side++)
            {
                float z = side == 0 ? -depth * .5f : depth * .5f;
                var nrm = side == 0 ? -forward : forward;
                int s = verts.Count;
                for (int i = 0; i < n; i++)
                {
                    verts.Add(P(outline[i], z));
                    normals.Add(nrm);
                    uvs.Add(outline[i] * uvScale);
                }
                for (int i = 0; i < order.Count; i += 3)
                {
                    int a = s + order[i], b = s + order[i + 1], c = s + order[i + 2];
                    bool flip = (side == 0) == ccw;
                    if (flip) t.AddRange(new[] { a, b, c });
                    else t.AddRange(new[] { a, c, b });
                }
            }
        }

        private static List<int> Triangulate(IList<Vector2> poly)
        {
            var result = new List<int>();
            var idx = new List<int>();
            for (int i = 0; i < poly.Count; i++) idx.Add(i);
            float area = 0f;
            for (int i = 0; i < poly.Count; i++) { var a = poly[i]; var b = poly[(i + 1) % poly.Count]; area += a.x * b.y - b.x * a.y; }
            float sign = area >= 0 ? 1f : -1f;
            int guard = 0;
            while (idx.Count > 3 && guard++ < 5000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int i0 = idx[(i - 1 + idx.Count) % idx.Count], i1 = idx[i], i2 = idx[(i + 1) % idx.Count];
                    Vector2 a = poly[i0], b = poly[i1], c = poly[i2];
                    float cross = ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) * sign;
                    if (cross <= 1e-9f) continue;
                    bool inside = false;
                    foreach (int k in idx)
                    {
                        if (k == i0 || k == i1 || k == i2) continue;
                        if (PointInTri(poly[k], a, b, c)) { inside = true; break; }
                    }
                    if (inside) continue;
                    result.AddRange(new[] { i0, i1, i2 });
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3) result.AddRange(idx);
            return result;
        }

        private static bool PointInTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) mesh.SetTriangles(subs[i], i);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
