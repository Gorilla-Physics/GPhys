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

using GPhys.Types.Objects.FlyingNPCs;
using UnityEngine;
using UnityEngine.UI;

namespace GPhys.Types.Objects
{
    public class DroneController : MonoBehaviour
    {
        public Image droneCamera;
        public Renderer droneRenderer;
        public Material droneCameraMaterial;

        public Drone attachedDrone;
        public ClassicManHack attachedManhack;

        public Texture2D PairingTexture;
        public Texture2D NoSignalTexture;

        private Drone[] cachedDrones;
        private ClassicManHack[] cachedManhacks;
        private float lastCacheTime = -10f, lastManhackCacheTime = -10f;
        private const float cacheInterval = 10f;

        public void Init()
        {
            droneCameraMaterial = new Material(Shader.Find("GorillaTag/UberShader"));
            droneCamera = GetComponentInChildren<Image>();
        }

        private void Update()
        {
            Vector3 leftJoystick = Plugin.GetJoystickAxis(true);
            Vector3 rightJoystick = Plugin.GetJoystickAxis(false);

            if (attachedDrone == null && attachedManhack == null)
            {
                if (ControllerInputPoller.instance.rightControllerTriggerButton)
                {
                    if (Time.time - lastCacheTime > cacheInterval || cachedDrones == null)
                    {
                        cachedDrones = FindObjectsOfType<Drone>();
                        lastCacheTime = Time.time;
                    }

                    Transform controllerT = ControllerInputPoller.instance.transform;
                    Drone closestDrone = null;
                    float minDist = float.MaxValue;

                    foreach (var drone in cachedDrones)
                    {
                        if (!drone) continue;
                        float d = Vector3.Distance(controllerT.position, drone.transform.position);
                        if (d < minDist)
                        {
                            minDist = d;
                            closestDrone = drone;
                        }
                    }

                    if (closestDrone != null)
                    {
                        attachedDrone = closestDrone;
                        return;
                    }

                    if (cachedManhacks == null || Time.time - lastManhackCacheTime > cacheInterval)
                    // FindObjectsOfType in Update. its on a timer so its FINE. its fine. its ten to ten and its fine
                    {
                        cachedManhacks = FindObjectsOfType<ClassicManHack>();
                        lastManhackCacheTime = Time.time;
                    }
                    var manhacks = cachedManhacks;
                    ClassicManHack closestManhack = null;

                    foreach (var m in manhacks)
                    {
                        if (!m) continue;
                        float d = Vector3.Distance(controllerT.position, m.transform.position);
                        if (d < minDist)
                        {
                            minDist = d;
                            closestManhack = m;
                        }
                    }

                    if (closestManhack != null)
                    {
                        attachedManhack = closestManhack;
                        attachedManhack.isRemoteControlled = true;
                        // do camera stuff
                        Camera cam = attachedDrone.droneCamera;
                        if (cam != null)
                        {
                            cam.targetTexture = new RenderTexture(540, 540, 16);
                            droneCameraMaterial.mainTexture = cam.targetTexture;
                            droneCamera.enabled = true;
                            droneCamera.material = droneCameraMaterial;
                        }
                        else
                        {
                            Log.Error("[DroneController] Drone camera is not assigned.");
                        }
                        return;
                    }
                }
                return;
            }

            Vector3 moveDirection = new Vector3(leftJoystick.x, 0, leftJoystick.y);
            Quaternion rotation = Quaternion.Euler(0, rightJoystick.x * 180, 0);

            if (attachedDrone != null)
            {
                attachedDrone.Move(moveDirection);
                attachedDrone.Rotate(rotation);
            }
            else if (attachedManhack != null)
            {
                Rigidbody rb = attachedManhack.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    Vector3 forward = rotation * Vector3.forward;
                    Vector3 control = (forward * moveDirection.z + transform.right * moveDirection.x) * attachedManhack.patrolSpeed;

                    rb.velocity = new Vector3(control.x, Mathf.Clamp(rb.velocity.y, -2f, 2f), control.z);
                    attachedManhack.transform.rotation = Quaternion.Slerp(attachedManhack.transform.rotation, rotation, Time.deltaTime * 5f);
                }
            }
        }
    }
}
