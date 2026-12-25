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
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types.Objects
{
    public class DisplacerCannon : MonoBehaviour
    {
        public AudioSource audioSource;
        public AudioClip shootSound;
        public AudioClip chargeSound;
        public Animator animator;
        public ParticleSystem shoot;
        public ParticleSystem charge;
        public bool isCharging = false;
        public GameObject displacerCannonProjectilePrefab;
        public static GameObject displacerCannonBoomPrefab;
        private static List<Transform> boneSearchList = new List<Transform>(32);

        // the holdable bit
        public GPhysHoldable holdable;


        private bool canShoot = true;
        private float fireCooldown = 1.2f;
        private float lastShotTime = 0f;
        private bool hasPlayedTriggerSound = false;
        private Transform handTransform = null;

        // the displacer bit
        public float displacerRadius = 10f;

        public float displacerDamage = 250f;

        public void Init()
        {
            Log.Info("Displacer Cannon Initialized!");
        }

        private void Start()
        {

            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();
        }

        public void Update()
        {
            bool inHand = holdable.isHeld && holdable.isMine;
            bool inLeftHand = false;

            if (inHand)
            {
                float triggerValue = DesktopMouse.Attack || Keyboard.current?.xKey.isPressed == true ? 1f :
                    ControllerInputPoller.TriggerFloat(inLeftHand ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand);

                if (triggerValue > 0.5f && !isCharging && canShoot)
                {
                    if (!hasPlayedTriggerSound)
                    {
                        StartCoroutine(Charge(inLeftHand));
                        hasPlayedTriggerSound = true;
                    }
                }
                else if (triggerValue <= 0.5f)
                {
                    hasPlayedTriggerSound = false;
                }

                if (!canShoot && Time.time - lastShotTime >= fireCooldown)
                {
                    canShoot = true;
                }
            }
            else
            {

            }
        }

        public IEnumerator Charge(bool leftHand)
        {
            if (isCharging)
                yield break;

            GPhys.PhysNetwork.PhysNetworking.SendWeaponAction(holdable, "displacercharge");
            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("displacer", "charge");

            isCharging = true;
            canShoot = false;
            Log.Info("Displacer Cannon Charging!");
            float duration = 1f;
            float elapsed = 0f;
            PlayChargeEffects();
            if (animator != null)
                animator.speed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                if (animator != null)
                    animator.speed = Mathf.Lerp(0f, 1f, elapsed / duration);
                yield return null;
            }
            if (animator != null)
                animator.speed = 1f;
            charge?.Stop();
            Shoot(leftHand);
            yield return new WaitForSeconds(0.2f);
            isCharging = false;
            lastShotTime = Time.time;
        }

        internal void PlayChargeEffects()
        {
            charge?.Play();
            if (audioSource != null && chargeSound != null) audioSource.PlayOneShot(chargeSound);
        }

        private void OnDisable()
        {
            isCharging = false;
            canShoot = true;
            if (animator != null) animator.speed = 1f;
        }

        public void Shoot(bool leftHand)
        {
            var mount = FindBone("Launch", transform) ?? transform;
            var launch = GPhys.PhysNetwork.PhysNetworking.AnnounceExplosiveLaunch(holdable, "displacershoot",
                mount.position, DesktopMouse.AimFrom(mount.position, -mount.up) * 30f);
            Launch(mount, launch, null, leftHand);
        }

        internal void ReplayLaunch(string sender, GPhys.PhysNetwork.PhysNetworking.ExplosiveLaunch launch)
        {
            var mount = FindBone("Launch", transform) ?? transform;
            if (launch.Seed == 0) launch = new(mount.position, -mount.up * 30f);
            Launch(mount, launch, sender, false);
        }

        private void Launch(Transform mount, GPhys.PhysNetwork.PhysNetworking.ExplosiveLaunch launch, string sender, bool leftHand)
        {
            charge?.Stop();
            if (audioSource && shootSound) audioSource.PlayOneShot(shootSound);
            shoot?.Play();

            if (sender == null)
            {
                EZBHaptic.GPhysHaptics.PlayWeaponHaptic("displacer", "fire");
                VibrationManager.GunshotVibration(leftHand);
            }
            if (!displacerCannonProjectilePrefab) return;
            var rotation = Quaternion.FromToRotation(-mount.up, launch.Velocity) * mount.rotation;
            var projectile = Instantiate(displacerCannonProjectilePrefab, launch.Origin, rotation);
            var flight = projectile.AddComponent<Projectile>();
            flight.cannon = this;
            flight.Authoritative = sender == null;
            flight.WaitForDetonation = sender != null && launch.Seed != 0;
            if (flight.Authoritative)
                flight.PublishDetonation = point => GPhys.PhysNetwork.PhysNetworking.PublishExplosiveEvent(launch, "detonate", point);
            else if (flight.WaitForDetonation)
            {
                foreach (var col in projectile.GetComponentsInChildren<Collider>()) col.enabled = false;
                GPhys.PhysNetwork.PhysNetworking.TrackExplosiveReplica(sender, launch, projectile, flight.DetonateAt);
            }
            if (projectile.TryGetComponent<Rigidbody>(out var body)) body.linearVelocity = launch.Velocity;
            Destroy(projectile, 25f);
        }

        public static Transform FindBone(string name, Transform targ)
        {
            boneSearchList.Clear();
            boneSearchList.Add(targ);

            while (boneSearchList.Count > 0)
            {
                var current = boneSearchList[boneSearchList.Count - 1];
                boneSearchList.RemoveAt(boneSearchList.Count - 1);
                if (current.name == name)
                    return current;

                for (int i = 0, count = current.childCount; i < count; i++)
                {
                    boneSearchList.Add(current.GetChild(i));
                }
            }
            return null;
        }

        public class Projectile : MonoBehaviour
        {
            public DisplacerCannon cannon;
            internal bool Authoritative = true, WaitForDetonation;
            internal System.Action<Vector3> PublishDetonation;
            private bool detonated;

            public void OnCollisionEnter(Collision collision)
            {
                if (WaitForDetonation) return;
                int layerMask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
                if ((layerMask & (1 << collision.gameObject.layer)) != 0) DetonateAt(transform.position);
            }

            internal void DetonateAt(Vector3 position)
            {
                if (detonated) return;
                detonated = true;
                if (displacerCannonBoomPrefab)
                    Destroy(Instantiate(displacerCannonBoomPrefab, position, Quaternion.identity), 4f);
                if (Authoritative)
                {
                    PublishDetonation?.Invoke(position);
                    var damaged = new HashSet<GNPC>();
                    foreach (var hit in Physics.OverlapSphere(position, cannon.displacerRadius))
                    {
                        var npc = hit.GetComponentInParent<GNPC>();
                        if (!npc || !damaged.Add(npc)) continue;
                        if (npc.maxHealth > 120 || npc.IsCombine || npc.isMachineryOrPowerful)
                            npc.TakeDamage(cannon.displacerDamage, LocalNickname());
                        else if (!GPhys.PhysNetwork.PhysNetworking.RouteDamageToPossession(npc, 120f, GTHealth.DamageType.Blast, "Displacer", "gib"))
                            npc.Gib();
                    }
                    ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Explosion,
                        position, 3.5f, 1.2f, true, transform);
                }
                Destroy(gameObject);
            }
        }
    }
}
