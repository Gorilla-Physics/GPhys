using GPhys.Types.Abstracts;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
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
 
        private const float searchRadius = 15f;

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

            var devHoldable = gameObject.GetComponent<DevHoldable>();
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

            Transform cam = Camera.main != null ? Camera.main.transform : null;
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
                        rocketScript.SetTarget(bestTarget.transform.position);
                        continue;
                    }

                    rocketScript.SetTarget(cam.position + cam.forward * 1000f);
                }
            }
        }

        void LaunchRocket()
        {
            if (rocketPrefab == null || launchPoint == null)
                return;

            GameObject rocket = Instantiate(rocketPrefab, launchPoint.position, launchPoint.rotation);
            Rocket rocketScript = rocket.AddComponent<Rocket>();
            rocketScript.rb = rocket.GetComponent<Rigidbody>();
            ExplosiveObject rocketBoom = rocket.AddComponent<ExplosiveObject>();
            rocketBoom.destructOnTouch = true;
            rocketBoom.manualDetonation = false;
            rocketBoom.effect = rocket.transform.GetChild(0).GetComponent<ParticleSystem>();
            rocketBoom.source = rocket.gameObject.GetComponent<AudioSource>();
            rocketBoom.explosionDelay = 12f;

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
        }
    }
}
