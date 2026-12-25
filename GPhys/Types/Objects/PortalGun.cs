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
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace GPhys.Types.Objects
{
    // left click is a blue hole, right click is an orange one. e picks things up.
    // in vr: trigger, primary button, secondary button, on whichever hand has it.
    public sealed class PortalGun : GWeapon
    {
        internal static readonly GConsole.ConVar portalgun_fire_delay = new("portalgun_fire_delay", "0.2", "seconds between portals when you're mashing it");
        internal static readonly GConsole.ConVar portalgun_held_button_fire_delay = new("portalgun_held_button_fire_delay", "0.5", "seconds between portals when you just hold it down");
        internal static readonly GConsole.ConVar portalgun_max_mass = new("portalgun_max_mass", "85", "heaviest thing the portal gun will carry");

        internal static readonly Color Blue = new(.16f, .58f, 1f), Orange = new(1f, .5f, .08f);

        private const float ShotSpeed = 57f, SlowestShot = .6f, Reach = 3f, ClearHold = .7f, StateEvery = 4f;

        // measured round the handle by Tests/PortalGun/fit_grip.py.
        private static readonly FingerCurl Fist = new(.95f, .95f, .95f);

        // where a portal ended up, or where the shot died.
        internal readonly struct Placement
        {
            internal readonly bool orange, opens;
            internal readonly Vector3 point, normal, up;

            internal Placement(bool orange, bool opens, Vector3 point, Vector3 normal, Vector3 up)
            {
                this.orange = orange;
                this.opens = opens;
                this.point = point;
                this.normal = normal;
                this.up = up;
            }

            internal string Write() => (orange ? "1;" : "0;") + (opens ? "1;" : "0;") + Types.Networking.WeaponNetworkMessage.FormatVector(point) + ";" +
                Types.Networking.WeaponNetworkMessage.FormatVector(normal) + ";" + Types.Networking.WeaponNetworkMessage.FormatVector(up);

            internal static bool TryRead(string text, out Placement placement)
            {
                placement = default;
                var f = text?.Split(';');
                if (f == null || f.Length != 11 || f[0] is not ("0" or "1") || f[1] is not ("0" or "1")) return false;
                if (!Vector(f, 2, out var point) || !Vector(f, 5, out var normal) || !Vector(f, 8, out var up)) return false;
                if (point.sqrMagnitude > 1e10f || Mathf.Abs(normal.sqrMagnitude - 1f) > .02f || Mathf.Abs(up.sqrMagnitude - 1f) > .02f ||
                    Mathf.Abs(Vector3.Dot(normal, up)) > .02f) return false;
                placement = new Placement(f[0] == "1", f[1] == "1", point, normal, up);
                return true;
            }

            private static bool Vector(string[] f, int at, out Vector3 v) =>
                Types.Networking.WeaponNetworkMessage.TryReadVector(f[at] + ";" + f[at + 1] + ";" + f[at + 2], out v);
        }

        private readonly GunPortal[] portals = new GunPortal[2];
        private readonly int[] shots = new int[2];
        private readonly PlayerPropCarry carry = new();
        private readonly RaycastHit[] hits = new RaycastHit[32];

        private Animator animator;
        private Transform model, spine, shotTemplate;
        private Transform[] claws;
        private Renderer body;
        private LineRenderer beams;
        private ParticleSystem flash;
        private MaterialPropertyBlock glass;
        private Vector3 spineRest, handle, sway, lastView;
        private Quaternion spineTurn, lean;
        private string state;
        private bool ready, blueWasDown, orangeWasDown, useWasDown, swapWasDown, clearing, clawsOpen;
        private float nextShot, nextHeldShot, useSince, carryDistance, nextState;
        private int lastFired = -1, light;

        internal bool Carrying => carry.IsHolding;
        internal bool ClawsOpen => clawsOpen;
        internal string AnimationState => state;
        internal GunPortal PortalOf(bool orange) => portals[orange ? 1 : 0];
        private bool Mine => devHoldable && devHoldable.isMine;
        private bool Left => devHoldable && devHoldable.InLeftHand;

        internal void Prepare()
        {
            if (ready) return;
            ready = true;
            devHoldable ??= GetComponent<GPhysHoldable>();
            animator = GetComponentInChildren<Animator>(true);
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            model = transform.Find("Model");
            var grip = transform.Find("grip");
            handle = grip.localPosition;
            lean = grip.localRotation;
            Settle(Vector3.zero, Quaternion.identity);
            spine = HLVRWeaponBase.FindPart(transform, "Base");
            spineRest = spine.localPosition;
            spineTurn = spine.localRotation;
            shootPoint = HLVRWeaponBase.FindPart(transform, "muzzle");
            claws = new[] { HLVRWeaponBase.FindPart(transform, "claw1"), HLVRWeaponBase.FindPart(transform, "claw2"), HLVRWeaponBase.FindPart(transform, "claw3") };
            body = HLVRWeaponBase.FindPart(transform, "Body").GetComponent<Renderer>();
            light = Mathf.Max(0, Array.FindIndex(body.sharedMaterials, m => m && m.name.StartsWith("portalgun_glass")));
            beams = HLVRWeaponBase.FindPart(transform, "Beams").GetComponent<LineRenderer>();
            flash = HLVRWeaponBase.FindPart(transform, "Flash").GetComponent<ParticleSystem>();
            shotTemplate = HLVRWeaponBase.FindPart(transform, "Shot");
            beams.enabled = false;
            glass = new MaterialPropertyBlock();
            Tint();
        }

        private void OnEnable()
        {
            if (!ready) return;
            clawsOpen = false;
            blueWasDown = orangeWasDown = useWasDown = swapWasDown = true;   // whatever picked the gun isn't also a shot
            clearing = false;
            sway = Vector3.zero;
            lastView = Vector3.zero;
            nextState = 0f;
            state = "draw";   // the animator starts there by itself every time it's switched on
        }

        private void OnDisable()
        {
            if (carry.IsHolding) Drop();
            if (beams) beams.enabled = false;
        }

        private void OnDestroy()
        {
            carry.Release();
            Close(0, false);
            Close(1, false);
        }

        private void Update()
        {
            if (!ready) return;
            if (state != "idle" && state != "pickup")
            {
                var now = animator.GetCurrentAnimatorStateInfo(0);
                if (now.IsName(state) && now.normalizedTime >= 1f && !animator.IsInTransition(0)) Play("idle", .15f);
            }
            if (!Mine || !devHoldable.isHeld) return;
            if (HEVSuit.IsDesktop) DesktopInput();
            else HandInput();
            if (Time.time >= nextState) SendState();
        }

        private void DesktopInput()
        {
            Buttons(DesktopMouse.Attack, DesktopMouse.Attack2);
            if (DesktopMouse.Active && Keyboard.current?.rKey.wasPressedThisFrame == true) ClearPortals();
        }

        private void HandInput()
        {
            var pads = ControllerInputPoller.instance;
            if (!pads || Plugin.Instance.menuEnabled) return;
            bool left = Left;
            float Trigger(bool l) => ControllerInputPoller.TriggerFloat(l ? XRNode.LeftHand : XRNode.RightHand);

            // both hands on it and the other one pulls the trigger: it's that hand's gun now.
            bool swap = devHoldable.HasSupportGrip && Trigger(!left) > .5f;
            if (swap && !swapWasDown)
            {
                SwapHands();
                return;
            }
            swapWasDown = swap;

            Buttons(Trigger(left) > .5f, left ? pads.leftControllerPrimaryButton : pads.rightControllerPrimaryButton);

            bool use = left ? pads.leftControllerSecondaryButton : pads.rightControllerSecondaryButton;
            if (use && !useWasDown)
            {
                clearing = !Use();
                useSince = Time.time;
            }
            if (!use) clearing = false;
            if (clearing && Time.time - useSince > ClearHold)
            {
                clearing = false;
                ClearPortals();
            }
            useWasDown = use;
        }

        private void Buttons(bool blue, bool orange)
        {
            if (blue && Wants(!blueWasDown)) Fire(false);
            else if (orange && Wants(!orangeWasDown)) Fire(true);
            blueWasDown = blue;
            orangeWasDown = orange;
        }

        private bool Wants(bool fresh) => Time.time >= (fresh ? nextShot : nextHeldShot);

        internal void SwapHands()
        {
            bool left = !Left;
            if (carry.IsHolding) Drop();
            devHoldable.PutInHand(left);
            blueWasDown = orangeWasDown = useWasDown = swapWasDown = true;
            nextShot = nextHeldShot = Time.time + .25f;
            PhysNetworking.SendWeaponAction(devHoldable, "portalhand", left ? "1" : "0");
            GorillaTagger.Instance?.StartVibration(left, .3f, .06f);
        }

        private void Fire(bool orange)
        {
            nextShot = Time.time + portalgun_fire_delay.GetFloat();
            nextHeldShot = Time.time + Mathf.Max(portalgun_fire_delay.GetFloat(), portalgun_held_button_fire_delay.GetFloat());
            if (carry.IsHolding)
            {
                Deny();
                return;
            }
            lastShotTime = Time.time;
            var view = DesktopMouse.View(shootPoint);
            // in vr the barrel can be through the wall already, so start from the hand.
            Vector3 aim = view.forward, from = view == shootPoint ? transform.position : view.position;
            Placement placed;
            if (Trace(from, aim, 500f, out var hit))
            {
                bool fits = PortalPlacement.Fit(hit, aim, portals[orange ? 0 : 1], out var point, out var up);
                placed = new Placement(orange, fits, fits ? point : hit.point, hit.normal, fits ? up : PortalPlacement.UpFor(hit.normal, aim));
            }
            else placed = new Placement(orange, false, from + aim * 100f, -aim, PortalPlacement.UpFor(-aim, aim));
            PhysNetworking.SendWeaponAction(devHoldable, "portalfire", placed.Write());
            GorillaTagger.Instance?.StartVibration(Left, .5f, .08f);
            Shoot(placed);
        }

        private void Shoot(Placement placed)
        {
            int which = placed.orange ? 1 : 0;
            lastFired = which;
            Tint();
            Play("fire1");
            Noise(placed.orange ? "portalgun_shoot_red1" : "portalgun_shoot_blue1", .7f);
            var main = flash.main;
            main.startColor = placed.orange ? Orange : Blue;
            flash.Play();
            int serial = ++shots[which];
            float time = Mathf.Min(SlowestShot, Vector3.Distance(shootPoint.position, placed.point) / ShotSpeed);
            PortalShot.Launch(shotTemplate, shootPoint.position, placed.point, placed.orange ? Orange : Blue, time, shot =>
            {
                if (!this || shots[which] != serial) return;
                if (placed.opens) Open(placed, true);
                else shot.Fizzle(placed.normal);
            });
        }

        private void Open(Placement placed, bool loud)
        {
            int which = placed.orange ? 1 : 0;
            if (!portals[which]) portals[which] = GunPortal.Create(placed.orange);
            if (!portals[which]) return;
            portals[which].Place(placed.point, placed.normal, placed.up, loud);
            GunPortal.Link(portals[0], portals[1]);
        }

        private bool Close(int which, bool loud)
        {
            shots[which]++;
            if (!portals[which]) return false;
            portals[which].Remove(loud);
            portals[which] = null;
            return true;
        }

        internal void ClearPortals()
        {
            bool any = Close(0, true) | Close(1, true);
            lastFired = -1;
            Tint();
            if (!any)
            {
                Deny();
                return;
            }
            Play("fizzle");
            if (Mine) PhysNetworking.SendWeaponAction(devHoldable, "portalclear");
        }

        private void Deny()
        {
            Noise("portal_invalid_surface3", .3f);
            if (!carry.IsHolding) Play("fizzle");
            if (Mine) GorillaTagger.Instance?.StartVibration(Left, .15f, .05f);
        }

        // true when it did something with the press, so the suit doesn't try as well.
        internal bool Use()
        {
            if (carry.IsHolding)
            {
                Drop();
                return true;
            }
            var view = DesktopMouse.View(shootPoint);
            Vector3 from = view == shootPoint ? transform.position : view.position;
            if (Trace(from, view.forward, Reach, out var hit))
            {
                if (Grab(hit)) return true;
                if (PlayerPropCarry.TryGetTarget(hit.collider, out _, out _))
                {
                    Deny();   // too heavy, and bare hands don't get a go at it either
                    return true;
                }
            }
            if (!hit.collider || !hit.collider.GetComponentInParent<Door>()) Play("fizzle");
            return false;
        }

        private bool Grab(RaycastHit hit)
        {
            var thing = hit.rigidbody;
            if (!thing || thing.mass > portalgun_max_mass.GetFloat() || Maps.Source.SourceEntityIO.PhysGunLocked(thing)) return false;
            var player = GorillaLocomotion.GTPlayer.Instance;
            carryDistance = Mathf.Clamp(hit.collider.bounds.extents.magnitude + (HEVSuit.IsDesktop ? .9f : .3f), .5f, 2f);
            if (!carry.TryGrab(hit.collider, thing.worldCenterOfMass, Carrier, PlayerPosition,
                    player ? player.GetComponentsInChildren<Collider>() : Array.Empty<Collider>(), keepCarrierOffset: false)) return false;
            SetClaws(true);
            return true;
        }

        private void Drop()
        {
            carry.Release();
            SetClaws(false);
        }

        private Pose Carrier
        {
            get
            {
                var view = DesktopMouse.View(shootPoint);
                return new Pose(view.position + view.forward * carryDistance, view.rotation);
            }
        }

        private static Vector3 PlayerPosition => GorillaLocomotion.GTPlayer.Instance ? GorillaLocomotion.GTPlayer.Instance.transform.position : Vector3.zero;

        private void FixedUpdate()
        {
            if (!ready || !carry.IsHolding) return;
            carry.Follow(Carrier, PlayerPosition, ModdingLockedMeasures.isInModdedLobby, 2.5f);
            // it hit something, somebody took it, or it went through a portal without us.
            if (!carry.IsHolding) SetClaws(false);
        }

        internal void SetClaws(bool open)
        {
            if (!ready || clawsOpen == open) return;
            clawsOpen = open;
            if (gameObject.activeInHierarchy) Play(open ? "pickup" : "release");
            if (Mine) PhysNetworking.SendWeaponAction(devHoldable, "portalclaws", open ? "1" : "0");
        }

        private void SendState()
        {
            nextState = Time.time + StateEvery;
            // for anybody who walked in late.
            PhysNetworking.SendWeaponAction(devHoldable, "portalhand", Left ? "1" : "0");
            foreach (var portal in portals)
                if (portal) PhysNetworking.SendWeaponAction(devHoldable, "portalset", portal.Where.Write());
        }

        internal void ReplayAction(string action, string payload)
        {
            Prepare();
            switch (action)
            {
                case "portalfire" when Placement.TryRead(payload, out var fired): Shoot(fired); break;
                case "portalset" when Placement.TryRead(payload, out var there) && there.opens:
                    var had = portals[there.orange ? 1 : 0];
                    if (!had || (had.Where.point - there.point).sqrMagnitude > .0001f) Open(there, false);
                    break;
                case "portalclear": ClearPortals(); break;
                case "portalclaws" when payload is "0" or "1": SetClaws(payload == "1"); break;
                case "portalhand" when payload is "0" or "1" && Left != (payload == "1"): devHoldable.PutInHand(payload == "1"); break;
            }
        }

        private bool Trace(Vector3 from, Vector3 aim, float range, out RaycastHit hit)
        {
            hit = default;
            int count = Physics.RaycastNonAlloc(from, aim, hits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var at = hits[i].collider;
                if (hit.collider && hits[i].distance >= hit.distance || at.transform.IsChildOf(transform) || PhysGun.IsPlayerCollider(at)) continue;
                hit = hits[i];
            }
            return hit.collider;
        }

        private void Play(string clip, float fade = .06f)
        {
            state = clip;
            if (animator && animator.isActiveAndEnabled) animator.CrossFadeInFixedTime(clip, fade, 0, 0f);
        }

        private void Noise(string clip, float volume)
        {
            var sound = GSounds.Get(clip);
            if (!audioSource || !sound) return;
            audioSource.pitch = UnityEngine.Random.Range(.95f, 1.05f);
            audioSource.PlayOneShot(sound, volume);
        }

        private void Tint()
        {
            Color colour = lastFired < 0 ? new Color(.35f, .4f, .42f) : lastFired == 0 ? Blue : Orange;
            glass.SetColor("_BaseColor", colour);
            body.SetPropertyBlock(glass, light);
            beams.startColor = beams.endColor = colour;
        }

        private void LateUpdate()
        {
            if (!ready) return;
            if (devHoldable && devHoldable.isHeld && Mine) HandPoser.Request(Left, Fist);
            // these were made for a gun floating in front of a camera. a hand is holding this one, so it only gets some of the throw.
            float loose = HEVSuit.IsDesktop && Mine ? .35f : .12f;
            spine.localPosition = Vector3.Lerp(spineRest, spine.localPosition, loose);
            spine.localRotation = Quaternion.Slerp(spineTurn, spine.localRotation, loose);
            Sway();
            beams.enabled = clawsOpen;
            if (!clawsOpen) return;
            for (int i = 0; i < 6; i++) beams.SetPosition(i, i % 2 == 0 ? claws[i / 2].position : shootPoint.position);
        }

        private void Sway()
        {
            if (!Mine || !HEVSuit.IsDesktop || !Camera.main)
            {
                Settle(Vector3.zero, Quaternion.identity);
                return;
            }
            Vector3 view = Camera.main.transform.eulerAngles;
            if (lastView == Vector3.zero) lastView = view;
            float dt = Mathf.Max(Time.deltaTime, .0001f);
            var turn = new Vector3(Mathf.DeltaAngle(lastView.x, view.x), Mathf.DeltaAngle(lastView.y, view.y)) / dt;
            lastView = view;
            sway = Vector3.Lerp(sway, Vector3.ClampMagnitude(turn * -.012f, 3f), 1f - Mathf.Exp(-9f * dt));
            var player = GorillaLocomotion.GTPlayer.Instance;
            Vector3 moving = player ? player.RigidbodyVelocity : Vector3.zero;
            moving.y = 0f;
            float walk = Mathf.Clamp01(moving.magnitude / 5f), step = Time.time * 9f;
            Settle(new Vector3(Mathf.Sin(step * .5f) * .004f, Mathf.Sin(step) * .003f, 0f) * walk, Quaternion.Euler(sway.x, sway.y, sway.y * .5f));
        }

        // the handle leans across the palm so both fingers get round it, the other way over in the left hand.
        // done in here because hands are squashed, and tilting the whole gun under one bends it.
        private void Settle(Vector3 push, Quaternion swing)
        {
            var turn = swing * (Left ? Quaternion.Inverse(lean) : lean);
            model.localPosition = handle - turn * handle + push;
            model.localRotation = turn;
        }

        public override int GetCurrentAmmo() => -1;
        public override int GetMaxAmmo() => -1;
        public override bool IsReloading() => false;
        public override void Shoot(bool leftHand) { }
        public override void StartReload() { }
        public override void DoRecoil(Transform hand) { }
        internal override bool AddMapAmmo(int rounds) => false;
    }
}
