using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Ragdoll : MonoBehaviour
    {
        [System.Serializable]
        public class RagdollBone
        {
            public Transform bone;
            public Rigidbody rb;
            public Collider col;
            public Joint joint;
        }

        public readonly List<RagdollBone> bones = new List<RagdollBone>(16);
        public bool startAsRagdoll = false;
        public float jointSpring = 1000f;
        public float jointDamper = 100f;
        public float jointMaxForce = 1000f;
        public float boneMass = 1f;
        public float boneAngularDrag = 0.5f;
        public float boneDrag = 0.2f;

        public void SetupBones()
        {
            int count = bones.Count;
            for (int i = 0; i < count; i++)
            {
                var bone = bones[i];
                if (bone.rb != null)
                {
                    bone.rb.isKinematic = !startAsRagdoll;
                    bone.rb.interpolation = RigidbodyInterpolation.Interpolate;
                    bone.rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
                    bone.rb.mass = boneMass;
                    bone.rb.drag = boneDrag;
                    bone.rb.angularDrag = boneAngularDrag;
                    bone.rb.maxAngularVelocity = 10f;
                }
                if (bone.col != null)
                    bone.col.enabled = startAsRagdoll;
                if (bone.joint != null)
                {
                    bone.joint.enablePreprocessing = false;

                    if (bone.joint is CharacterJoint cj)
                    {
                        SoftJointLimit lowTwist = cj.lowTwistLimit;
                        lowTwist.limit = -20f;
                        cj.lowTwistLimit = lowTwist;

                        SoftJointLimit highTwist = cj.highTwistLimit;
                        highTwist.limit = 20f;
                        cj.highTwistLimit = highTwist;

                        SoftJointLimit swing1 = cj.swing1Limit;
                        swing1.limit = 30f;
                        cj.swing1Limit = swing1;

                        SoftJointLimit swing2 = cj.swing2Limit;
                        swing2.limit = 15f;
                        cj.swing2Limit = swing2;

                        cj.enableProjection = true;
                        cj.projectionAngle = 10f;
                        cj.projectionDistance = 0.1f;

                        JointDrive sDrive = new JointDrive
                        {
                            positionSpring = jointSpring,
                            positionDamper = jointDamper,
                            maximumForce = jointMaxForce,
                        };
                    }
                }
            }
        }

        public void GenerateRagdollFromRoot(Transform root, string[] boneNamesIgnore = null)
        {
            bones.Clear();
            Rigidbody parentRb = this.gameObject.GetComponent<Rigidbody>() ?? null;
            var transforms = root.GetComponentsInChildren<Transform>();
            int tCount = transforms.Length;

            for (int i = 0; i < tCount; i++)
            {
                var bone = transforms[i];

                if (
                    bone == null
                    || bone == root
                    || boneNamesIgnore != null
                        && System.Array.Exists(boneNamesIgnore, name => name == bone.name)
                )
                    continue;

                Rigidbody rb = bone.GetComponent<Rigidbody>();
                if (rb == null)
                    rb = bone.gameObject.AddComponent<Rigidbody>();

                Collider col = bone.GetComponent<Collider>();
                if (col == null)
                {
                    SkinnedMeshRenderer skinnedMesh =
                        root.GetComponentInChildren<SkinnedMeshRenderer>();

                    Bounds boneBounds = CalculateBoneBounds(bone, skinnedMesh);

                    CapsuleCollider capsule = bone.gameObject.AddComponent<CapsuleCollider>();
                    capsule.direction = 1;
                    Bounds bounds = boneBounds;
                    Vector3 size = bounds.size;
                    capsule.height = Mathf.Max(size.y, 0.1f);
                    capsule.radius = Mathf.Max(Mathf.Max(size.x, size.z) * 0.5f, 0.05f);
                    capsule.center = bone.InverseTransformPoint(bounds.center);
                    col = capsule;
                }

                CharacterJoint joint = null;
                if (bone != root)
                {
                    joint = bone.gameObject.GetComponent<CharacterJoint>();
                    if (joint == null)
                        joint = bone.gameObject.AddComponent<CharacterJoint>();
                    joint.connectedBody = parentRb;
                    joint.enablePreprocessing = false;

                    SoftJointLimit lowTwist = joint.lowTwistLimit;
                    lowTwist.limit = -20f;
                    joint.lowTwistLimit = lowTwist;

                    SoftJointLimit highTwist = joint.highTwistLimit;
                    highTwist.limit = 20f;
                    joint.highTwistLimit = highTwist;

                    SoftJointLimit swing1 = joint.swing1Limit;
                    swing1.limit = 30f;
                    joint.swing1Limit = swing1;

                    SoftJointLimit swing2 = joint.swing2Limit;
                    swing2.limit = 15f;
                    joint.swing2Limit = swing2;

                    joint.enableProjection = true;
                    joint.projectionAngle = 10f;
                    joint.projectionDistance = 0.1f;
                }

                rb.mass = boneMass;
                rb.drag = boneDrag;
                rb.angularDrag = boneAngularDrag;
                rb.useGravity = true;
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
                rb.maxAngularVelocity = 10f;

                AddBone(bone, rb, col, joint);

                parentRb = rb;
            }
            SetupBones();
        }

        private Bounds CalculateBoundsRecursive(Transform root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds(root.position, Vector3.one * 0.1f);

            Bounds combinedBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                combinedBounds.Encapsulate(renderers[i].bounds);
            }
            return combinedBounds;
        }

        public void AddBone(Transform boneTransform, Rigidbody rb, Collider col, Joint joint = null)
        {
            RagdollBone bone = new RagdollBone
            {
                bone = boneTransform,
                rb = rb,
                col = col,
                joint = joint,
            };
            Physics.IgnoreCollision(col, this.GetComponent<Collider>(), true);
            for (int i = 0; i < bones.Count; i++)
            {
                Physics.IgnoreCollision(col, bones[i].col, true);
            }
            for (int i = 0; i < this.gameObject.GetComponents<Collider>().Length; i++)
            {
                Physics.IgnoreCollision(col, this.gameObject.GetComponents<Collider>()[i], true);
            }
            bones.Add(bone);
        }

        private Bounds CalculateBoneBounds(Transform bone, SkinnedMeshRenderer skinnedMesh)
        {
            Mesh mesh = skinnedMesh.sharedMesh;
            if (mesh == null)
                return new Bounds(bone.position, Vector3.one * 0.1f);

            var bindposes = mesh.bindposes;
            var boneIndex = -1;

            Transform[] bones = skinnedMesh.bones;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == bone)
                {
                    boneIndex = i;
                    break;
                }
            }

            if (boneIndex == -1)
                return new Bounds(bone.position, Vector3.one * 0.1f);

            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            Matrix4x4 bindpose = bindposes[boneIndex];
            Matrix4x4 boneToWorld = bone.localToWorldMatrix;

            bool firstVertex = true;
            Bounds bounds = new Bounds();

            for (int i = 0; i < vertices.Length; i++)
            {
                BoneWeight bw = weights[i];
                float weight = 0f;

                if (bw.boneIndex0 == boneIndex)
                    weight = bw.weight0;
                else if (bw.boneIndex1 == boneIndex)
                    weight = bw.weight1;
                else if (bw.boneIndex2 == boneIndex)
                    weight = bw.weight2;
                else if (bw.boneIndex3 == boneIndex)
                    weight = bw.weight3;

                if (weight > 0f)
                {
                    Vector3 vertex = bindpose.MultiplyPoint3x4(vertices[i]);
                    if (firstVertex)
                    {
                        bounds = new Bounds(vertex, Vector3.zero);
                        firstVertex = false;
                    }
                    else
                    {
                        bounds.Encapsulate(vertex);
                    }
                }
            }

            if (firstVertex)
                return new Bounds(bone.position, Vector3.one * 0.1f);

            return bounds;
        }

        public void EnableRagdoll()
        {
            int count = bones.Count;
            for (int i = 0; i < count; i++)
            {
                var bone = bones[i];
                if (bone.rb != null)
                    bone.rb.isKinematic = false;
                if (bone.col != null)
                    bone.col.enabled = true;
            }
        }

        public void DisableRagdoll()
        {
            int count = bones.Count;
            for (int i = 0; i < count; i++)
            {
                var bone = bones[i];
                if (bone.rb != null)
                    bone.rb.isKinematic = true;
                if (bone.col != null)
                    bone.col.enabled = false;
            }
        }
    }
}
