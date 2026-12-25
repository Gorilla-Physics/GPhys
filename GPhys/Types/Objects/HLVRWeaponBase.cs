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

using GPhys.Abstracts;
using GPhys.Types;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace GPhys.Types.Objects
{
    public abstract class HLVRWeaponBase : GWeapon
    {
        public sealed class PartVisual
        {
            public Mesh mesh;
            public Material[] materials;
            public Vector3 localPosition;
            public Quaternion localRotation = Quaternion.identity;
        }

        public static HLVRWeaponBase Current { get; private set; }
        internal static bool? VrOverride;
        internal static bool InVR => VrOverride ?? XRSettings.isDeviceActive;

        protected Animator animator;
        public Transform grenPoint;
        protected bool initialised;
        protected const float TriggerThreshold = 0.5f;

        private Transform rackBone, rackGrab, socket, foregrip;
        private Vector3 rackRest, rackWritten;
        private bool rackWrote;
        private float rackValue, rackDrawnValue;
        private bool rackBack, rackHeld;
        private PartVisual pocketVisual;
        private bool releaseWasDown;
        private Renderer bodyRenderer;
        private readonly Dictionary<string, Renderer> parts = new Dictionary<string, Renderer>();

        public abstract HLVRAmmoKind PocketKind { get; }
        protected abstract int ClipSize { get; }
        protected abstract int LoadedRounds { get; }
        protected virtual int PocketItemRounds => ClipSize;
        protected virtual string PocketPartName => null;
        protected virtual string[] PocketGrabSounds => null;
        protected virtual string SocketName => "reloadpoint";
        protected virtual float SocketRadius => .07f;
        protected virtual int StartingReserve => ClipSize * 2;
        protected virtual bool CanAccept() => false;
        protected virtual bool Accept(ref int rounds) => false;
        protected virtual void OnReleaseButton() { }

        protected virtual string RackBoneName => null;
        protected virtual string RackGrabName => RackBoneName;
        public virtual float RackTravel => .04f;
        protected virtual bool RackSprings => true;
        protected virtual float RackRestValue => 0f;
        protected virtual void OnRackBack() { }
        protected virtual void OnRackForward() { }
        protected virtual void ApplyStep(string step) { }

        public bool HasRack => rackBone != null;
        internal float RackValue => rackValue;
        internal virtual bool RackIsForegrip => false;
        internal Vector3 RackOffsetLocal => transform.InverseTransformVector(RackPullDirection * (rackValue * RackTravelWorld));
        internal Vector3 RackPullDirection => -AimForward;
        internal float RackTravelWorld => RackTravel * size;

        internal const float ModelScale = .0254f / .019f;
        // on top of that, for guns too big to swing around by hand.
        protected virtual float HandScale => 1f;
        private float size = ModelScale;
        internal float Size => size;
        internal WeaponScope Scope { get; private protected set; }
        protected virtual bool WantsZoom => DesktopMouse.Attack2 && !IsReloading();
        protected virtual Vector3 ModelForward => Vector3.left;
        private static readonly Vector3 GripInHand = new Vector3(.04f, .085f, .05f);
        private static readonly Quaternion HandFromGun = Quaternion.LookRotation(Vector3.up, Vector3.forward);
        private bool fitted, fitPending;
        private Vector3 gripBind, boreBind, fittedAxis;
        private Transform fitReference;
        private Matrix4x4 referenceBind = Matrix4x4.identity;
        private Quaternion modelFromAim = Quaternion.identity;
        internal Vector3 AimForward => transform.rotation * (modelFromAim * Vector3.forward);
        internal Vector3 AimUp => transform.rotation * (modelFromAim * Vector3.up);

        protected virtual HandRest SupportRest => new HandRest(GripStyle.Under, "foregrip", Vector3.zero, FingerCurl.Cradle);
        protected virtual HandRest RackRest => new HandRest(GripStyle.Over, null, Vector3.zero, FingerCurl.Slide);
        protected virtual HandRest InsertRest => new HandRest(GripStyle.Vertical, SocketName, new Vector3(0f, -.045f, 0f), FingerCurl.Magazine);
        protected virtual Vector3 GunMove => Vector3.zero;
        protected virtual Vector3 GunTurn => Vector3.zero;

        internal sealed class HoldTuning
        {
            public Vector3 gunMove, gunTurn;
            public HandRest support, rack, insert;
        }
        internal static readonly Dictionary<string, HoldTuning> Tuning = new Dictionary<string, HoldTuning>();
        private HoldTuning Tuned => Tuning.Count > 0 && Tuning.TryGetValue(GetType().Name, out var t) ? t : null;
        internal HoldTuning DefaultTuning => new HoldTuning { gunMove = GunMove, gunTurn = GunTurn, support = SupportRest, rack = RackRest, insert = InsertRest };

        private HandRest Support => Tuned?.support ?? SupportRest;
        private HandRest Rack => Tuned?.rack ?? RackRest;
        private HandRest Insert => Tuned?.insert ?? InsertRest;
        internal virtual bool SupportOnlyAtRest => false;
        internal FingerCurl SupportCurl => Support.curl;
        internal FingerCurl RackCurl => Rack.curl;
        internal FingerCurl InsertCurl => Insert.curl;
        private const float RestReach = .12f;

        protected void CacheParts()
        {
            if (initialised) return;
            initialised = true;
            HLVRHands.Ensure();
            animator = GetComponentInChildren<Animator>();
            devHoldable ??= GetComponent<GPhysHoldable>();
            audioSource ??= GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            FitToHand();
            Transform muzzle = FindDeep(transform, "muzzle");
            shootPoint = MakeAim(muzzle != null ? muzzle : shootPoint != null ? shootPoint : transform, "hlvr_aim");
            if (grenPoint == null)
            {
                Transform alt = FindDeep(transform, "muzzle2");
                grenPoint = alt != null ? MakeAim(alt, "hlvr_aim2") : shootPoint;
            }
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (!parts.ContainsKey(r.gameObject.name)) parts[r.gameObject.name] = r;
            parts.TryGetValue("Body", out bodyRenderer);
            if (RackBoneName != null)
            {
                rackBone = FindDeep(transform, RackBoneName);
                rackGrab = FindDeep(transform, RackGrabName) ?? rackBone;
            }
            socket = SocketName != null ? FindDeep(transform, SocketName) : null;
            foregrip = FindDeep(transform, "foregrip");
            maxAmmo = ClipSize;
            HLVRAmmo.Give(PocketKind, StartingReserve);
        }

        internal static Transform FindPart(Transform parent, string name) => FindDeep(parent, name);

        private void FitToHand()
        {
            if (fitted) return;
            fitted = true;
            size = ModelScale * HandScale;
            Transform holdPoint = null;
            var children = new List<Transform>();
            foreach (Transform child in transform) children.Add(child);
            foreach (var child in children)
            {
                if (child.name == "HoldPoint") { holdPoint = child; continue; }
                child.localPosition *= size;
                child.localScale *= size;
            }
            gripBind = holdPoint ? holdPoint.localPosition * size : Vector3.zero;
            fitReference = FindDeep(transform, "muzzle") ?? FindDeep(transform, "rebar");
            if (fitReference == null)
                foreach (var skinned in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (skinned.rootBone != null) { fitReference = skinned.rootBone; break; }
            referenceBind = fitReference ? transform.worldToLocalMatrix * fitReference.localToWorldMatrix : Matrix4x4.identity;
            boreBind = BarrelAxis(gripBind, Matrix4x4.identity);
            fittedAxis = boreBind;
            modelFromAim = Quaternion.LookRotation(boreBind, Vector3.up);
            fitPending = true;
            SeatInHand(gripBind);
        }

        private void RefitPosed()
        {
            Matrix4x4 posed = fitReference ? transform.worldToLocalMatrix * fitReference.localToWorldMatrix * referenceBind.inverse : Matrix4x4.identity;
            Vector3 bore = shootPoint != null && shootPoint.parent != transform ? transform.InverseTransformDirection(shootPoint.forward)
                : posed.MultiplyVector(boreBind);
            Vector3 axis = NearestAxis(bore);
            if (axis == fittedAxis || bore.sqrMagnitude < 1e-6f) return;
            fittedAxis = axis;
            Vector3 top = NearestAxis(posed.MultiplyVector(Vector3.up));
            if (top == axis || top == -axis) top = axis.y == 0f ? Vector3.up : Vector3.forward;
            modelFromAim = Quaternion.LookRotation(axis, top);
            Transform gripAttachment = FindDeep(transform, "grip");
            SeatInHand(gripAttachment ? transform.InverseTransformPoint(gripAttachment.position) : posed.MultiplyPoint3x4(gripBind));
        }

        private static Vector3 NearestAxis(Vector3 v)
        {
            float x = Mathf.Abs(v.x), y = Mathf.Abs(v.y), z = Mathf.Abs(v.z);
            if (x >= y && x >= z) return new Vector3(Mathf.Sign(v.x), 0f, 0f);
            if (y >= z) return new Vector3(0f, Mathf.Sign(v.y), 0f);
            return new Vector3(0f, 0f, Mathf.Sign(v.z));
        }

        private void SeatInHand(Vector3 grip)
        {
            seatedGrip = grip;
            hasSeatedGrip = true;
            live.RemoveAll(g => !g);
            if (!live.Contains(this)) live.Add(this);
            Transform hand = transform.parent;
            if (hand == null || devHoldable == null) return;
            var tune = Tuned;
            Vector3 turn = tune?.gunTurn ?? GunTurn, move = (tune?.gunMove ?? GunMove) * .01f;
            transform.localRotation = HandFromGun * Quaternion.Euler(-turn.x, turn.y, turn.z) * Quaternion.Inverse(modelFromAim);
            float handSize = hand.parent ? hand.parent.lossyScale.y : 1f;
            Vector3 shift = hand.rotation * (HandFromGun * new Vector3(move.z, move.y, move.x)) * handSize;
            transform.position = hand.TransformPoint(GripInHand) + shift - transform.rotation * grip;
            transform.position += hand.TransformPoint(GripInHand) + shift - transform.TransformPoint(grip);
        }

        private Vector3 seatedGrip;
        private bool hasSeatedGrip;
        private static readonly List<HLVRWeaponBase> live = new List<HLVRWeaponBase>();

        internal static void ReseatAll()
        {
            foreach (var gun in live.ToArray())
                if (gun && gun.hasSeatedGrip) gun.SeatInHand(gun.seatedGrip);
        }

        private Vector3 BarrelAxis(Vector3 grip, Matrix4x4 posed)
        {
            Transform muzzle = FindDeep(transform, "muzzle");
            Vector3 d = muzzle != null ? transform.InverseTransformPoint(muzzle.position) - grip : posed.MultiplyVector(ModelForward);
            d.y = 0f;
            if (d.sqrMagnitude < 1e-6f) return ModelForward;
            return Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));
        }

        protected Transform MakeAim(Transform at, string name)
        {
            var aim = new GameObject(name).transform;
            aim.SetParent(at, false);
            aim.rotation = transform.rotation * modelFromAim;
            return aim;
        }

        protected static Transform FindDeep(Transform parent, string name)
        {
            if (parent == null) return null;
            if (!string.IsNullOrEmpty(name) && parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindDeep(parent.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        private bool InLeftHand()
        {
            var rig = GorillaTagger.Instance ? GorillaTagger.Instance.offlineVRRig : null;
            return rig && rig.leftHandTransform && transform.IsChildOf(rig.leftHandTransform);
        }

        protected bool HeldByMe()
        {
            bool mine = devHoldable != null && devHoldable.isHeld && devHoldable.isMine && isActiveAndEnabled;
            if (mine) Current = this;
            else if (Current == this) Current = null;
            return mine;
        }

        protected void PlayState(string state, float speed = 1f)
        {
            if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(state)) return;
            animator.speed = speed;
            animator.Play(state, 0, 0f);
        }

        protected bool TriggerHeld(bool leftHand)
        {
            bool held = DesktopMouse.Attack || Keyboard.current != null && Keyboard.current.xKey.isPressed;
            if (quickReload != null)
            {
                quickReloadCut |= held;
                return false;
            }
            if (held) return true;
            return ControllerInputPoller.TriggerFloat(leftHand ? XRNode.LeftHand : XRNode.RightHand) > TriggerThreshold;
        }

        protected bool SecondaryPressed(bool leftHand)
        {
            bool button = leftHand
                ? ControllerInputPoller.instance.leftControllerPrimaryButton
                : ControllerInputPoller.instance.rightControllerPrimaryButton;
            return button || (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame);
        }

        protected void HandleReloadInput()
        {
            bool down = ControllerInputPoller.instance != null && ControllerInputPoller.instance.rightControllerSecondaryButton;
            var kb = Keyboard.current;
            if (quickReload != null)
            {
                releaseWasDown = down;
                return;
            }
            if (kb != null && kb.rKey.wasPressedThisFrame && DesktopMouse.Active)
            {
                StartQuickReload();
                return;
            }
            if ((down && !releaseWasDown) || (kb != null && kb.bKey.wasPressedThisFrame)) OnReleaseButton();
            releaseWasDown = down;
            if (kb == null) return;
            if (kb.rKey.wasPressedThisFrame && CanAccept())
            {
                int rounds = HLVRAmmo.Take(PocketKind, PocketItemRounds);
                if (rounds > 0)
                {
                    PlayPocketGrab();
                    Accept(ref rounds);
                }
                if (rounds > 0) HLVRAmmo.Give(PocketKind, rounds);
            }
            if (kb.fKey.wasPressedThisFrame && HasRack && !HLVRHands.HoldingRack)
            {
                OnRackGrabbed();
                DriveRack(1f);
                DriveRack(0f);
                OnRackLetGo();
            }
        }

        // one press of r does everything a vr player's hands would.
        private Coroutine quickReload;
        private bool quickReloadCut;
        private int inTheHand;
        protected bool QuickReloadCut => quickReloadCut;
        protected int LeftInHand => inTheHand;
        protected int Reserve => HLVRAmmo.Count(PocketKind);

        protected abstract bool WantsQuickReload { get; }
        protected abstract IEnumerator QuickReload();

        internal void StartQuickReload()
        {
            if (quickReload != null || !isActiveAndEnabled || !WantsQuickReload) return;
            quickReloadCut = false;
            quickReload = StartCoroutine(RunQuickReload());
        }

        private IEnumerator RunQuickReload()
        {
            // so a reload with nothing to wait for can't finish before we've written down that it started.
            yield return null;
            yield return QuickReload();
            quickReload = null;
        }

        // rounds between the pocket and the gun belong to nobody, so putting the gun away mid reload puts them back.
        protected void TakeInHand(int rounds)
        {
            inTheHand += HLVRAmmo.Take(PocketKind, rounds);
            PlayPocketGrab();
        }

        protected void KeepInHand(int rounds) => inTheHand += rounds;

        protected void LoadFromHand()
        {
            int rounds = inTheHand;
            inTheHand = 0;
            if (rounds > 0) Accept(ref rounds);
            if (rounds > 0) HLVRAmmo.Give(PocketKind, rounds);
        }

        protected IEnumerator WorkRack()
        {
            OnRackGrabbed();
            for (float t = 0f; t < 1f && !rackBack; t += Time.deltaTime / .12f)
            {
                DriveRack(t);
                yield return null;
            }
            DriveRack(1f);
            yield return new WaitForSeconds(.06f);
            for (float t = 1f; t > .1f; t -= Time.deltaTime / .09f)
            {
                DriveRack(t);
                yield return null;
            }
            DriveRack(0f);
            OnRackLetGo();
        }

        private void StopQuickReload()
        {
            if (quickReload == null) return;
            StopCoroutine(quickReload);
            quickReload = null;
            if (inTheHand > 0) HLVRAmmo.Give(PocketKind, inTheHand);
            inTheHand = 0;
            if (rackHeld) OnRackLetGo();
        }

        internal HLVRAmmoItem TakeFromPocket()
        {
            int rounds = HLVRAmmo.Take(PocketKind, PocketItemRounds);
            if (rounds <= 0) return null;
            EnsurePocketVisual();
            var item = HLVRAmmoItem.Create(PocketKind, rounds, pocketVisual);
            PlayPocketGrab();
            return item;
        }

        private void PlayPocketGrab()
        {
            var sounds = PocketGrabSounds;
            if (sounds != null && sounds.Length > 0) PlayClip(GSounds.Get(sounds[Random.Range(0, sounds.Length)]));
        }

        protected PartVisual PocketVisual
        {
            get { EnsurePocketVisual(); return pocketVisual; }
        }

        internal Quaternion ItemHoldRotation()
        {
            EnsurePocketVisual();
            return transform.rotation * pocketVisual.localRotation;
        }

        internal Vector3 SocketPosition
        {
            get
            {
                if (socket) return socket.position;
                EnsurePocketVisual();
                return transform.TransformPoint(pocketVisual.localPosition);
            }
        }

        internal bool TryAcceptItem(HLVRAmmoItem item)
        {
            if (item == null || item.kind != PocketKind) return false;
            float scale = GorillaLocomotion.GTPlayer.Instance ? Mathf.Max(.01f, GorillaLocomotion.GTPlayer.Instance.scale) : 1f;
            if (Vector3.Distance(item.transform.position, SocketPosition) > SocketRadius * size * Mathf.Max(1f, scale)) return false;
            if (!CanAccept()) return false;
            int rounds = item.rounds;
            bool took = Accept(ref rounds);
            item.rounds = rounds;
            return took;
        }

        internal bool NearRack(Vector3 hand)
        {
            if (!rackGrab) return false;
            Vector3 axis = AimForward;
            Vector3 d = hand - rackGrab.position;
            float along = Vector3.Dot(d, axis);
            float side = (d - axis * along).magnitude;
            return side < .08f && along > -(RackTravelWorld + .07f) && along < .07f;
        }

        internal bool TryGetForegrip(Vector3 hand, float reach, out Vector3 point)
        {
            point = foregrip ? foregrip.position : default;
            return foregrip && (point - hand).sqrMagnitude < reach * reach;
        }

        internal Vector3 RestCentre(HandRest rest, float scale)
        {
            Transform at = rest.at != null ? FindDeep(transform, rest.at) : FindDeep(transform, "grip");
            Vector3 origin = rest.at != null && rest.at == SocketName ? SocketPosition : at ? at.position : transform.position;
            if (at && rackBone && (rest.at == RackGrabName || rest.at == "foregrip" && RackIsForegrip))
                origin += RackPullDirection * ((rackValue - (at.IsChildOf(rackBone) ? rackDrawnValue : 0f)) * RackTravelWorld);
            Vector3 f = AimForward.normalized, u = AimUp.normalized, r = Vector3.Cross(u, f);
            return origin + (f * rest.offset.x + u * rest.offset.y + r * rest.offset.z) * scale;
        }

        internal Pose RestHandPose(HandRest rest, bool left, float scale)
        {
            Vector3 f = AimForward.normalized, u = AimUp.normalized, r = Vector3.Cross(u, f);
            GorillaHand.Axes(rest.style, f, u, r, out var thumb, out var palm);
            if (rest.turn != Vector3.zero)
            {
                Quaternion frame = Quaternion.LookRotation(f, u);
                Quaternion turn = frame * Quaternion.Euler(-rest.turn.x, rest.turn.y, rest.turn.z) * Quaternion.Inverse(frame);
                thumb = turn * thumb;
                palm = turn * palm;
            }
            return GorillaHand.Grip(left, RestCentre(rest, scale), thumb, palm, scale);
        }

        internal bool TryGetSupportRest(Vector3 handGripCentre, bool left, float scale, out Pose hand, out FingerCurl curl)
        {
            var rest = Support;
            curl = rest.curl;
            hand = default;
            if (rest.at != null && rest.at != "grip" && !FindDeep(transform, rest.at)) return false;
            bool near = RackIsForegrip ? NearRack(handGripCentre) : (RestCentre(rest, scale) - handGripCentre).sqrMagnitude < RestReach * RestReach * scale * scale;
            if (!near) return false;
            hand = RestHandPose(rest, left, scale);
            return true;
        }

        internal Pose SeatPose => new Pose(SocketPosition, ItemHoldRotation());
        internal bool WantsItem(HLVRAmmoItem item) => item && item.kind == PocketKind && CanAccept();
        internal float SocketReach(float scale) => SocketRadius * size * Mathf.Max(1f, scale);

        internal Pose ItemInHand(bool left, float scale)
        {
            var hand = RestHandPose(Insert, left, scale);
            var seat = SeatPose;
            var inverse = Quaternion.Inverse(hand.rotation);
            return new Pose(inverse * (seat.position - hand.position) / Mathf.Max(.01f, scale), inverse * seat.rotation);
        }

        internal Pose SupportHandPose(bool left, float scale) => RestHandPose(Support, left, scale);
        internal Pose InsertHandPose(bool left, float scale) => RestHandPose(Insert, left, scale);

        internal Pose RackHandPose(bool left, float scale)
        {
            var rest = Rack;
            if (rest.at == null) rest.at = RackGrabName;
            return RestHandPose(rest, left, scale);
        }

        internal Vector3 RackGrabLocal(Vector3 hand) => transform.InverseTransformPoint(hand);

        internal float RackPulled(Vector3 hand, Vector3 grabLocal) =>
            Vector3.Dot(hand - transform.TransformPoint(grabLocal), RackPullDirection) / Mathf.Max(.005f, RackTravelWorld);

        internal bool NearBody(Vector3 hand, float radius) =>
            bodyRenderer && bodyRenderer.bounds.SqrDistance(hand) < radius * radius;

        private void EnsurePocketVisual()
        {
            if (pocketVisual != null) return;
            pocketVisual = new PartVisual();
            string name = PocketPartName;
            if (name == null || !parts.TryGetValue(name, out var r) || r == null)
            {
                pocketVisual.localPosition = socket ? transform.InverseTransformPoint(socket.position) : Vector3.zero;
                return;
            }
            Mesh mesh;
            if (r is SkinnedMeshRenderer skinned)
            {
                mesh = new Mesh();
                skinned.BakeMesh(mesh, true);
            }
            else if (r.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)
            {
                mesh = Instantiate(filter.sharedMesh);
                var verts = mesh.vertices;
                Vector3 s = r.transform.lossyScale;
                for (int i = 0; i < verts.Length; i++) verts[i] = Vector3.Scale(verts[i], s);
                mesh.vertices = verts;
            }
            else return;
            mesh.RecalculateBounds();
            Vector3 center = mesh.bounds.center;
            var v = mesh.vertices;
            for (int i = 0; i < v.Length; i++) v[i] -= center;
            mesh.vertices = v;
            mesh.RecalculateBounds();
            pocketVisual.mesh = mesh;
            pocketVisual.materials = r.sharedMaterials;
            Vector3 world = r.transform.position + r.transform.rotation * center;
            pocketVisual.localPosition = transform.InverseTransformPoint(world);
            pocketVisual.localRotation = Quaternion.Inverse(transform.rotation) * r.transform.rotation;
        }

        protected void SetPartVisible(string name, bool visible)
        {
            if (parts.TryGetValue(name, out var r) && r) r.enabled = visible;
        }

        private Transform shellPort;

        // only hl2's view models throw brass, so npc guns don't.
        private protected void EjectShell(ShellCasing.Kind kind)
        {
            if (!shellPort) shellPort = FindDeep(transform, "shelleject");
            if (!shellPort) return;
            bool mine = devHoldable == null || devHoldable.isMine;
            Vector3 carried = mine && GorillaLocomotion.GTPlayer.Instance ? GorillaLocomotion.GTPlayer.Instance.RigidbodyVelocity : Vector3.zero;
            var visual = kind == ShellCasing.Kind.Shotgun ? PocketVisual : null;
            ShellCasing.Eject(kind, shellPort.position, AimForward, AimUp, carried, visual?.mesh, visual?.materials, bodyRenderer ? bodyRenderer.sharedMaterial : null);
        }

        protected void EjectPocketItem(int rounds, Vector3 velocity)
        {
            EnsurePocketVisual();
            var item = HLVRAmmoItem.Create(PocketKind, rounds, pocketVisual);
            item.transform.SetPositionAndRotation(transform.TransformPoint(pocketVisual.localPosition), transform.rotation * pocketVisual.localRotation);
            var itemCollider = item.GetComponent<Collider>();
            if (itemCollider)
                foreach (var gunCollider in GetComponentsInChildren<Collider>())
                    Physics.IgnoreCollision(itemCollider, gunCollider);
            Vector3 gunVel = GorillaLocomotion.GTPlayer.Instance ? GorillaLocomotion.GTPlayer.Instance.RigidbodyVelocity : Vector3.zero;
            item.Drop(gunVel + velocity, Vector3.zero);
        }

        internal void OnRackGrabbed()
        {
            rackHeld = true;
            rackBack = rackValue >= .9f;
        }

        internal void DriveRack(float value)
        {
            rackValue = value;
            if (!rackBack && value >= .9f)
            {
                rackBack = true;
                OnRackBack();
                GorillaTagger.Instance?.StartVibration(true, .25f, .04f);
            }
            else if (rackBack && value <= .1f)
            {
                rackBack = false;
                OnRackForward();
                GorillaTagger.Instance?.StartVibration(true, .25f, .04f);
            }
        }

        internal void OnRackLetGo()
        {
            rackHeld = false;
            if (!RackSprings) return;
            if (rackBack)
            {
                rackBack = false;
                OnRackForward();
            }
            rackValue = RackRestValue;
            rackBack = rackValue >= .9f;
        }

        protected virtual void LateUpdate()
        {
            if (!initialised) return;
            if (HeldByMe()) HandPoser.Request(InLeftHand(), FingerCurl.GunGrip);
            if (fitPending) RefitPosed();
            Scope?.Update(HeldByMe(), WantsZoom);
            if (devHoldable != null && devHoldable.isHeld && pocketVisual == null) EnsurePocketVisual();
            if (!rackHeld && RackSprings) rackValue = RackRestValue;
            if (!rackBone) return;
            if (!rackWrote || rackBone.localPosition != rackWritten) rackRest = rackBone.localPosition;
            if (rackValue <= .001f)
            {
                if (rackWrote) rackBone.localPosition = rackRest;
                rackWrote = false;
                rackDrawnValue = 0f;
                return;
            }
            rackDrawnValue = rackValue;
            Vector3 offset = RackPullDirection * (rackValue * RackTravelWorld);
            Transform parent = rackBone.parent;
            rackBone.localPosition = rackRest + (parent ? parent.InverseTransformVector(offset) : offset);
            rackWritten = rackBone.localPosition;
            rackWrote = true;
        }

        protected void Step(string step)
        {
            ApplyStep(step);
            if (devHoldable == null || devHoldable.isMine)
                GPhys.PhysNetwork.PhysNetworking.SendWeaponAction(devHoldable, "reloadstep", step);
        }

        internal void ReplayReloadStep(string step)
        {
            if (string.IsNullOrEmpty(step) || step.Length > 24) return;
            CacheParts();
            ApplyStep(step);
        }

        protected void MuzzleFlash(HL2FXLibrary.PlayerMuzzle type)
        {
            if (HL2FXLibrary.Ready && shootPoint) HL2FXLibrary.Instance.PlayerMuzzleFlash(shootPoint, type);
        }

        protected void PlayClip(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (audioSource != null && clip != null)
            {
                audioSource.pitch = pitch;
                audioSource.PlayOneShot(clip, volume);
            }
        }

        protected void PlaySound(string name, float volume = 1f) => PlayClip(GSounds.Get(name), volume);

        protected void PlayRandomSound(params string[] names)
        {
            if (names == null || names.Length == 0) return;
            PlayClip(GSounds.Get(names[Random.Range(0, names.Length)]));
        }

        protected void PlayRandomClip(AudioClip[] clips)
        {
            if (audioSource == null || clips == null || clips.Length == 0) return;
            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip != null)
            {
                audioSource.pitch = 1f;
                audioSource.PlayOneShot(clip);
            }
        }

        protected void FireScent()
        {
            if (shootPoint == null) return;
            ScentManager.CreateScent(
                ScentManager.ScentType.Position,
                ScentManager.Scents.Gunfire,
                shootPoint.position,
                2.5f,
                0.9f,
                true,
                shootPoint
            );
            ScentManager.CreateScent(
                ScentManager.ScentType.Position,
                ScentManager.Scents.Gunfire,
                shootPoint.position,
                0.5f,
                120f,
                true
            );
        }

        protected void FireBullet(BulletType type, bool leftHand = false, float damageMultiplier = 1f)
        {
            if (shootPoint == null) return;
            Vector3 aim = DesktopMouse.AimFrom(shootPoint.position, shootPoint.forward, maxRange);
            Vector3 finalPos = shootPoint.position + aim * maxRange;
            if (Physics.Raycast(shootPoint.position, aim, out RaycastHit hit, maxRange))
                finalPos = hit.point;
            var shots = ShootLibrary.Instance;
            if (!shots) return;
            shots.FireShot(type, shootPoint.position, finalPos,
                GorillaTagger.Instance.transform, null, shots.ShotDamageMultiplier(type, damage) * damageMultiplier,
                new List<Transform>() { transform }, devHoldable == null || devHoldable.isMine);
        }

        protected virtual void OnDisable()
        {
            if (Current == this) Current = null;
            StopQuickReload();
            Scope?.Off();
        }

        protected virtual void OnDestroy() => Scope?.Remove();

        internal override bool AddMapAmmo(int rounds) => HLVRAmmo.Give(PocketKind, rounds) > 0;

        public override int GetCurrentAmmo() => LoadedRounds;
        public override int GetMaxAmmo() => ClipSize;
        public override bool IsReloading() => quickReload != null;
        public override void StartReload() { }

        public override void DoRecoil(Transform hand)
        {
        }

        public override void ProcessHit(RaycastHit hit)
        {
            base.ProcessHit(hit);
        }
    }

    public abstract class HLVRMagFed : HLVRWeaponBase
    {
        protected bool hasMag = true;
        protected int magRounds;
        protected bool chambered = true;

        protected override int LoadedRounds => magRounds + (chambered ? 1 : 0);
        protected override string PocketPartName => "Clip";
        protected virtual string MagOutSound => "Pistol_MagRelease_DAv01r01";
        protected virtual string MagInSound => "Pistol_MagInsert_DAv01r01";
        protected virtual string RackBackSound => "Pistol_SlidePulled_DAv01";
        protected virtual string RackForwardSound => "Pistol_SlideReleased_DAv01";
        protected override string[] PocketGrabSounds => new[] { "Pistol_MagPickup_DAv01r01" };

        protected void InitMag()
        {
            magRounds = ClipSize;
            chambered = true;
            hasMag = true;
        }

        protected bool ConsumeChamber()
        {
            if (!chambered) return false;
            chambered = false;
            if (hasMag && magRounds > 0)
            {
                magRounds--;
                chambered = true;
            }
            else OnRanDry();
            return true;
        }

        protected virtual void OnRanDry() { }

        protected override void OnReleaseButton()
        {
            if (!hasMag) return;
            hasMag = false;
            int rounds = magRounds;
            magRounds = 0;
            EjectPocketItem(rounds, -transform.up * .6f);
            Step("magout");
        }

        protected override bool CanAccept() => !hasMag;

        protected override bool WantsQuickReload => (!hasMag || magRounds < ClipSize) && Reserve > 0 || !chambered && hasMag && magRounds > 0;

        protected override IEnumerator QuickReload()
        {
            if ((!hasMag || magRounds < ClipSize) && Reserve > 0)
            {
                if (hasMag)
                {
                    // gmod doesn't throw the leftovers away with the magazine, so neither do we.
                    KeepInHand(magRounds);
                    magRounds = 0;
                    int left = LeftInHand;
                    OnReleaseButton();
                    yield return new WaitForSeconds(.4f);
                    TakeInHand(ClipSize - left);
                }
                else TakeInHand(ClipSize);
                yield return new WaitForSeconds(.45f);
                LoadFromHand();
                yield return new WaitForSeconds(.3f);
            }
            if (!chambered && hasMag && magRounds > 0) yield return WorkRack();
        }

        protected override bool Accept(ref int rounds)
        {
            hasMag = true;
            magRounds = rounds;
            rounds = 0;
            Step("magin");
            return true;
        }

        protected override void OnRackBack()
        {
            chambered = false;
            Step("rackback");
        }

        protected override void OnRackForward()
        {
            if (hasMag && magRounds > 0)
            {
                magRounds--;
                chambered = true;
            }
            Step("rackfwd");
        }

        protected override void ApplyStep(string step)
        {
            switch (step)
            {
                case "magout": SetPartVisible("Clip", false); PlaySound(MagOutSound); break;
                case "magin": SetPartVisible("Clip", true); PlaySound(MagInSound); break;
                case "rackback": PlaySound(RackBackSound); break;
                case "rackfwd": PlaySound(RackForwardSound); break;
            }
        }
    }
}
