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

using GorillaLocomotion;
using GPhys.Abstracts;

using GPhys.Abstracts;

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using static GPhys.Types.Objects.Gonarch;

namespace GPhys.Types.Objects
{
    public enum RocketType
    {
        Normal,
        Mortar // gonarch mortar (looks like sperm), CUM LAUNCHER!!! :3333
    }

    public class RocketLauncher : MonoBehaviour
    {
        public Transform launchPoint;
        public GameObject rocketPrefab;
        public float launchCooldownTime = 2f;
        public AudioSource sfxSource;
        public ParticleSystem launchParticles;
        public AudioClip launchFireClip;
        public AudioClip rocketExplode;

        private bool launchCooldownActive = false;
        private float launchCooldownTimer = 0f;
        private List<GameObject> activeRockets = new List<GameObject>();
        private List<Rocket> activeRocketScripts = new List<Rocket>();

        public string ownerID = "";
        public bool isMine => !Photon.Pun.PhotonNetwork.InRoom || (Photon.Pun.PhotonNetwork.LocalPlayer.UserId == ownerID || ownerID == "");

        public RocketType rocketType = RocketType.Normal;

        private const float searchRadius = 15f;

        #region Normal Only stuff
        public GameObject laserObject;
        public LineRenderer laser;
        public Transform laserDot;
        #endregion

        public void Start()
        {
            laser = transform.FindBone("Laser").GetComponent<LineRenderer>();
            laserObject = laser.gameObject;
            laserDot = transform.FindBone("Dot");
            laserDot.GetChild(0).localPosition = Vector3.zero;
            laserObject.SetActive(false);
        }

        public void FixedUpdate() => UpdateLaser();
        public void LateUpdate() => UpdateLaser();

        public void UpdateLaser()
        {
            var devHoldable = gameObject.GetComponent<GPhysHoldable>();
            bool inLeftHand = devHoldable.InLeftHand;
            if (laserObject.activeSelf)
            {
                laser.SetPosition(0, laser.transform.position);
                // raycast from the laser to find where it hits on LayerMask.GetMask("Gorilla Object", "Default", "NoMirror")
                RaycastHit hit;
                if (Physics.Raycast(laser.transform.position, XRSettings.isDeviceActive ? inLeftHand ? GTPlayer.Instance.LeftHand.controllerTransform.forward : GTPlayer.Instance.RightHand.controllerTransform.forward : GTPlayer.Instance.headCollider.transform.forward, out hit, int.MaxValue, LayerMask.GetMask("Gorilla Object", "Default", "NoMirror")))
                {
                    laser.SetPosition(1, hit.point);
                    laserDot.position = laser.GetPosition(1);
                }
                else
                {
                    laser.SetPosition(1, laser.transform.position + transform.forward * 100f);
                    laserDot.position = laser.transform.position + transform.forward * 100f;
                }
            }
        }

        public void Update()
        {
            if (launchCooldownActive)
            {
                launchCooldownTimer -= Time.deltaTime;
                if (launchCooldownTimer <= 0f)
                {
                    launchCooldownActive = false;
                }
            }

            if(GetComponent<GPhysHoldable>().InHand && !laserObject.activeSelf && rocketType == RocketType.Normal)
            {
                laserObject.SetActive(true);
            }
            else if ((!GetComponent<GPhysHoldable>().InHand || rocketType != RocketType.Normal) && laserObject.activeSelf)
            {
                laserObject.SetActive(false);
            }

            ownerID = GetComponent<GPhysHoldable>()?.ownerUserId ?? "";

            UpdateLaser();

            var devHoldable = gameObject.GetComponent<GPhysHoldable>();
            bool inHand = devHoldable.InHand;
            bool inLeftHand = devHoldable.InLeftHand;
            var rb = gameObject.GetComponent<Rigidbody>();

            if (inHand)
            {
                rb.isKinematic = true;
                float triggerValue = ControllerInputPoller.TriggerFloat(inLeftHand ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand);
                if (triggerValue > 0.5f && !launchCooldownActive)
                {
                    LaunchRocket();
                }
            }
            else
            {
                rb.isKinematic = false;
            }

            Transform cam = isMine ? Camera.main != null ? Camera.main.transform : null : Plugin.Instance.FindPlayerVRRigByID(ownerID).rightHand.rigTarget;
            if (cam != null)
            {
                for (int i = activeRocketScripts.Count - 1; i >= 0; i--)
                {
                    var rocketScript = activeRocketScripts[i];
                    if (rocketScript == null)
                    {
                        activeRocketScripts.RemoveAt(i);
                        activeRockets.RemoveAt(i);
                        continue;
                    }

                    Vector3 rocketPos = rocketScript.transform.position;
                    int hitCount = Plugin.SpawnedGNPCs.Count;

                    GNPC bestTarget = null;
                    float bestScore = float.MinValue;
                    for (int h = 0; h < hitCount; h++)
                    {
                        GNPC npc = Plugin.SpawnedGNPCs_GNPCType[h];
                        if (npc == null) continue;

                        float distSqr = (npc.transform.position - rocketPos).sqrMagnitude;
                        if (distSqr > searchRadius * searchRadius) continue;

                        float score = npc.maxHealth - distSqr * 0.01f;
                        if (score > bestScore)
                        {
                            bestTarget = npc;
                            bestScore = score;
                        }
                    }

                    if (bestTarget != null)
                    {
                        Vector3 leadPos = bestTarget.transform.position;
                        if (bestTarget.GetComponent<Rigidbody>())
                        {
                            float rocketSpeed = rocketScript.speed;
                            Vector3 toTarget = bestTarget.transform.position - rocketScript.transform.position;
                            float timeToTarget = toTarget.magnitude / rocketSpeed;
                            leadPos += bestTarget.GetComponent<Rigidbody>().velocity * timeToTarget;
                        }
                        rocketScript.SetTarget(leadPos);
                        continue;
                    }

                    Transform head = XRSettings.isDeviceActive ? inLeftHand ? GTPlayer.Instance.LeftHand.controllerTransform : GTPlayer.Instance.RightHand.controllerTransform : GTPlayer.Instance.headCollider.transform;
                    rocketScript.SetTarget(laserDot.position);
                }
            }
        }

        public void LaunchRocket()
        {
            if (rocketPrefab == null || launchPoint == null)
                return;

            var devHoldable = gameObject.GetComponent<GPhysHoldable>();
            if (Photon.Pun.PhotonNetwork.InRoom && devHoldable != null)
            {
                GPhys.PhysNetwork.AddonMain.SendNetwEvent("holdableaction", devHoldable.ID, "launchrocket",
                    Photon.Pun.PhotonNetwork.LocalPlayer.UserId);
            }

            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("rocket", "recoil");

            switch (rocketType)
            {
                case RocketType.Normal:
                    GameObject rocket = Instantiate(rocketPrefab, launchPoint.position, launchPoint.rotation);
                    Rocket rocketScript = rocket.AddComponent<Rocket>();
                    rocketScript.rb = rocket.GetComponent<Rigidbody>();
                    ExplosiveObject rocketBoom = rocket.AddComponent<ExplosiveObject>();
                    rocketBoom.destructOnTouch = true;
                    rocketBoom.manualDetonation = false;
                    rocketBoom.effect = rocket.transform.GetChild(0).GetComponent<ParticleSystem>();
                    rocketBoom.source = rocket.gameObject.GetComponent<AudioSource>();
                    rocketBoom.explosionDelay = 12f;
                    rocketBoom.frameBeforeDestroy = () =>
                    {
                        rocketBoom.transform.Find("Missile Rocket").Find("Fire Small").SetParent(null);
                    };

                    VibrationManager.RocketLaunchVibration(true);
                    VibrationManager.RocketLaunchVibration(false);

                    if (rocketScript != null)
                    {
                        Transform cam = Camera.main != null ? Camera.main.transform : null;
                        if (cam != null)
                        {
                            rocketScript.SetTarget(cam.position + cam.forward * 1000f);
                        }
                    }

                    if (launchParticles != null)
                    {
                        launchParticles.Play();
                    }

                    if (sfxSource != null && launchFireClip != null)
                    {
                        sfxSource.clip = launchFireClip;
                        sfxSource.Play();
                    }
                    else if (sfxSource != null && launchFireClip == null)
                    {
                        sfxSource.Play();
                    }

                    launchCooldownActive = true;
                    launchCooldownTimer = launchCooldownTime;

                    activeRockets.Add(rocket);
                    activeRocketScripts.Add(rocketScript);
                    break;

                case RocketType.Mortar:
                    Vector3 forward = launchPoint.up;
                    SpawnMortar(launchPoint.position, launchPoint.rotation, forward * 20);
                    VibrationManager.RocketLaunchVibration(true);
                    VibrationManager.RocketLaunchVibration(false);
                    if (launchParticles != null)
                    {
                        launchParticles.Play();
                    }
                    if (sfxSource != null && launchFireClip != null)
                    {
                        sfxSource.clip = launchFireClip;
                        sfxSource.Play();
                    }
                    else if (sfxSource != null && launchFireClip == null)
                    {
                        sfxSource.Play();
                    }
                    launchCooldownActive = true;
                    launchCooldownTimer = (launchCooldownTime * 0.5f);
                    break;
            }
        }

        public void SpawnMortar(Vector3 spawn, Quaternion rotation, Vector3 velocity)
        {
            if (Plugin.Instance.mortarPrefab != null && launchPoint.position != null)
            {
                GameObject mortarObj = Instantiate(
                    Plugin.Instance.mortarPrefab,
                    spawn,
                    rotation
                );
                Rigidbody mortarRb = mortarObj.GetComponent<Rigidbody>();
                GonarchMortar mortarScript = mortarObj.AddComponent<GonarchMortar>();
                if (mortarRb != null)
                {
                    mortarRb.AddForce(velocity, ForceMode.VelocityChange);
                }
                mortarScript.damage = 250;
                mortarScript.baseGon = null;
                mortarScript.Init();
            }
        }
    }
}
