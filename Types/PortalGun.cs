using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Valve.VR;

namespace GPhys.Types
{
    public class PortalGun : MonoBehaviour
    {
        public Transform gunPoint;
        public LineRenderer lineRenderer;
        public float maxDistance = 50f;

        public AudioSource sfxSource;
        public AudioSource loopsfxSource;

        public GameObject bluePortalPrefab;
        public GameObject orangePortalPrefab;

        private GameObject bluePortalInstance;
        private GameObject orangePortalInstance;

        private bool hasPlayedOpenSound = false;
        private bool hasPlayedCloseSound = false;

        private int portalMode = 0;       

        public void Update()
        {
            var devHoldable = gameObject.GetComponent<DevHoldable>();
            bool inHand = devHoldable.InHand;
            bool inLeftHand = devHoldable.InLeftHand;
            var rb = this.gameObject.GetComponent<Rigidbody>();

            if (inHand)
            {
                rb.isKinematic = true;
                float triggerValue = ControllerInputPoller.TriggerFloat(inLeftHand ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand);

                if ((inLeftHand ? ControllerInputPoller.instance.leftControllerSecondaryButton : ControllerInputPoller.instance.rightControllerSecondaryButton))
                {
                    if (!hasPlayedOpenSound)
                    {
                        portalMode = 1 - portalMode;
                        sfxSource.clip = GPhys.Plugin.Instance.PhysGunSFX[3];
                        sfxSource.Play();
                        hasPlayedOpenSound = true;
                        hasPlayedCloseSound = false;
                    }
                }
                else
                {
                    hasPlayedOpenSound = false;
                }

                if (triggerValue > 0.5f)
                {
                    if (!hasPlayedOpenSound)
                    {
                        sfxSource.clip = GPhys.Plugin.Instance.PhysGunSFX[3];
                        sfxSource.Play();
                        hasPlayedOpenSound = true;
                        hasPlayedCloseSound = false;
                    }
                    TryPlacePortal();
                }
                else
                {
                    if (!hasPlayedCloseSound)
                    {
                        sfxSource.clip = GPhys.Plugin.Instance.PhysGunSFX[2];
                        sfxSource.Play();
                        hasPlayedOpenSound = false;
                        hasPlayedCloseSound = true;
                    }
                }

                Ray ray = new Ray(gunPoint.position, gunPoint.forward);
                if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
                {
                    lineRenderer.enabled = true;
                    lineRenderer.SetPosition(0, gunPoint.position);
                    lineRenderer.SetPosition(1, hit.point);
                }
                else
                {
                    lineRenderer.enabled = false;
                }
            }
            else
            {
                rb.isKinematic = false;
                lineRenderer.enabled = false;
            }
        }

        void TryPlacePortal()
        {
            Ray ray = new Ray(gunPoint.position, gunPoint.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
            {
                if (IsValidPortalSurface(hit))
                {
                    PlacePortal(hit.point, Quaternion.LookRotation(hit.normal), portalMode == 0);
                }
            }
        }

        bool IsValidPortalSurface(RaycastHit hit)
        {
            return true;
        }

        void PlacePortal(Vector3 position, Quaternion rotation, bool isBlue)
        {
            GameObject portalPrefab = isBlue ? bluePortalPrefab : orangePortalPrefab;
            ref GameObject portalInstance = ref (isBlue ? ref bluePortalInstance : ref orangePortalInstance);

            if (portalInstance == null)
            {
                portalInstance = Instantiate(portalPrefab, position, rotation);
            }
            else
            {
                portalInstance.transform.position = position;
                portalInstance.transform.rotation = rotation;
            }
        }
    }
}
