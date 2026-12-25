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

using GorillaLocomotion;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GPhys.Types
{
    public class GWeaponSelect : Singleton<GWeaponSelect>
    {
        [Serializable]
        public struct Item
        {
            public GameObject button;
            public Image icon;
            public Image iconSelected;
            public TextMeshProUGUI text;
            public int hevIndex;

            public Item(string name, int hevIndex, GameObject template)
            {
                button = Instantiate(template, template.transform.parent);
                button.SetActive(true);
                button.name = name + "_Button";
                icon = button.transform.GetChild(0).GetComponent<Image>();
                iconSelected = button.transform.GetChild(1).GetComponent<Image>();
                text = button.transform.GetChild(2).GetComponent<TextMeshProUGUI>();
                text.text = name;
                this.hevIndex = hevIndex;
            }
        }

        public GameObject canvas;
        public GameObject hexButton_Template;
        public List<Item> items = new List<Item>();

        private Camera cam;
        private int hoveredIndex = -1;
        private bool showing;

        void Start()
        {
            hexButton_Template = transform.FindBone("HexButton_Template").gameObject;
            hexButton_Template.SetActive(false);
            canvas = transform.FindBone("Canvas").gameObject;
            canvas.SetActive(false);
            cam = Camera.main;
        }

        void Update()
        {
            if (NpcPossession.Active || GameModes.BeTheMonster.Active?.LocalChainsawChosen == true)
            {
                Hide(false);
                return;
            }
            if(!showing && (Plugin.GetJoystickDown_NTS(false) || Keyboard.current.jKey.isPressed))
            {
                Show();
            }
            else if (showing && !(Plugin.GetJoystickDown_NTS(false) || Keyboard.current.jKey.isPressed))
            {
                Hide();
            }

            if (!showing || !canvas.activeSelf || cam == null) return;
            UpdateHover();
        }

        internal static bool CanAddItems => FindObjectOfType<GWeaponSelect>() is { } wheel && wheel && wheel.hexButton_Template;

        public void RemoveItem(int hevIndex)
        {
            int at = items.FindIndex(i => i.hevIndex == hevIndex);
            if (at < 0) return;
            if (items[at].button) Destroy(items[at].button);
            items.RemoveAt(at);
            hoveredIndex = -1;
            ReflowItems();
        }

        public void AddItem(string name, int hevIndex)
        {
            Item item = new Item(name, hevIndex, hexButton_Template);
            item.iconSelected.enabled = false;
            items.Add(item);
            ReflowItems();
        }

        public void Show()
        {
            if (NpcPossession.Active || GameModes.BeTheMonster.Active?.LocalChainsawChosen == true) return;
            hoveredIndex = -1;
            showing = true;

            Transform hand = GTPlayer.Instance.RightHand.controllerTransform;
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

            EmitSound(GTPlayer.Instance.RightHand.controllerTransform.position, "wpn_select");

            if (!autoSelect || picked < 0 || picked >= items.Count) return;

            int slot = items[picked].hevIndex;
            if (slot == -1) HEVSuit.Instance.NoHoldable();
            else HEVSuit.Instance.SetHoldable(HEVSuit.Instance.allHoldables[slot]);
        }

        private void UpdateHover()
        {
            Vector3 handPos = GTPlayer.Instance.RightHand.controllerTransform.position;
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
                RectTransform rtA = items[i].icon.rectTransform;
                RectTransform rtB = items[i].iconSelected.rectTransform;

                bool inA = RectTransformUtility.RectangleContainsScreenPoint(rtA, screenPt, cam);
                bool inB = RectTransformUtility.RectangleContainsScreenPoint(rtB, screenPt, cam);
                if (!inA && !inB) continue;

                Vector2 center = RectTransformUtility.WorldToScreenPoint(cam, rtA.TransformPoint(rtA.rect.center));
                float dist = (center - screenPt).sqrMagnitude;
                if (dist < bestScore) { bestScore = dist; best = i; }
            }

            SetSelected(best);
            hoveredIndex = best;
        }

        private void SetSelected(int index)
        {
            // little tick noise when you hover something new
            if (hoveredIndex != index && index >= 0 && index < items.Count)
            {
                EmitSound(GTPlayer.Instance.RightHand.controllerTransform.position, "wpn_moveselect");
            }

            for (int i = 0; i < items.Count; i++)
                items[i].iconSelected.enabled = (i == index);
        }

        private void ReflowItems()
        {
            if (items.Count == 0) return;

            float w, h;
            if (items[0].icon != null)
            {
                RectTransform iconRT = items[0].icon.rectTransform;
                w = iconRT.rect.width;
                h = iconRT.rect.height;
            }
            else
            {
                RectTransform tRT = hexButton_Template.GetComponent<RectTransform>();
                w = tRT.rect.width;
                h = tRT.rect.height;
            }

            items[0].button.GetComponent<RectTransform>().anchoredPosition = Vector2.zero;

            int total = items.Count;
            if (total == 1) return;

            float tileSize = Mathf.Max(w, h);

            float ring1Radius = tileSize * 1.45f;
            float ring2Radius = tileSize * 2.55f;

            float[] ring1Angles = { 90f, 30f, -30f, -90f, -150f, 150f };
            int placed = 1;

            int ring1Count = Mathf.Min(total - 1, ring1Angles.Length);
            for (int i = 0; i < ring1Count; i++, placed++)
            {
                float a = ring1Angles[i] * Mathf.Deg2Rad;
                Vector2 pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ring1Radius;
                items[placed].button.GetComponent<RectTransform>().anchoredPosition = pos;
            }

            int remaining = total - placed;
            if (remaining > 0)
            {
                float offset = 15f;
                float step = 360f / remaining;

                for (int i = 0; i < remaining; i++, placed++)
                {
                    float angle = offset + step * i;
                    float a = angle * Mathf.Deg2Rad;
                    Vector2 pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ring2Radius;
                    items[placed].button.GetComponent<RectTransform>().anchoredPosition = pos;
                }
            }
        }
    }
}
