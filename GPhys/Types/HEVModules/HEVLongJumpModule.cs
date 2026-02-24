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
using GPhys.Abstracts;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace GPhys.Types.HEVModules
{
    public class HEVLongJumpModule : HEVExtension
    {
        public class HEVLongJumpBar
        {
            public float currentValue;
            public float maxValue = 100f;
            public bool IsFull => currentValue >= maxValue;
        }

        public class JumpModSound
        {
            public AudioClip clip;
            public string caption; // unused for now

            public JumpModSound(AudioClip clip, string caption)
            {
                this.clip = clip;
                this.caption = caption; // unused for now
            }
        }

        public static List<JumpModSound> jumpSounds = new List<JumpModSound>();

        public float jumpForce = 8.8f;
        public float upwardBoost = 2.2f;
        public float energyCost = 100f;
        public float cooldownTime = 0.7f;
        public float rechargeRate = 25f;
        private float lastJumpTime = -Mathf.Infinity;
        private int currentRechargeIndex = 0;

        public List<HEVLongJumpBar> energyBars = new List<HEVLongJumpBar>()
        {
            new HEVLongJumpBar() { currentValue = 100f },
            new HEVLongJumpBar() { currentValue = 100f },
            new HEVLongJumpBar() { currentValue = 100f },
        };

        public override void OnExtensionEquiped()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Long Jump Module equipped. Jump just above the ground to perform a long jump.");
            sb.AppendLine($"Consumes: 1 energy bar");
            sb.AppendLine($"Cooldown: {cooldownTime}s");
            VRGUI.Instance.ShowCaptionsText(sb.ToString(), Color.orange, 5f, false);
            Debug.Log("HEV Long Jump Module equipped.");
            hevSuit.StartCoroutine(hevSuit.PlaySequence(new HEVSuit.HEVSuitSequence()
                .AddStep(getClipFromName("blip1"), 0f)
                .AddStep(getClipFromName("blip2"), 0.1f)
                .AddStep(getClipFromName("moduleacq"), 1f)
                .AddStep(getClipFromName("moduleacq_s2"), 0f)
                .AddStep(getClipFromName("jetconnects"), 2f)
                .AddStep(getClipFromName("ready"), 0f)
            ));
            Plugin.Instance.CosmeticLJ.SetActive(true); // there, no object.find nonsense :3
        }

        public AudioClip getClipFromName(string c)
        {
            for (int i = 0; i < jumpSounds.Count; i++)
            {
                Debug.Log($"Checking clip: {jumpSounds[i].caption} against {c}");
                if (jumpSounds[i].caption == c)
                {
                    return jumpSounds[i].clip;
                }
            }
            return null;
        }

        public override void OnHEVSuitUpdate()
        {
            bool jumpKeyPressed = (Plugin.GetJoystickDown(false) && Plugin.GetJoystickDown(true)) || Keyboard.current.spaceKey.wasPressedThisFrame;

            if (jumpKeyPressed)
                Dash();

            RegenerateEnergy();
        }

        private void Dash()
        {
            if (Time.time - lastJumpTime < cooldownTime)
                return;

            if (GTPlayer.Instance.BodyOnGround)
                return;

            RaycastHit hit;
            if (!Physics.Raycast(GTPlayer.Instance.bodyCollider.transform.position, Vector3.down, out hit, 1.4f,
                LayerMask.GetMask("Gorilla Object", "Default", "NoMirror", "Default")))
                return;

            HEVLongJumpBar barToUse = null;
            for (int i = 0; i < energyBars.Count; i++)
            {
                if (energyBars[i].currentValue >= energyCost)
                {
                    barToUse = energyBars[i];
                    break;
                }
            }

            if (barToUse == null)
                return;

            barToUse.currentValue = 0f;

            Vector3 launchDir = (GTPlayer.Instance.bodyCollider.transform.forward + Vector3.up * 0.3f).normalized;
            GTHealth.Instance.DoLaunch(launchDir * jumpForce + Vector3.up * upwardBoost);

            string[] boostClips = { "boost1", "boost2" };
            string selectedClip = boostClips[Random.Range(0, boostClips.Length)];

            hevSuit.StartCoroutine(
                hevSuit.PlaySequence(
                    new HEVSuit.HEVSuitSequence()
                        .AddStep(getClipFromName(selectedClip), 0f)
                )
            );

            lastJumpTime = Time.time;
            Debug.Log("HEV Long Jump Activated!");
        }

        private void RegenerateEnergy()
        {
            if (energyBars.Count == 0)
                return;

            HEVLongJumpBar currentBar = energyBars[currentRechargeIndex];
            if (currentBar.currentValue < currentBar.maxValue)
            {
                currentBar.currentValue += rechargeRate * Time.deltaTime;
                if (currentBar.currentValue > currentBar.maxValue)
                {
                    currentBar.currentValue = currentBar.maxValue;
                    hevSuit.StartCoroutine(hevSuit.PlaySequence(new HEVSuit.HEVSuitSequence()
    .AddStep(getClipFromName("ready"), 0f)
));
                }
            }
            else
            {
                currentRechargeIndex++;
                if (currentRechargeIndex >= energyBars.Count)
                    currentRechargeIndex = 0;
            }
        }
    }
}
