using UnityEngine;

namespace GPhys.Types
{
    public class FastIKFabric : MonoBehaviour
    {
        public int ChainLength = 2;
        public Transform Target;
        public Transform Pole;
        public int Iterations = 10;
        public float Delta = 0.001f;
        public float SnapBackStrength = 1f;
        protected float[] BonesLength;
        protected float CompleteLength;
        protected Transform[] Bones;
        protected Vector3[] Positions;
        protected Vector3[] StartDirectionSucc;
        protected Quaternion[] StartRotationBone;
        protected Quaternion StartRotationTarget;
        protected Transform Root;
        public float IKBlendStrength = 1f;

        // New properties for better control
        public bool IsActive = true;

        [System.NonSerialized]
        public bool IsInitialized = false;

        public void Init()
        {
            if (IsInitialized) return;

            Bones = new Transform[ChainLength + 1];
            Positions = new Vector3[ChainLength + 1];
            BonesLength = new float[ChainLength];
            StartDirectionSucc = new Vector3[ChainLength + 1];
            StartRotationBone = new Quaternion[ChainLength + 1];

            Root = transform;
            for (var i = 0; i <= ChainLength; i++)
            {
                if (Root == null)
                    throw new UnityException("The chain value is longer than the ancestor chain!");
                Root = Root.parent;
            }

            if (Target == null)
            {
                Target = new GameObject(gameObject.name + " Target").transform;
                SetPositionRootSpace(Target, GetPositionRootSpace(transform));
            }
            StartRotationTarget = GetRotationRootSpace(Target);

            var current = transform;
            CompleteLength = 0;
            for (var i = Bones.Length - 1; i >= 0; i--)
            {
                Bones[i] = current;
                StartRotationBone[i] = GetRotationRootSpace(current);

                if (i == Bones.Length - 1)
                {
                    StartDirectionSucc[i] = GetPositionRootSpace(Target) - GetPositionRootSpace(current);
                }
                else
                {
                    StartDirectionSucc[i] = GetPositionRootSpace(Bones[i + 1]) - GetPositionRootSpace(current);
                    BonesLength[i] = StartDirectionSucc[i].magnitude;
                    CompleteLength += BonesLength[i];
                }

                current = current.parent;
            }

            IsInitialized = true;
        }

        private void LateUpdate()
        {
            if (!IsActive || IKBlendStrength <= 0f) return;

            if (!IsInitialized || Bones == null || BonesLength == null || Positions == null)
            {
                Init();
            }
            ResolveIK();
        }

        private void ResolveIK()
        {
            if (Target == null || !IsActive)
                return;

            if (Bones == null || BonesLength == null || Positions == null || BonesLength.Length != ChainLength)
            {
                Init();
            }

            for (int i = 0; i < Bones.Length; i++)
            {
                if (Bones[i] == null)
                    return;
                Positions[i] = GetPositionRootSpace(Bones[i]);
            }

            var targetPosition = GetPositionRootSpace(Target);
            var targetRotation = GetRotationRootSpace(Target);

            if ((targetPosition - GetPositionRootSpace(Bones[0])).sqrMagnitude >= CompleteLength * CompleteLength)
            {
                var direction = (targetPosition - Positions[0]).normalized;
                for (int i = 1; i < Positions.Length; i++)
                    Positions[i] = Positions[i - 1] + direction * BonesLength[i - 1];
            }
            else
            {
                for (int i = 0; i < Positions.Length - 1; i++)
                    Positions[i + 1] = Vector3.Lerp(Positions[i + 1], Positions[i] + StartDirectionSucc[i], SnapBackStrength);

                for (int iteration = 0; iteration < Iterations; iteration++)
                {
                    for (int i = Positions.Length - 1; i > 0; i--)
                    {
                        if (i == Positions.Length - 1)
                            Positions[i] = targetPosition;
                        else
                            Positions[i] = Positions[i + 1] + (Positions[i] - Positions[i + 1]).normalized * BonesLength[i];
                    }

                    for (int i = 1; i < Positions.Length; i++)
                        Positions[i] = Positions[i - 1] + (Positions[i] - Positions[i - 1]).normalized * BonesLength[i - 1];

                    if ((Positions[Positions.Length - 1] - targetPosition).sqrMagnitude < Delta * Delta)
                        break;
                }
            }

            if (Pole != null)
            {
                var polePosition = GetPositionRootSpace(Pole);
                for (int i = 1; i < Positions.Length - 1; i++)
                {
                    var plane = new Plane(Positions[i + 1] - Positions[i - 1], Positions[i - 1]);
                    var projectedPole = plane.ClosestPointOnPlane(polePosition);
                    var projectedBone = plane.ClosestPointOnPlane(Positions[i]);
                    var angle = Vector3.SignedAngle(projectedBone - Positions[i - 1], projectedPole - Positions[i - 1], plane.normal);
                    Positions[i] = Quaternion.AngleAxis(angle, plane.normal) * (Positions[i] - Positions[i - 1]) + Positions[i - 1];
                }
            }

            for (int i = 0; i < Positions.Length; i++)
            {
                if (Bones[i] == null)
                    continue;

                Vector3 animatorPos = Bones[i].position;
                Quaternion animatorRot = Bones[i].rotation;

                Vector3 blendedPos = Vector3.Lerp(animatorPos, Positions[i], IKBlendStrength);
                Quaternion blendedRot = Quaternion.Slerp(animatorRot, animatorRot, IKBlendStrength); // Keep original rotation for now

                SetPositionRootSpace(Bones[i], blendedPos);
                SetRotationRootSpace(Bones[i], blendedRot);
            }
        }

        // Public method to set IK blend strength externally
        public void SetIKBlend(float blend)
        {
            IKBlendStrength = Mathf.Clamp01(blend);
        }

        // Public method to enable/disable IK
        public void SetActive(bool active)
        {
            IsActive = active;
        }

        private Vector3 GetPositionRootSpace(Transform current)
        {
            if (Root == null)
                return current.position;
            else
                return Quaternion.Inverse(Root.rotation) * (current.position - Root.position);
        }

        private void SetPositionRootSpace(Transform current, Vector3 position)
        {
            if (Root == null)
                current.position = position;
            else
                current.position = Root.rotation * position + Root.position;
        }

        private Quaternion GetRotationRootSpace(Transform current)
        {
            if (Root == null)
                return current.rotation;
            else
                return Quaternion.Inverse(current.rotation) * Root.rotation;
        }

        private void SetRotationRootSpace(Transform current, Quaternion rotation)
        {
            if (Root == null)
                current.rotation = rotation;
            else
                current.rotation = Root.rotation * rotation;
        }

        protected void Awake()
        {
            if (!IsInitialized)
            {
                Init();
            }
        }
    }
}