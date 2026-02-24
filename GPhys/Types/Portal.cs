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
using GPhys.Types.Objects;
using GPhys.Types.Patches;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static GPhys.Types.Objects.PortalObject;

namespace GPhys.Types
{
    [RequireComponent(typeof(BoxCollider))]
    public class Portal : MonoBehaviour
    {
        public Portal OtherPortal;
        public Color PortalColour;

        private LayerMask placementMask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

        private Transform testTransform;

        public static List<PortalObject> portalObjects = new List<PortalObject>();

        public bool IsPlaced = false;
        private Collider wallCollider;

        private new BoxCollider collider;
        public MirrorReflection mirrorReflection;

        private static Vector2 portalHalfExtents = new Vector2(1.0f, 2.0f);

        public PortalChecker thisPCheck;

        private GTPlayer cachedGTPlayer;
        private float gtPlayerWarpCooldown = 0f;
        private const float gtPlayerWarpDebounceTime = 0.2f; // seconds

        private void Awake()
        {
            collider = GetComponent<BoxCollider>();
        }

        private void Start()
        {
            portalHalfExtents = new Vector2(collider.size.x, collider.size.y);
            collider.enabled = false;
            collider.isTrigger = true;
            /*thisPCheck = new GameObject("PortalChecker").AddComponent<PortalChecker>();
            thisPCheck.transform.SetParent(transform);
            // set thisPCCheck to half the size of the portal
            var checkCollider = thisPCheck.gameObject.AddComponent<BoxCollider>();
            checkCollider.size = new Vector3(portalHalfExtents.x, portalHalfExtents.y, 0.1f);
            checkCollider.isTrigger = true;

            thisPCheck.transform.localPosition = Vector3.zero;
            thisPCheck.transform.localRotation = Quaternion.identity;*/
        }

        private void Update()
        {
            Vector3 portalPos = transform.position;

            for (int i = portalObjects.Count - 1; i >= 0; --i)
            {
                var obj = portalObjects[i];

                if (obj == null)
                {
                    portalObjects.RemoveAt(i);
                    continue;
                }

                if (obj.inPortal != this)
                    continue;

                Vector3 localPos = transform.InverseTransformPoint(obj.transform.position);

                float currentSide = localPos.z;

                Vector3 objPos = transform.InverseTransformPoint(portalObjects[i].transform.position);

                if (objPos.z > 0.0f)
                {
                    portalObjects[i].Warp();
                    Vector3 newLocalPos = transform.InverseTransformPoint(obj.transform.position);
                    obj.lastPortalSide = newLocalPos.z;
                }
                else
                {
                    obj.lastPortalSide = currentSide;
                }
            }

            if (mirrorReflection != null && mirrorReflection.linkedPortal != null && !collider.enabled)
            {
                OtherPortal = mirrorReflection.linkedPortal.transform.FindBone("View").GetComponent<Portal>();
                collider.enabled = true;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == GTPlayer.Instance.bodyCollider || other == GTPlayer.Instance.headCollider)
            {
                GTPlayer.Instance.WarpThroughPortal(this, OtherPortal);
            }
            PortalObject obj = other.GetComponent<PortalObject>();
            if (obj == null) return;
            if (!portalObjects.Contains(obj))
                portalObjects.Add(obj);

            if (!obj.insidePortal)
                obj.SetIsInPortal(this, OtherPortal);

            Vector3 portalNormal = transform.forward;
            Vector3 portalPosition = transform.position;
            obj.lastPortalSide = Vector3.Dot(obj.transform.position - portalPosition, portalNormal);

            if (other == null)
                return;

            /*GTPlayer gtplayer = other.transform.root.GetComponentInChildren<GTPlayer>();
            if (gtplayer != null)
            {
                if (other.transform == gtplayer.LeftHand.handFollower || other.transform == gtplayer.LeftHand.controllerTransform)
                {
                    GTHandPatch.DisableLeftHand = true;
                }
                else if (other.transform == gtplayer.RightHand.handFollower || other.transform == gtplayer.RightHand.controllerTransform)
                {
                    GTHandPatch.DisableRightHand = true;
                }
                Vector3 localPos = transform.InverseTransformPoint(gtplayer.transform.position);

                // if its close enough, disable body and head collider
                if (localPos.z > -0.2f)
                {
                    gtplayer.headCollider.enabled = false;
                    gtplayer.bodyCollider.enabled = false;
                }

                if (localPos.z > 0.0f)
                {
                    gtplayer.WarpThroughPortal(this, OtherPortal);
                    GTHandPatch.DisableLeftHand = false;
                    GTHandPatch.DisableRightHand = false;
                    gtplayer.headCollider.enabled = true;
                    gtplayer.bodyCollider.enabled = true;
                }
            }*/
        }

        private IEnumerator RemoveWarpFlagAfterDelay(GameObject obj, float delay)
        {
            yield return new WaitForSeconds(delay);
            var flag = obj.GetComponent<PortalObjectWarpedFlag>();
            if (flag != null)
                Destroy(flag);
        }

        private void OnTriggerExit(Collider other)
        {
            PortalObject obj = other.GetComponent<PortalObject>();
            if (obj == null) return;

            if (obj.inPortal == this || obj.inPortal == OtherPortal)
            {
                portalObjects.Remove(obj);
                obj.ExitPortal();
            }

            /*GTPlayer gtplayer = other.transform.root.GetComponentInChildren<GTPlayer>();
            if (gtplayer != null)
            {
                // Re-enable hand when it exits the portal
                if (other.transform == gtplayer.LeftHand.handFollower || other.transform == gtplayer.LeftHand.controllerTransform)
                {
                    GTHandPatch.DisableLeftHand = false;
                }
                else if (other.transform == gtplayer.RightHand.handFollower || other.transform == gtplayer.RightHand.controllerTransform)
                {
                    GTHandPatch.DisableRightHand = false;
                }
            }*/
        }

        public bool PlacePortal(Collider wallCollider, Vector3 pos, Quaternion rot)
        {
            testTransform.position = pos;
            testTransform.rotation = rot;
            testTransform.position -= testTransform.forward * 0.001f;

            FixOverhangs();
            FixIntersects();

            if (CheckOverlap())
            {
                this.wallCollider = wallCollider;
                transform.position = testTransform.position;
                transform.rotation = testTransform.rotation;

                gameObject.SetActive(true);
                IsPlaced = true;
                return true;
            }

            return false;
        }

        private void FixOverhangs()
        {
            var testPoints = new List<Vector3>
            {
                new Vector3(-1.1f,  0.0f, 0.1f),
                new Vector3( 1.1f,  0.0f, 0.1f),
                new Vector3( 0.0f, -2.1f, 0.1f),
                new Vector3( 0.0f,  2.1f, 0.1f)
            };

            var testDirs = new List<Vector3>
            {
                 Vector3.right,
                -Vector3.right,
                 Vector3.up,
                -Vector3.up
            };

            for (int i = 0; i < 4; ++i)
            {
                RaycastHit hit;
                Vector3 raycastPos = testTransform.TransformPoint(testPoints[i]);
                Vector3 raycastDir = testTransform.TransformDirection(testDirs[i]);

                if (Physics.CheckSphere(raycastPos, 0.05f, placementMask))
                {
                    break;
                }
                else if (Physics.Raycast(raycastPos, raycastDir, out hit, 2.1f, placementMask))
                {
                    var offset = hit.point - raycastPos;
                    testTransform.Translate(offset, Space.World);
                }
            }
        }

        private void FixIntersects()
        {
            var testDirs = new List<Vector3>
            {
                 Vector3.right,
                -Vector3.right,
                 Vector3.up,
                -Vector3.up
            };

            var testDists = new List<float> { 1.1f, 1.1f, 2.1f, 2.1f };

            for (int i = 0; i < 4; ++i)
            {
                RaycastHit hit;
                Vector3 raycastPos = testTransform.TransformPoint(0.0f, 0.0f, -0.1f);
                Vector3 raycastDir = testTransform.TransformDirection(testDirs[i]);

                if (Physics.Raycast(raycastPos, raycastDir, out hit, testDists[i], placementMask))
                {
                    var offset = (hit.point - raycastPos);
                    var newOffset = -raycastDir * (testDists[i] - offset.magnitude);
                    testTransform.Translate(newOffset, Space.World);
                }
            }
        }

        private bool CheckOverlap()
        {
            var checkExtents = new Vector3(0.9f, 1.9f, 0.05f);

            var checkPositions = new Vector3[]
            {
                testTransform.position + testTransform.TransformVector(new Vector3( 0.0f,  0.0f, -0.1f)),

                testTransform.position + testTransform.TransformVector(new Vector3(-1.0f, -2.0f, -0.1f)),
                testTransform.position + testTransform.TransformVector(new Vector3(-1.0f,  2.0f, -0.1f)),
                testTransform.position + testTransform.TransformVector(new Vector3( 1.0f, -2.0f, -0.1f)),
                testTransform.position + testTransform.TransformVector(new Vector3( 1.0f,  2.0f, -0.1f)),

                testTransform.TransformVector(new Vector3(0.0f, 0.0f, 0.2f))
            };

            var intersections = Physics.OverlapBox(checkPositions[0], checkExtents, testTransform.rotation, placementMask);

            if (intersections.Length > 1)
            {
                return false;
            }
            else if (intersections.Length == 1)
            {
                if (intersections[0] != collider)
                {
                    return false;
                }
            }

            bool isOverlapping = true;

            for (int i = 1; i < checkPositions.Length - 1; ++i)
            {
                isOverlapping &= Physics.Linecast(checkPositions[i],
                    checkPositions[i] + checkPositions[checkPositions.Length - 1], placementMask);
            }

            return isOverlapping;
        }

        public void RemovePortal()
        {
            gameObject.SetActive(false);
            IsPlaced = false;
        }

        public class PortalChecker : MonoBehaviour
        {
            private Portal portal;

            private void Awake()
            {
                portal = GetComponentInParent<Portal>();
            }

            private void OnTriggerEnter(Collider other)
            {
                Debug.Log("PortalChecker trigger entered by: " + other.name);
                PortalObject obj = other.GetComponent<PortalObject>();
                if (obj == null) return;
                // a replacement to the half extents thing
                Vector3 portalNormal = transform.forward;
                Vector3 portalPosition = transform.position;
                Vector3 objPosition = obj.transform.position;
                float currentSide = Vector3.Dot(objPosition - portalPosition, portalNormal);

                Vector3 localPos = transform.InverseTransformPoint(objPosition);
                portalNormal = portalNormal - localPos;

                obj.lastPortalSide = currentSide;
                obj.Warp();
            }
        }
    }
}
