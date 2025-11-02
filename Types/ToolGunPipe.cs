using GorillaLocomotion;
using System.Collections;
using UnityEngine;

namespace GPhys.Types
{
    public class ToolGunPipe : MonoBehaviour
    {
        public Transform LeverTransform;
        public Transform ToolGunSpawn;
        public Animator LeverAnimator;
        public bool isSwitched = false;

        public void Update()
        {
            if (LeverTransform == null || ToolGunSpawn == null)
            {
                Debug.LogError("ToolGunPipe: LeverTransform or ToolGunSpawn is not set.");
                return;
            }
            if (ControllerInputPoller.instance.rightGrab || ControllerInputPoller.instance.leftGrab)
            {
                if (Vector3.Distance(LeverTransform.position, GTPlayer.Instance.RightHand.controllerTransform.position) < 0.4f ||
                    Vector3.Distance(LeverTransform.position, GTPlayer.Instance.LeftHand.controllerTransform.position) < 0.4f)
                {
                    SwitchLever();
                }
            }
        }

        public void SwitchLever()
        {
            if (!isSwitched)
            {
                LeverAnimator.Play("LeverSwitch");
                MusicPlayer.PlayMusic(0);
                Plugin.Instance.SpawnToolGun(ToolGunSpawn.position, ToolGunSpawn.rotation);
                StartCoroutine(resetAfterSecs());
                isSwitched = true;
            }
        }

        public IEnumerator resetAfterSecs(float secs = 25)
        {
            yield return new WaitForSeconds(secs);
            isSwitched = false;
            LeverAnimator.Play("Reset");
        }
    }
}
