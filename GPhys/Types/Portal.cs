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
using GPhys.Types.Objects;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    [RequireComponent(typeof(BoxCollider))]
    public class Portal : MonoBehaviour
    {
        public Portal OtherPortal;
        public Color PortalColour;

        private LayerMask placementMask;

        private Transform testTransform;

        public static List<PortalObject> portalObjects = new List<PortalObject>();
        private static readonly List<Portal> activePortals = new();
        internal static IReadOnlyList<Portal> ActivePortals => activePortals;
        private static readonly RaycastHit[] handHits = new RaycastHit[16];

        public bool IsPlaced = false;
        private Collider wallCollider;

        private new BoxCollider collider;
        public MirrorReflection mirrorReflection;

        public PortalChecker thisPCheck;

        private Dictionary<PortalObject, Vector3> nearby;
        private GTPlayer trackedPlayer;
        private Vector3 lastPlayerPoint;
        private bool playerSampled;

        internal PortalPose Pose => new PortalPose(transform);
        internal Collider Wall => wallCollider;

        internal Vector2 Radius => new Vector2(
            Mathf.Max(.01f, Mathf.Abs(collider.size.x * transform.lossyScale.x) * .5f),
            Mathf.Max(.01f, Mathf.Abs(collider.size.z * transform.lossyScale.z) * .5f));

        private void Awake()
        {
            nearby = new Dictionary<PortalObject, Vector3>();
            placementMask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
            collider = GetComponent<BoxCollider>();
            collider.enabled = false;
        }

        private void FixedUpdate()
        {
            if (mirrorReflection && mirrorReflection.linkedPortal && mirrorReflection.linkedPortal.tuffrender)
                OtherPortal = mirrorReflection.linkedPortal.tuffrender.GetComponent<Portal>();
            if (!IsPlaced || !OtherPortal || !OtherPortal.IsPlaced || !OtherPortal.isActiveAndEnabled)
            {
                ClearContacts();
                return;
            }

            var pose = Pose;
            Vector2 radius = Radius;
            if (!wallCollider && Physics.Raycast(pose.Center + pose.Normal * .16f, -pose.Normal, out var support,
                .22f, placementMask, QueryTriggerInteraction.Ignore) && (!support.rigidbody || support.rigidbody.isKinematic) &&
                Vector3.Dot(support.normal, pose.Normal) > .8f)
                wallCollider = support.collider;

            for (int i = PortalObject.allPortalObjects.Count - 1; i >= 0; --i)
            {
                var obj = PortalObject.allPortalObjects[i];
                if (!obj || !obj.isActiveAndEnabled || !obj.Body || obj.Body.isKinematic) continue;
                Vector3 point = obj.Body.worldCenterOfMass;
                Vector3 previous = nearby.TryGetValue(obj, out var last)
                    ? last : point - obj.Body.linearVelocity * Time.fixedDeltaTime;
                float side = pose.Side(point);
                bool near = Mathf.Abs(side) <= obj.Clearance + .2f && pose.Contains(point, radius);
                bool crossed = pose.Crosses(previous, point, radius);
                if ((near && side >= -.04f || crossed) && !obj.insidePortal)
                    obj.SetIsInPortal(this, OtherPortal);
                if (obj.inPortal == this && !obj.isWarping && crossed)
                {
                    nearby.Remove(obj);
                    obj.Warp();
                    continue;
                }
                if (near)
                    nearby[obj] = point;
                else
                {
                    nearby.Remove(obj);
                    if (obj.inPortal == this) obj.ExitPortal();
                }
            }
            UpdatePlayer(pose, radius);
        }

        private void UpdatePlayer(PortalPose pose, Vector2 radius)
        {
            var player = GTPlayer.Instance;
            if (!player || !player.bodyCollider || !player.bodyCollider.enabled || !player.bodyCollider.gameObject.activeInHierarchy)
            {
                playerSampled = false;
                return;
            }
            Vector3 point = player.bodyCollider.bounds.center;
            if (trackedPlayer != player)
            {
                trackedPlayer = player;
                playerSampled = false;
            }
            var normal = pose.Normal;
            var absoluteNormal = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
            float skin = wallCollider ? Vector3.Dot(absoluteNormal, player.bodyCollider.bounds.extents) + .06f : .035f;
            Vector2 aperture = new Vector2(Mathf.Max(.01f, radius.x - .2f), Mathf.Max(.01f, radius.y - .2f));
            if (playerSampled && pose.Crosses(lastPlayerPoint, point, aperture, skin))
            {
                player.WarpThroughPortal(this, OtherPortal);
                point = player.bodyCollider.bounds.center;
            }
            playerSampled = true;
            lastPlayerPoint = point;
        }

        private void OnEnable() => activePortals.Add(this);

        private void OnDisable()
        {
            activePortals.Remove(this);
            ClearContacts();
        }

        internal static bool CanTrackHand(Vector3 head, Vector3 previous, Vector3 tracked, float size, LayerMask mask)
        {
            foreach (var portal in activePortals)
            {
                if (!portal.IsPlaced || !portal.OtherPortal || !portal.OtherPortal.IsPlaced ||
                    !portal.OtherPortal.isActiveAndEnabled || !portal.wallCollider) continue;
                var radius = portal.Radius - Vector2.one * size;
                if (radius.x <= 0f || radius.y <= 0f || !portal.Pose.Crosses(head, tracked, radius)) continue;
                var movement = tracked - previous;
                if (movement.sqrMagnitude < .000001f) return true;
                int count = Physics.SphereCastNonAlloc(previous, size, movement.normalized, handHits, movement.magnitude,
                    mask, QueryTriggerInteraction.Ignore);
                if (count == handHits.Length) continue;
                bool blocked = false;
                for (int i = 0; i < count; ++i)
                    if (handHits[i].collider != portal.wallCollider)
                    {
                        blocked = true;
                        break;
                    }
                if (!blocked) return true;
            }
            return false;
        }

        // it's on a different wall now, so whatever it knew about the old one is wrong.
        internal void Moved()
        {
            ClearContacts();
            wallCollider = null;
        }

        private void ClearContacts()
        {
            if (nearby == null) return;
            foreach (var obj in nearby.Keys)
                if (obj && obj.inPortal == this) obj.ExitPortal();
            nearby.Clear();
            playerSampled = false;
        }

        public bool PlacePortal(Collider wallCollider, Vector3 pos, Quaternion rot)
        {
            if (!testTransform)
            {
                testTransform = new GameObject("Portal placement").transform;
                testTransform.SetParent(transform.parent, false);
            }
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

        private void OnDestroy()
        {
            if (testTransform) Destroy(testTransform.gameObject);
        }

        public class PortalChecker : MonoBehaviour { }
    }
}
