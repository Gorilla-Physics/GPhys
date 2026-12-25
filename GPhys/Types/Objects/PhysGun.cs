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

using UnityEngine;
using GPhys.PhysNetwork;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace GPhys.Types.Objects
{
    public class PhysGun : MonoBehaviour
    {
        public Transform gunPoint;
        public LineRenderer lineRenderer;
        public float maxDistance = 20f;
        public float holdDistance = 5f;
        public float moveSpeed = 10f;

        public AudioSource sfxSource;
        public AudioSource loopsfxSource;

        public bool hasPlayedOpenSound = false;
        public bool hasPlayedCloseSound = false;

        public ParticleSystem launchParticles;

        public bool isGrabbing = false;

        private Rigidbody grabbedRigidbody;
        private Vector3 grabOffset;
        private bool originalGravity;

        private bool launchCooldownActive = false;
        private float launchCooldownTime = 4f;
        private float launchCooldownTimer = 0f;

        public void Update()
        {
            if (launchCooldownActive)
            {
                launchCooldownTimer -= Time.deltaTime;
                if (launchCooldownTimer <= 0f) launchCooldownActive = false;
            }

            var holdable = GetComponent<GPhysHoldable>();
            if (holdable && !holdable.isMine)
            {
                holdable.DrawRemoteUtilityBeam(gunPoint, lineRenderer);
                return;
            }
            if (!gunPoint || !holdable || !holdable.isHeld)
            {
                if (lineRenderer) lineRenderer.enabled = false;
                if (isGrabbing) Release();
                return;
            }

            bool desktop = HEVSuit.IsDesktop;
            var mouse = Mouse.current;
            var poller = ControllerInputPoller.instance;
            var leftHand = GorillaLocomotion.GTPlayer.Instance?.LeftHand.controllerTransform;
            bool left = leftHand && transform.IsChildOf(leftHand);
            bool firing = desktop ? DesktopMouse.Attack :
                poller && ControllerInputPoller.TriggerFloat(left ? XRNode.LeftHand : XRNode.RightHand) > .5f;
            bool launch = desktop ? DesktopMouse.Attack2Pressed :
                poller && (left ? poller.leftControllerSecondaryButton : poller.rightControllerSecondaryButton);
            float distanceInput = desktop ? (mouse?.scroll.ReadValue().y ?? 0f) * .008f :
                poller ? (left ? poller.leftControllerPrimary2DAxis.y : poller.rightControllerPrimary2DAxis.y) * Time.deltaTime : 0f;
            holdDistance = Mathf.Clamp(holdDistance + distanceInput, 1f, 30f);

            var view = desktop && Camera.main ? Camera.main.transform : gunPoint;
            var ray = new Ray(view.position, view.forward);
            if (isGrabbing && (!firing || !grabbedRigidbody && !PhysNetworking.IsGrabbingPlayer(holdable) ||
                grabbedRigidbody && PhysNetworking.LostGrabbedBody(grabbedRigidbody))) Release();
            if (firing && !launchCooldownActive)
            {
                if (!hasPlayedOpenSound) PlayClaw(3, true);
                if (!isGrabbing) TryGrab(holdable, ray);

                if (PhysNetworking.UpdateGrabbedPlayer(holdable,
                    ray.GetPoint(Mathf.Min(holdDistance, PhysNetworking.PhysicsGunPlayerReach)), out var playerPoint))
                    DrawLine(playerPoint);
                else if (grabbedRigidbody)
                {
                    grabbedRigidbody.linearVelocity = (ray.GetPoint(holdDistance) - grabOffset - grabbedRigidbody.position) * moveSpeed;
                    DrawLine(grabbedRigidbody.position + grabOffset);
                }
                else if (Physics.Raycast(ray, out var hit, maxDistance))
                    DrawLine(hit.point);
                else if (lineRenderer)
                    lineRenderer.enabled = false;

                if (isGrabbing && loopsfxSource && !loopsfxSource.isPlaying)
                    loopsfxSource.Play();
                if (isGrabbing && launch)
                {
                    if (grabbedRigidbody) LaunchObject(ray.direction);
                    else
                    {
                        PhysNetworking.ReleaseGrabbedPlayer(holdable, ray.direction);
                        Release();
                        PlayLaunchEffects();
                    }
                }
            }
            else
            {
                if (lineRenderer) lineRenderer.enabled = false;
                if (!launchCooldownActive && !hasPlayedCloseSound) PlayClaw(2, false);
            }
            holdable.UpdateUtilityBeam("physbeam", lineRenderer);
        }

        private void TryGrab(GPhysHoldable holdable, Ray ray)
        {
            bool hitSomething = Physics.Raycast(ray, out var hit, maxDistance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float playerRange = Mathf.Min(maxDistance, PhysNetworking.PhysicsGunPlayerReach);
            if (PhysNetworking.TryGrabPlayer(holdable, ray, playerRange, Mathf.Min(holdDistance, playerRange), hit))
            {
                isGrabbing = true;
                return;
            }

            if (hitSomething) Maps.Source.SourceFrozenProp.Grabbed(hit.collider);
            var body = Vehicles.Jalopy.PullCargo(ray, hit);
            bool cargo = body;
            if (!cargo && (!hitSomething || IsPlayerCollider(hit.collider))) return;
            if (!cargo) body = hit.rigidbody;
            if (!body || !PhysNetworking.TakeForGrab(body)) return;
            grabbedRigidbody = body;
            originalGravity = body.useGravity;
            body.useGravity = false;
            grabOffset = cargo ? Vector3.zero : hit.point - body.position;
            isGrabbing = true;

            var root = body.transform.root;
            if (root.TryGetComponent<CombineMine>(out var mine))
            {
                mine.launchedByPhysGun = false;
                mine.TryPickupPhysgun();
            }
            if (root.TryGetComponent<RollerMine>(out var roller)) roller.OnPhysGunPickup();
            if (root.TryGetComponent<StriderBuster>(out var buster))
                buster.GrabbedByPlayer(Release);
            Maps.Source.SourceEntityIO.WeaponHands(body, Maps.Source.SourceEntityIO.HandUse.Grab);
        }

        internal static bool IsPlayerCollider(Collider collider) => collider &&
            (collider.GetComponentInParent<VRRig>() || collider.GetComponentInParent<GorillaLocomotion.GTPlayer>());

        internal void ReplayClaw(bool open) => PlayClaw(open ? 3 : 2, open);

        private void PlayClaw(int clip, bool open)
        {
            PhysNetworking.SendWeaponAction(GetComponent<GPhysHoldable>(), "physclaws", open ? "1" : "0");
            hasPlayedOpenSound = open;
            hasPlayedCloseSound = !open;
            if (!sfxSource || Plugin.Instance.PhysGunSFX.Length <= clip) return;
            sfxSource.clip = Plugin.Instance.PhysGunSFX[clip];
            sfxSource.Play();
        }

        private void LaunchObject(Vector3 direction)
        {
            var body = grabbedRigidbody;
            var root = body.transform.root;
            Release();
            body.useGravity = true;
            body.linearVelocity = Vector3.zero;
            body.AddForce(direction * 270f, ForceMode.Impulse);
            if (root.TryGetComponent<ExplosiveObject>(out var explosive)) explosive.destructOnTouch = true;
            if (root.TryGetComponent<CombineMine>(out var mine)) mine.launchedByPhysGun = true;
            if (root.TryGetComponent<RollerMine>(out var roller)) roller.OnPhysGunDrop(true);
            if (root.TryGetComponent<StriderBuster>(out var buster)) buster.launchedByPlayer = true;
            Maps.Source.SourceEntityIO.WeaponHands(body, Maps.Source.SourceEntityIO.HandUse.Launch);
            PlayLaunchEffects();
        }

        private void PlayLaunchEffects()
        {
            if (launchParticles) launchParticles.Play();
            if (sfxSource && Plugin.Instance.PhysGunSFX.Length > 9)
            {
                sfxSource.clip = Plugin.Instance.PhysGunSFX[9];
                sfxSource.Play();
            }
            launchCooldownActive = true;
            launchCooldownTimer = launchCooldownTime;
        }

        private void Release()
        {
            PhysNetworking.ReleaseGrabbedPlayer(GetComponent<GPhysHoldable>());
            if (grabbedRigidbody)
            {
                var root = grabbedRigidbody.transform.root;
                if (root.TryGetComponent<CombineMine>(out var mine)) mine.TryDropPhysgun();
                if (root.TryGetComponent<RollerMine>(out var roller) && roller.m_bHeld) roller.OnPhysGunDrop(false);
                if (root.TryGetComponent<StriderBuster>(out var buster)) buster.ReleasedByPlayer();
                grabbedRigidbody.useGravity = originalGravity;
                Maps.Source.SourceEntityIO.WeaponHands(grabbedRigidbody, Maps.Source.SourceEntityIO.HandUse.Drop);
            }
            grabbedRigidbody = null;
            isGrabbing = false;
            if (loopsfxSource) loopsfxSource.Stop();
        }

        private void OnDisable()
        {
            if (isGrabbing) Release();
            if (lineRenderer) lineRenderer.enabled = false;
        }

        private void DrawLine(Vector3 point)
        {
            if (!lineRenderer) return;
            lineRenderer.enabled = true;
            lineRenderer.SetPosition(0, gunPoint.position);
            lineRenderer.SetPosition(1, point);
        }
    }
}
