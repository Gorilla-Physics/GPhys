using UnityEngine.InputSystem;

namespace GPhys.Types
{
    public static class InputHelpers
    {
        public static bool anyButtonPressed()
        {
            return ControllerInputPoller.instance.leftControllerPrimaryButton ||
                   ControllerInputPoller.instance.leftControllerSecondaryButton ||
                   ControllerInputPoller.instance.rightControllerPrimaryButton ||
                   ControllerInputPoller.instance.rightControllerSecondaryButton ||
                   ControllerInputPoller.GripFloat(UnityEngine.XR.XRNode.LeftHand) > 0.5f ||
                   ControllerInputPoller.GripFloat(UnityEngine.XR.XRNode.RightHand) > 0.5f || Keyboard.current.anyKey.isPressed;
        }
    }
}