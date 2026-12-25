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

using GPhys.Types.Studio;
using System.Collections.Generic;
using System.ComponentModel;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Ragdoll : MonoBehaviour
    {
        public bool isStrider;
        public bool Initialized { get; private set; }

        static PhysicsMaterial bodyMaterial;
        static PhysicsMaterial BodyMaterial => bodyMaterial ? bodyMaterial : bodyMaterial = new PhysicsMaterial("GPhys Ragdoll")
        {
            dynamicFriction = .6f, staticFriction = .75f, bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Average, bounceCombine = PhysicsMaterialCombine.Minimum
        };


        public void Update()
        {
            // this makes the skinned mesh renderer happy
            transform.position = new Vector3(transform.position.x, transform.position.y + 0.0001f, transform.position.z);
            // dont know why, but im assuming this small movement forces the skinned mesh renderer to update properly
        }

        internal static bool IsHelperBody(Transform root, Rigidbody rb)
        {
            if (!root || !rb) return false;
            if (rb.transform == root)
                return root.GetComponentsInChildren<Rigidbody>(true).Length > 1;
            if (rb.mass > .05f) return false;
            bool ancestor = false;
            foreach (var other in root.GetComponentsInChildren<Rigidbody>(true))
            {
                if (!other || other == rb || !other.transform.IsChildOf(rb.transform)) continue;
                ancestor = true;
                break;
            }
            if (!ancestor) return false;
            foreach (var col in rb.GetComponents<Collider>())
                if (col && col.enabled && HasUsefulSize(col)) return false;
            return true;
        }

        public void Start()
        {
            if (GetComponentInParent<StudioRig>(true) is StudioRig rig)
            {
                Log.Info($"Studio model: {rig.Face.Key}");
                if (!Initialized) Initialize();
                return;
            }
            Rigidbody[] rbs = GetComponentsInChildren<Rigidbody>();
            for (int i = 0; i < rbs.Length; i++)
            {
                RagdollBone bone = rbs[i].gameObject.AddComponent<RagdollBone>();
                bone.rb = rbs[i];
                bone.isStrider = isStrider;
            }
        }

        public void Initialize()
        {
            if (Initialized) return;
            Initialized = true;

            Physics.SyncTransforms();
            var bodies = new List<Rigidbody>();
            var bodySet = new HashSet<Rigidbody>();
            foreach (var rb in GetComponentsInChildren<Rigidbody>(true))
            {
                if (!rb) continue;
                if (IsHelperBody(transform, rb))
                {
                    rb.isKinematic = true;
                    foreach (var helperCollider in rb.GetComponents<Collider>()) helperCollider.enabled = false;
                    continue;
                }
                if (!rb.gameObject.activeInHierarchy) continue;
                bodies.Add(rb);
                bodySet.Add(rb);
            }
            if (bodies.Count == 0) return;

            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (renderer) renderer.updateWhenOffscreen = true;

            var bodyColliders = new Dictionary<Rigidbody, List<Collider>>();
            var allColliders = new List<Collider>();
            var validColliders = new List<Collider>();
            foreach (var rb in bodies) bodyColliders[rb] = new List<Collider>();

            foreach (var col in GetComponentsInChildren<Collider>(true))
            {
                if (!col || !col.enabled || !col.gameObject.activeInHierarchy) continue;
                var owner = NearestBody(col.transform, bodySet);
                if (!owner)
                {
                    continue;
                }
                if (col.isTrigger || !HasUsefulSize(col))
                {
                    col.enabled = false;
                    continue;
                }
                bodyColliders[owner].Add(col);
                validColliders.Add(col);
                allColliders.Add(col);
            }

            float fallbackRadius = .08f, fallbackHeight = .3f;
            if (validColliders.Count > 0)
            {
                var sizes = new List<float>();
                foreach (var col in validColliders) sizes.Add(col.bounds.extents.magnitude * 2f);
                sizes.Sort();
                float median = sizes[sizes.Count / 2];
                fallbackRadius = Mathf.Clamp(median * .18f, .015f, .25f);
                fallbackHeight = Mathf.Clamp(median * .75f, fallbackRadius * 2.2f, 1.5f);
            }
            else
            {
                var rend = GetComponentInChildren<Renderer>();
                if (rend)
                {
                    var size = rend.bounds.size;
                    fallbackRadius = Mathf.Clamp(Mathf.Min(size.x, size.z) * .12f, .02f, .22f);
                    fallbackHeight = Mathf.Clamp(size.y * .28f, fallbackRadius * 2.2f, 1.2f);
                }
            }
            foreach (var rb in bodies)
            {
                if (bodyColliders[rb].Count > 0) continue;
                var col = rb.gameObject.AddComponent<CapsuleCollider>();
                col.radius = fallbackRadius;
                col.height = Mathf.Max(fallbackHeight, fallbackRadius * 2.1f);
                col.direction = LongAxis(rb.transform);
                bodyColliders[rb].Add(col);
                validColliders.Add(col);
                allColliders.Add(col);
            }

            foreach (var rb in bodies)
            {
                if (rb.GetComponent<CharacterJoint>()) continue;
                foreach (var oldJoint in rb.GetComponents<ConfigurableJoint>())
                {
                    if (!oldJoint) continue;
                    if (Application.isPlaying) Destroy(oldJoint);
                    else DestroyImmediate(oldJoint);
                }
            }
            Rigidbody rootBody = null;
            foreach (var rb in bodies)
            {
                if (NearestBody(rb.transform.parent, bodySet) != null) continue;
                if (rootBody == null || rb.mass > rootBody.mass) rootBody = rb;
            }
            foreach (var rb in bodies)
            {
                var parent = NearestBody(rb.transform.parent, bodySet);
                if (!parent)
                {
                    if (rb == rootBody || !rootBody)
                    {
                        var rootJoint = rb.GetComponent<CharacterJoint>();
                        if (rootJoint)
                        {
                            if (Application.isPlaying) Destroy(rootJoint);
                            else DestroyImmediate(rootJoint);
                        }
                        continue;
                    }
                    parent = rootBody;
                }
                if (!parent || parent == rb) continue;
                var character = rb.GetComponent<CharacterJoint>();
                if (!character)
                {
                    character = rb.gameObject.AddComponent<CharacterJoint>();
                    character.connectedBody = parent;
                    ApplyLimits(character, rb.name);
                }
                else if (character.connectedBody == null || !bodySet.Contains(character.connectedBody))
                {
                    character.connectedBody = parent;
                }
            }

            foreach (var rb in bodies)
            {
                foreach (var joint in rb.GetComponents<CharacterJoint>())
                {
                    if (!joint || joint.connectedBody == null || !bodySet.Contains(joint.connectedBody)) continue;
                    if (joint.lowTwistLimit.limit == 0f && joint.highTwistLimit.limit == 0f &&
                        joint.swing1Limit.limit == 0f && joint.swing2Limit.limit == 0f)
                        ApplyLimits(joint, rb.name);
                    joint.autoConfigureConnectedAnchor = false;
                    joint.anchor = Vector3.zero;
                    joint.connectedAnchor = joint.connectedBody.transform.InverseTransformPoint(joint.transform.position);
                    joint.enableProjection = true;
                    joint.projectionDistance = .02f;
                    joint.projectionAngle = 20f;
                    joint.enablePreprocessing = false;
                }
            }

            bool uniformMass = true;
            float totalMass = 0f;
            float referenceMass = bodies[0].mass;
            foreach (var rb in bodies)
            {
                totalMass += Mathf.Max(0f, rb.mass);
                if (Mathf.Abs(rb.mass - referenceMass) > .01f) uniformMass = false;
            }
            if (uniformMass || totalMass <= .01f)
            {
                float totalVolume = 0f;
                var volumes = new Dictionary<Rigidbody, float>();
                foreach (var rb in bodies)
                {
                    float volume = 0f;
                    foreach (var col in bodyColliders[rb]) volume += ColliderVolume(col);
                    volumes[rb] = Mathf.Max(.0001f, volume);
                    totalVolume += volumes[rb];
                }
                if (totalMass <= .01f) totalMass = Mathf.Max(8f, totalVolume * 900f);
                foreach (var rb in bodies)
                    rb.mass = Mathf.Clamp(totalMass * volumes[rb] / totalVolume, .15f, totalMass * .75f);
            }
            float minMass = Mathf.Max(.05f, totalMass * .005f);
            foreach (var rb in bodies)
                if (rb.mass < minMass) rb.mass = minMass;

            foreach (var rb in bodies)
            {
                if (rb.isKinematic) rb.isKinematic = false;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.linearDamping = .1f;
                rb.angularDamping = .55f;
                rb.maxAngularVelocity = Mathf.Max(rb.maxAngularVelocity, 22f);
                rb.solverIterations = Mathf.Max(rb.solverIterations, 12);
                rb.solverVelocityIterations = Mathf.Max(rb.solverVelocityIterations, 4);
                rb.sleepThreshold = .01f;
                if (rb.TryGetComponent<RagdollBone>(out var bone))
                {
                    bone.rb = rb;
                    bone.isStrider = isStrider;
                }
                else
                {
                    bone = rb.gameObject.AddComponent<RagdollBone>();
                    bone.rb = rb;
                    bone.isStrider = isStrider;
                }
                rb.WakeUp();
            }

            foreach (var col in allColliders)
            {
                col.includeLayers = ~0;
                col.excludeLayers = 0;
                if (!col.sharedMaterial) col.sharedMaterial = BodyMaterial;
            }
            for (int i = 0; i < allColliders.Count; i++)
                for (int j = i + 1; j < allColliders.Count; j++)
                    Physics.IgnoreCollision(allColliders[i], allColliders[j], true);
        }

        static Rigidbody NearestBody(Transform start, HashSet<Rigidbody> bodies)
        {
            Transform t = start;
            while (t)
            {
                var rb = t.GetComponent<Rigidbody>();
                if (rb && bodies.Contains(rb)) return rb;
                t = t.parent;
            }
            return null;
        }

        static bool HasUsefulSize(Collider col)
        {
            var bounds = col.bounds;
            return bounds.size.x > .005f || bounds.size.y > .005f || bounds.size.z > .005f;
        }

        static int LongAxis(Transform t)
        {
            Vector3 s = t.lossyScale;
            s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            if (s.y >= s.x && s.y >= s.z) return 1;
            if (s.z >= s.x && s.z >= s.y) return 2;
            return 0;
        }

        static float ColliderVolume(Collider col)
        {
            if (col is BoxCollider box)
            {
                var size = Vector3.Scale(box.size, Abs(col.transform.lossyScale));
                return size.x * size.y * size.z;
            }
            if (col is CapsuleCollider capsule)
            {
                float scale = Mathf.Max(Mathf.Abs(capsule.transform.lossyScale.x), Mathf.Abs(capsule.transform.lossyScale.z));
                float radius = capsule.radius * scale;
                float height = Mathf.Max(capsule.height * Mathf.Abs(capsule.transform.lossyScale.y), radius * 2f);
                return Mathf.PI * radius * radius * height;
            }
            if (col is SphereCollider sphere)
            {
                float radius = sphere.radius * Mathf.Max(Mathf.Abs(sphere.transform.lossyScale.x), Mathf.Abs(sphere.transform.lossyScale.y), Mathf.Abs(sphere.transform.lossyScale.z));
                return 4f / 3f * Mathf.PI * radius * radius * radius;
            }
            var b = col.bounds.size;
            return b.x * b.y * b.z;
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        internal static void ApplyLimits(CharacterJoint joint, string boneName)
        {
            string n = (boneName ?? string.Empty).ToLowerInvariant();
            Vector3 axis = Vector3.forward;
            Vector3 swingAxis = Vector3.up;
            float low = -35f, high = 35f, swing1 = 30f, swing2 = 30f;
            if (n.Contains("upperarm"))
            {
                axis = Vector3.back; low = -65f; high = 90f; swing1 = 57f; swing2 = 48f;
            }
            else if (n.Contains("forearm"))
            {
                axis = Vector3.forward; low = -125f; high = 8f; swing1 = 16f; swing2 = 13f;
            }
            else if (n.Contains("hand"))
            {
                axis = Vector3.forward; low = -40f; high = 35f; swing1 = 20f; swing2 = 20f;
            }
            else if (n.Contains("thigh"))
            {
                axis = Vector3.forward; low = -25f; high = 95f; swing1 = 22f; swing2 = 18f;
            }
            else if (n.Contains("calf"))
            {
                axis = Vector3.forward; low = -120f; high = 4f; swing1 = 2f; swing2 = 2f;
            }
            else if (n.Contains("foot"))
            {
                axis = Vector3.forward; low = -60f; high = 25f; swing1 = 13f; swing2 = 12f;
            }
            // n.Contains, n.Contains, n.Contains. eleven of these deep, it is ten at night and the skeleton is held together by vibes ???
            else if (n.Contains("toe"))
            {
                axis = Vector3.forward; low = -30f; high = 30f; swing1 = 2f; swing2 = 2f;
            }
            else if (n.Contains("head"))
            {
                axis = Vector3.back; low = -38f; high = 28f; swing1 = 23f; swing2 = 20f;
            }
            else if (n.Contains("neck"))
            {
                axis = Vector3.back; low = -20f; high = 20f; swing1 = 20f; swing2 = 20f;
            }
            else if (n.Contains("spine2") || n.Contains("spine3") || n.Contains("spine4"))
            {
                axis = Vector3.back; low = -30f; high = 15f; swing1 = 15f; swing2 = 13f;
            }
            else if (n.Contains("spine1"))
            {
                axis = Vector3.back; low = -20f; high = 20f; swing1 = 25f; swing2 = 20f;
            }
            else if (n.Contains("spine"))
            {
                axis = Vector3.back; low = -20f; high = 20f; swing1 = 20f; swing2 = 20f;
            }
            joint.axis = axis;
            joint.swingAxis = swingAxis;
            joint.lowTwistLimit = new SoftJointLimit { limit = low, bounciness = 0f };
            joint.highTwistLimit = new SoftJointLimit { limit = high, bounciness = 0f };
            joint.swing1Limit = new SoftJointLimit { limit = swing1, bounciness = 0f };
            joint.swing2Limit = new SoftJointLimit { limit = swing2, bounciness = 0f };
        }

        public static Vector3 HitVelocity(Vector3 normal, float damage)
        {
            if (damage <= 0f) return Vector3.zero;
            if (normal.sqrMagnitude < .0001f) normal = Vector3.up;
            float speed = Mathf.Clamp(damage / 150f, .25f, 1.4f);
            return normal.normalized * speed + Vector3.up * speed * .12f;
        }

        public static void ApplyHitImpulse(GameObject root, Vector3 hitVelocity, Vector3 hitPoint)
        {
            if (!root || hitVelocity.sqrMagnitude < 1e-6f) return;
            Rigidbody closest = null;
            float closestDistance = float.MaxValue;
            var bodies = root.GetComponentsInChildren<Rigidbody>();
            foreach (var rb in bodies)
            {
                if (!rb || rb.isKinematic || IsHelperBody(root.transform, rb)) continue;
                float distance = Vector3.SqrMagnitude(rb.worldCenterOfMass - hitPoint);
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closest = rb;
                }
                rb.AddForce(hitVelocity * .35f, ForceMode.VelocityChange);
            }
            if (closest)
                closest.AddForceAtPosition(hitVelocity * .65f * closest.mass, hitPoint, ForceMode.Impulse);
        }

        public class RagdollBone : MonoBehaviour
        {
            public Rigidbody rb;
            public bool isStrider;

            public void OnCollisionEnter(Collision collision)
            {
                if (rb == null) return;
                if (collision.collider == null) return;
                if (collision.collider.transform.root == rb.transform.root) return;

                ImpactSoundManager.ImpactType impactType = rb.linearVelocity.magnitude > 2f ? ImpactSoundManager.ImpactType.ImpactHard : ImpactSoundManager.ImpactType.ImpactSoft;
                if (collision.contacts.Length > 0)
                {
                    Vector3 contactPoint = collision.contacts[0].point;
                    Vector3 directionToCenter = (rb.worldCenterOfMass - contactPoint).normalized;
                    if (Physics.Raycast(contactPoint + directionToCenter * 0.01f, -directionToCenter, out RaycastHit hit, 0.02f))
                        hit.PlayImpactSound(impactType, 0.4f);
                }
                if (!isStrider) ComponentExtensions.PlayBodySound(this.transform.position, impactType, 0.8f);
                else ComponentExtensions.PlayStriderBodySound(this.transform.position, impactType, 0.8f);
            }
        }
    }
}
