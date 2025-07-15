using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace GPhys.Types.Objects
{
    public class DroneController : MonoBehaviour
    {
        public Image droneCamera;
        public Renderer droneRenderer; // same thing as droneCamera, but if I decide not to use a image then I use a renderer.
        public Material droneCameraMaterial;

        public Drone attachedDrone;

        public void Update()
        {
            Vector3 leftJoystick = Plugin.GetJoystickAxis(true);
            Vector3 rightJoystick = Plugin.GetJoystickAxis(false);

            if (attachedDrone == null)
            {
                Debug.LogWarning("You forgot to attach the drone dummy");
                Debug.LogWarning("You heard me steve, you forgot to attach the drone fatass");
                Debug.LogWarning("Im out of ideas, so I will just keep repeating myself until you attach the drone you Bumbling fucking idiot");
                return;
            }

            Vector3 moveDirection = new Vector3(leftJoystick.x, 0, leftJoystick.y);
            Quaternion rotationDirection = Quaternion.Euler(0, rightJoystick.x * 180, 0);

            attachedDrone.Move(moveDirection);
            attachedDrone.Rotate(rotationDirection);
        }
    }
}
