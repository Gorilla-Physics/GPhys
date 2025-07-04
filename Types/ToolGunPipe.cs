using GorillaLocomotion;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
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
                if (Vector3.Distance(LeverTransform.position, GTPlayer.Instance.rightControllerTransform.position) < 0.8f ||
                    Vector3.Distance(LeverTransform.position, GTPlayer.Instance.leftControllerTransform.position) < 0.8f)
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

        public IEnumerator resetAfterSecs(float secs = 100)
        {
            yield return new WaitForSeconds(secs);
            isSwitched = false;
            LeverAnimator.Play("Reset");
        }
    }
}
