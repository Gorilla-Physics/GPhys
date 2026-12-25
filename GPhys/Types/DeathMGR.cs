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
using GPhys.Types.Maps;
using GPhys.Types.Patches;
using System;
using System.Collections;
using UnityEngine;

namespace GPhys.Types
{
    public static class DeathMGR
    {
        public static LayerMask ogLayer;
        private static GameObject deathCameraObj;
        private static Rigidbody deathCameraRb;
        public static bool alreadyDed = false;

        public static void KillPlayer()
        {
            if (GameModes.BeTheMonster.Active?.ReportLocalDefeat() == true) return;
            if (NpcPossession.Active) return;
            if (!ModdingLockedMeasures.isInModdedLobby)
            {
                GTHealth.Instance.currentHealth = GTHealth.Instance.maxHealth;
                GTHealth.Instance.currentShield = GTHealth.Instance.maxShield;
                VRGUI.Instance.UpdateHealth(GTHealth.Instance.currentHealth);
                VRGUI.Instance.UpdateShield(GTHealth.Instance.currentShield);
                GlobalEffects.ScreenEffects.Instance.FlashScreen(0.5f, Color.white);
                return;
            }

            try
            {
                if (alreadyDed)
                {
                    return;
                }
                alreadyDed = true;
                GTPlayer player = GTPlayer.Instance;
                GorillaTagger tagger = GorillaTagger.Instance;

                if (player == null || tagger == null)
                {
                    Log.Error("DeathMGR: GTPlayer or GorillaTagger instance is null.");
                    return;
                }
                if (GorillaTagger.Instance.mainCamera.GetComponent<Camera>() == null)
                {
                    Log.Error("DeathMGR: Main camera component is null.");
                    return;
                }

                Camera.main.GetComponent<AudioListener>().enabled = false;

                if (!Gore.GorillaGibber.BeginLocalDeath(GorillaTagger.Instance.rigidbody.velocity))
                    CreateDeathCamera(player, GorillaTagger.Instance.rigidbody.velocity * 2, GorillaTagger.Instance.mainCamera.GetComponent<Camera>());

                TeleportPatch.TeleportGTPlayer(new Vector3(0, 300, 0), false);

                ogLayer = Camera.main.cullingMask;
                Camera.main.cullingMask = 0;

                if (HEVSuit.Instance.hevEquiped)
                {
                    HEVSuit.Instance.StartCoroutine(HEVSuit.Instance.PlayFlatline());
                }

                tagger.StartCoroutine(ResetPlayerPos());
            }
            catch (Exception e)
            {
                Log.Error($"DeathMGR: An error occurred while killing the player: {e.Message}");
            }
        }

        private static void CreateDeathCamera(GTPlayer player, Vector3 vel, Camera camOg)
        {
            try
            {
                if (deathCameraObj != null)
                {
                    GameObject.Destroy(deathCameraObj);
                }

                deathCameraObj = new GameObject("DeathCameraPhysics");
                deathCameraObj.transform.position = camOg.transform.position;
                deathCameraObj.transform.rotation = camOg.transform.rotation;

                deathCameraRb = deathCameraObj.AddComponent<Rigidbody>();
                deathCameraRb.mass = 1f;
                deathCameraRb.useGravity = true;
                deathCameraRb.collisionDetectionMode = CollisionDetectionMode.Continuous;
                deathCameraRb.AddForce(vel, ForceMode.Impulse);

                var boxCollider = deathCameraObj.AddComponent<BoxCollider>();
                boxCollider.includeLayers = -1;
                boxCollider.size = new Vector3(0.5f, 0.5f, 0.5f);

             //   deathCameraObj.AddComponent<UprightAligner>();

                GameObject vrCameraObj = new GameObject("DeathCameraVR");
                vrCameraObj.transform.SetParent(deathCameraObj.transform);
                vrCameraObj.transform.localPosition = Vector3.zero;
                vrCameraObj.transform.localRotation = Quaternion.identity;

                var cam = vrCameraObj.AddComponent<Camera>();
                cam.stereoTargetEye = StereoTargetEyeMask.Both;
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.depth = 100;
                cam.fieldOfView = camOg.fieldOfView;
                cam.nearClipPlane = camOg.nearClipPlane;
                cam.farClipPlane = camOg.farClipPlane;
                cam.AddComponent<AudioListener>();

                vrCameraObj.AddComponent<DeathCamVRLook>().oldCamera = camOg;
            }
            catch (Exception e)
            {
                Log.Error($"DeathMGR: An error occurred while creating the death camera: {e.Message}");
            }
        }

        private static IEnumerator ResetPlayerPos()
        {
            GTPlayer player = GTPlayer.Instance;
            GorillaTagger tagger = GorillaTagger.Instance;

            if (player == null || tagger == null)
            {
                Log.Error("DeathMGR: GTPlayer or GorillaTagger instance is null.");
                yield break;
            }

            yield return new WaitForSeconds(1f);

            while (!InputHelpers.anyButtonPressed())
            {
                player.DoLaunch(Vector3.zero);
                yield return null;
            }

            Camera.main.cullingMask = ogLayer;
            Gore.GorillaGibber.EndLocalDeath();

            if (deathCameraObj != null)
            {
                Camera.main.GetComponent<AudioListener>().enabled = true;
                GameObject.Destroy(deathCameraObj);
                deathCameraObj = null;
                deathCameraRb = null;
            }

            var map = MapManager.Instance?.CurrentMap;
            if (map != null)
                TeleportPatch.TeleportGTPlayer(map.spawnPos);
            else if (GetNormalSpawnPosition() is Vector3 spawnPosition)
                TeleportPatch.TeleportGTPlayer(spawnPosition, true);
            else
                Log.Warn("DeathMGR: Could not find the normal spawn point.");

            GTHealth.LastPlayerSpawnTime = Time.time;

            GTHealth.Instance.currentHealth = GTHealth.Instance.maxHealth;
            GTHealth.Instance.currentShield = GTHealth.Instance.maxShield;
            VRGUI.Instance.UpdateHealth(GTHealth.Instance.currentHealth);
            VRGUI.Instance.UpdateShield(GTHealth.Instance.currentShield);
            alreadyDed = false;
        }

        internal static Vector3? GetNormalSpawnPosition()
        {
            var zoneManager = ZoneManagement.instance;
            if (zoneManager == null || zoneManager.activeZones.Count == 0) return null;
            if (zoneManager.activeZones[0] == GTZone.forest)
                return new Vector3(-68.59f, 12.09f, -83.96f);

            var joinTrigger = NetworkUtils.GetActiveJoinTrigger();
            return joinTrigger != null ? joinTrigger.transform.position : (Vector3?)null;
        }
    }

    public class DeathCamVRLook : MonoBehaviour
    {
        public Camera oldCamera;

        private void LateUpdate()
        {
            transform.localRotation = oldCamera.transform.rotation;
        }

        private void FixedUpdate()
        {
            transform.localRotation = oldCamera.transform.rotation;
        }
    }

    public class UprightAligner : MonoBehaviour
    {
        public float torqueStrength = 500f;
        public float damping = 20f;

        private Rigidbody rb;

        private void Start()
        {
            rb = GetComponent<Rigidbody>();
            rb.maxAngularVelocity = 100f;
        }

        private void FixedUpdate()
        {
            Vector3 currentUp = transform.up;
            Vector3 targetUp = -Vector3.forward;

            Vector3 axis = Vector3.Cross(currentUp, targetUp);
            float angle = Vector3.Angle(currentUp, targetUp);

            if (angle > 0.01f)
            {
                axis.Normalize();
                Vector3 torque = axis * angle * Mathf.Deg2Rad * torqueStrength;

                rb.angularVelocity *= (1f - Time.fixedDeltaTime * damping);
                rb.AddTorque(torque, ForceMode.Acceleration);
            }
        }
    }
}
