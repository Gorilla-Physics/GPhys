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

using BepInEx;
using GorillaLocomotion;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;

namespace GPhys.Types
{
    public class OptionsMenu : Singleton<OptionsMenu>
    {
        public struct Item
        {
            public GameObject button;
            public Action onClick;
        }
        public GameObject canvas;

        public GameObject Button_Prefab;
        public List<Item> items = new List<Item>();

        private Camera cam;
        private int hoveredIndex = -1;
        private bool showing;
        private bool possessionMenuHeld;

        public void Start()
        {
            GameObject CreateButton(string title)
            {
                GameObject button = Instantiate(Button_Prefab, Button_Prefab.transform.parent);
                button.SetActive(true);
                button.name = title + "_Button";
                button.transform.FindChild("Text").GetComponent<TMPro.TextMeshProUGUI>().text = title;
                return button;
            }

            Button_Prefab = transform.FindBone("Button_Template").gameObject;
            canvas = transform.FindBone("Canvas").gameObject;
            canvas.SetActive(false);

            items = new List<Item>()
            {
                new Item()
                {
                    button = CreateButton("Toggle Menu"),
                    onClick = () => { Plugin.Instance.menuEnabled = !Plugin.Instance.menuEnabled;  }
                },
                new Item()
                {
                    button = CreateButton("Undo"),
                    onClick = () => { Plugin.Instance.Undo(); }
                },
                new Item()
                {
                    button = CreateButton("Screenshot"),
                    onClick = () =>
                    {
                        string screenshotPath = Path.Combine(Paths.PluginPath, "GPhys", "Screenshots");
                        if (!Directory.Exists(screenshotPath))
                        {
                            Directory.CreateDirectory(screenshotPath);
                        }
                        string screenshotFile = $"GPhys_Screenshot_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.png";
                        string fullPath = Path.Combine(screenshotPath, screenshotFile);
                        Plugin.Instance.screenShot.PlayClip2D(1f);
                        GlobalEffects.ScreenEffects.Instance.TakeScreenshot(fullPath, false, true);
                    }
                },
                new Item()
                {
                    button = CreateButton("Cleanup"),
                    onClick = () => { Plugin.Instance.Cleanup(); }
                },
            };
            Button_Prefab.Destroy();
            cam = Camera.main;
        }

        void Update()
        {
            if (NpcPossession.Active)
            {
                if (showing)
                {
                    showing = false;
                    canvas.SetActive(false);
                    SetSelected(-1);
                }
                bool pressed = UnityEngine.XR.XRSettings.isDeviceActive && ControllerInputPoller.PrimaryButtonPress(UnityEngine.XR.XRNode.LeftHand);
                if (possessionMenuHeld && !pressed && Plugin.Instance)
                    Plugin.Instance.menuEnabled = !Plugin.Instance.menuEnabled;
                possessionMenuHeld = pressed;
                return;
            }
            possessionMenuHeld = false;
            if (!showing && (Plugin.GetJoystickDown_NTS(true) || Keyboard.current.kKey.isPressed))
            {
                Show();
            }
            else if (showing && !(Plugin.GetJoystickDown_NTS(true) || Keyboard.current.kKey.isPressed))
            {
                Hide();
            }

            if (!showing || !canvas.activeSelf || cam == null) return;
            UpdateHover();
        }

        public void Show()
        {
            if (NpcPossession.Active) return;
            hoveredIndex = -1;
            showing = true;

            Transform hand = GTPlayer.Instance.LeftHand.controllerTransform;
            canvas.transform.position = hand.position + cam.transform.forward * 0.25f;
            canvas.transform.rotation = Quaternion.LookRotation(canvas.transform.position - cam.transform.position, Vector3.up);
            canvas.SetActive(true);
            SetSelected(-1);
        }

        public void Hide(bool autoSelect = true)
        {
            if (!showing) return;
            showing = false;

            int picked = hoveredIndex;
            canvas.SetActive(false);
            SetSelected(-1);

            EmitSound(GTPlayer.Instance.LeftHand.controllerTransform.position, "wpn_select");

            if (autoSelect && picked >= 0 && picked < items.Count)
            {
                items[picked].onClick?.Invoke();
            }
            else
            {
                Plugin.Instance.menuEnabled = !Plugin.Instance.menuEnabled;
            }
        }

        private void UpdateHover()
        {
            Vector3 handPos = GTPlayer.Instance.LeftHand.controllerTransform.position;
            Plane p = new Plane(canvas.transform.forward, canvas.transform.position);
            Ray r = new Ray(handPos, canvas.transform.forward);
            if (!p.Raycast(r, out float enter))
            {
                SetSelected(-1);
                hoveredIndex = -1;
                return;
            }

            Vector3 worldHit = r.GetPoint(enter);
            Vector2 screenPt = RectTransformUtility.WorldToScreenPoint(cam, worldHit);

            int best = -1;
            float bestScore = float.MaxValue;

            for (int i = 0; i < items.Count; i++)
            {
                RectTransform rtA = items[i].button.transform.FindChild("Back").transform as RectTransform;
                bool inA = RectTransformUtility.RectangleContainsScreenPoint(rtA, screenPt, cam);
                if (!inA) continue;

                Vector2 center = RectTransformUtility.WorldToScreenPoint(cam, rtA.TransformPoint(rtA.rect.center));
                float dist = (center - screenPt).sqrMagnitude;
                if (dist < bestScore) { bestScore = dist; best = i; }
            }

            SetSelected(best);
            hoveredIndex = best;
        }

        private void SetSelected(int index)
        {
            if (hoveredIndex != index && index >= 0 && index < items.Count)
            {
                EmitSound(GTPlayer.Instance.LeftHand.controllerTransform.position, "wpn_moveselect");
            }
        }
    }
}
