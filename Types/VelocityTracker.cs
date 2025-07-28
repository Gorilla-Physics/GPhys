using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public class VelocityTracker : MonoBehaviour
    {
        public struct VelocityHistorySample
        {
            public Vector3 linear;
            public Vector3 angular;
        }

        public int numFrames = 8;
        private VelocityHistorySample[] history;
        private int currentFrame;

        private Vector3 lastPosition;
        private Quaternion lastRotation;

        public Vector3 LinearVelocity { get; private set; }
        public Vector3 AngularVelocity { get; private set; }

        private void Awake()
        {
            history = new VelocityHistorySample[numFrames];
        }

        private void OnEnable()
        {
            currentFrame = 0;
            for (int i = 0; i < history.Length; i++)
            {
                history[i] = default(VelocityHistorySample);
            }

            lastPosition = transform.position;
            lastRotation = transform.rotation;
        }

        private void LateUpdate()
        {
            Vector3 position = transform.position;
            Vector3 linearVelocity = (position - lastPosition) / Time.deltaTime;

            Quaternion rotation = transform.rotation;
            Vector3 angularVelocity = GetAngularVelocity(rotation, lastRotation);

            history[currentFrame % numFrames] = new VelocityHistorySample
            {
                linear = linearVelocity,
                angular = angularVelocity
            };

            LinearVelocity = Vector3.zero;
            AngularVelocity = Vector3.zero;
            for (int i = 0; i < numFrames; i++)
            {
                LinearVelocity += history[i].linear;
                AngularVelocity += history[i].angular;
            }
            LinearVelocity /= numFrames;
            AngularVelocity /= numFrames;

            currentFrame = (currentFrame + 1) % numFrames;
            lastPosition = position;
            lastRotation = rotation;
        }

        private Vector3 GetAngularVelocity(Quaternion current, Quaternion last)
        {
            Quaternion deltaRotation = current * Quaternion.Inverse(last);
            Vector3 eulerAngles = deltaRotation.eulerAngles;

            if (eulerAngles.x > 180f) eulerAngles.x -= 360f;
            if (eulerAngles.y > 180f) eulerAngles.y -= 360f;
            if (eulerAngles.z > 180f) eulerAngles.z -= 360f;

            return eulerAngles * Mathf.Deg2Rad / Time.deltaTime;
        }
    }
}
