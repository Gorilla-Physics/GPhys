// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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

        // Holdable component
        public GPhysHoldable holdable;

        // Holdable fields
        private Rigidbody rb;

        private bool canShoot = true;
        private float fireCooldown = 1.2f;
        private float lastShotTime = 0f;
        private bool hasPlayedTriggerSound = false;
        private Transform handTransform = null;

        // Displacer effect fields
        public float displacerRadius = 10f;

        public float displacerDamage = 120f;

        public void Init()
        {
            Debug.Log("Displacer Cannon Initialized!");
        }

        private void Start()
        {
            rb = GetComponent<Rigidbody>();

            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();
        }

        public void Update()
        {
            bool inHand = holdable.InHand;
            bool inLeftHand = holdable.InLeftHand;

            if (inHand)
            {
                rb.isKinematic = true;

                float triggerValue = !Keyboard.current.xKey.isPressed
                    ? ControllerInputPoller.TriggerFloat(
                        inLeftHand
                            ? UnityEngine.XR.XRNode.LeftHand
                            : UnityEngine.XR.XRNode.RightHand
                    )
                    : 1f;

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
                rb.isKinematic = false;
            }
        }

        public IEnumerator Charge(bool leftHand)
        {
            if (isCharging)
                yield break;

            if (Photon.Pun.PhotonNetwork.InRoom && holdable != null)
            {
                GPhys.PhysNetwork.PhysNetworking.SendNetwEvent("holdableaction", holdable.ID, "displacercharge",
                    Photon.Pun.PhotonNetwork.LocalPlayer.UserId, leftHand.ToString());
            }
            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("displacer", "charge");

            isCharging = true;
            canShoot = false;
            Debug.Log("Displacer Cannon Charging!");
            float duration = 1f;
            float elapsed = 0f;
            charge?.Play();
            if (animator != null)
                animator.speed = 0f;
            if (audioSource != null && chargeSound != null)
                audioSource.PlayOneShot(chargeSound);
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

        public void Shoot(bool leftHand)
        {
            Debug.Log("Displacer Cannon Fired!");
            if (audioSource != null && shootSound != null)
                audioSource.PlayOneShot(shootSound);
            shoot?.Play();

            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("displacer", "fire");

            VibrationManager.GunshotVibration(leftHand);

            if (displacerCannonProjectilePrefab != null)
            {
                Transform launch = FindBone("Launch", this.transform) ?? this.transform;
                GameObject projectile = GameObject.Instantiate(displacerCannonProjectilePrefab, launch.position, launch.rotation);
                projectile.AddComponent<Projectile>().cannon = this;
                Rigidbody prb = projectile.GetComponent<Rigidbody>();
                if (prb != null)
                {
                    prb.AddForce(-launch.up * 30f, ForceMode.VelocityChange);
                }
            }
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

            public void Start()
            {
                Debug.Log("Displacer Cannon Projectile Launched!");
            }

            public void Update()
            {
            }

            public void OnCollisionEnter(Collision collision)
            {
                int layerMask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
                if ((layerMask & (1 << collision.gameObject.layer)) != 0)
                {
                    Debug.Log("Displacer Cannon Projectile Collided!");
                    if (displacerCannonBoomPrefab != null)
                    {
                        GameObject boom = GameObject.Instantiate(displacerCannonBoomPrefab, this.transform.position, Quaternion.identity);
                        GameObject.Destroy(boom, 4f);
                    }

                    Vector3 pos = transform.position;
                    Collider[] hits = Physics.OverlapSphere(pos, cannon.displacerRadius);
                    foreach (var hit in hits)
                    {
                        if (hit.TryGetComponent(out GNPC npc))
                        {
                            if (npc.maxHealth > 120 || npc.IsCombine || npc.isMachineryOrPowerful)
                            {
                                npc.TakeDamage(cannon.displacerDamage, LocalNickname());
                            }
                            else
                            {
                                BloodSystem.SplashBlood(npc.transform.position, 1f);
                                GibSystem.SpawnGibExplosion("GorillaGib", npc.transform.position, UnityEngine.Random.Range(3, 4), 15, 10);
                                npc.gameObject.Destroy();
                            }
                        }
                    }

                    ScentManager.CreateScent(
                        ScentManager.ScentType.Position,
                        ScentManager.Scents.Explosion,
                        pos,
                        3.5f,
                        1.2f,
                        true,
                        transform
                    );

                    Destroy(this.gameObject, 0.001f);
                }
            }
        }
    }
}
