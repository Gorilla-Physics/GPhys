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

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GPhys.Types.Objects
{
    public class VRHandCanvasInteractor : MonoBehaviour
    {
        public bool isLeftHand = false;

        public float maxDistance = 10f;
        public LayerMask uiLayerMask = -1;

        public LineRenderer laserLine;
        public Material laserMaterial;
        public Color laserColor = Color.red;
        public float laserWidth = 0.002f;

        private Transform handTransform;
        private Camera eventCamera;
        private GraphicRaycaster currentRaycaster;
        private GameObject lastHovered;
        private bool triggerPressed;
        private Canvas[] canvasCache;
        private float nextCanvasScan;

        private void Start()
        {
            handTransform = isLeftHand ?
                GorillaTagger.Instance.leftHandTransform :
                GorillaTagger.Instance.rightHandTransform;

            SetupLaserRenderer();

            eventCamera = Camera.main;
        }

        private void SetupLaserRenderer()
        {
            if (laserLine == null)
            {
                laserLine = gameObject.AddComponent<LineRenderer>();
            }

            laserLine.material = laserMaterial;
            laserLine.startColor = laserColor;
            laserLine.endColor = laserColor;
            laserLine.startWidth = laserWidth;
            laserLine.endWidth = laserWidth;
            laserLine.positionCount = 2;
            laserLine.useWorldSpace = true;
            laserLine.enabled = false;
        }

        private void Update()
        {
            bool currentTriggerState = GetTriggerInput();

            if (PerformUIRaycast(out RaycastResult result))
            {
                HandleUIHover(result);
                ShowLaser(result.worldPosition);

                if (currentTriggerState && !triggerPressed)
                {
                    HandleUIClick(result);
                }
            }
            else
            {
                ClearHover();
                HideLaser();
            }

            triggerPressed = currentTriggerState;
        }

        private bool GetTriggerInput()
        {
            var rig = GorillaTagger.Instance.offlineVRRig;
            float triggerValue = isLeftHand ? rig.leftIndex.calcT : rig.rightIndex.calcT;
            return triggerValue > 0.5f;
        }

        private bool PerformUIRaycast(out RaycastResult result)
        {
            result = default;

            if (handTransform == null) return false;

            Vector3 rayOrigin = handTransform.position;
            Vector3 rayDirection = handTransform.forward;

            if (canvasCache == null || Time.unscaledTime >= nextCanvasScan)
            {
                canvasCache = FindObjectsOfType<Canvas>();
                nextCanvasScan = Time.unscaledTime + .5f;
            }

            foreach (var canvas in canvasCache)
            {
                if (!canvas) continue;
                if (canvas.renderMode == RenderMode.WorldSpace)
                {
                    var raycaster = canvas.GetComponent<GraphicRaycaster>();
                    if (raycaster != null && TestCanvasRaycast(raycaster, rayOrigin, rayDirection, out result))
                    {
                        currentRaycaster = raycaster;
                        return true;
                    }
                }
            }

            return false;
        }

        private bool TestCanvasRaycast(GraphicRaycaster raycaster, Vector3 rayOrigin, Vector3 rayDirection, out RaycastResult result)
        {
            result = default;

            Ray ray = new Ray(rayOrigin, rayDirection);

            if (!RayIntersectsCanvas(ray, raycaster.GetComponent<RectTransform>(), out Vector3 hitPoint))
                return false;

            if (Vector3.Distance(rayOrigin, hitPoint) > maxDistance)
                return false;

            var canvas = raycaster.GetComponent<Canvas>();
            var canvasTransform = canvas.GetComponent<RectTransform>();

            Vector2 localPoint;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasTransform,
                RectTransformUtility.WorldToScreenPoint(eventCamera, hitPoint),
                eventCamera,
                out localPoint))
            {
                var pointerData = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(eventCamera, hitPoint)
                };

                var results = new List<RaycastResult>();
                raycaster.Raycast(pointerData, results);

                if (results.Count > 0)
                {
                    result = results[0];
                    result.worldPosition = hitPoint;
                    return true;
                }
            }

            return false;
        }

        private bool RayIntersectsCanvas(Ray ray, RectTransform canvasRect, out Vector3 hitPoint)
        {
            hitPoint = Vector3.zero;

            Plane canvasPlane = new Plane(canvasRect.forward, canvasRect.position);

            if (canvasPlane.Raycast(ray, out float distance))
            {
                hitPoint = ray.GetPoint(distance);

                Vector3 localPoint = canvasRect.InverseTransformPoint(hitPoint);
                var rect = canvasRect.rect;

                return localPoint.x >= rect.xMin && localPoint.x <= rect.xMax &&
                       localPoint.y >= rect.yMin && localPoint.y <= rect.yMax;
            }

            return false;
        }

        private void HandleUIHover(RaycastResult result)
        {
            var hoveredObject = result.gameObject;

            if (hoveredObject != lastHovered)
            {
                if (lastHovered != null)
                {
                    ExecuteEvents.Execute(lastHovered, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
                }

                if (hoveredObject != null)
                {
                    var pointerData = new PointerEventData(EventSystem.current);
                    ExecuteEvents.Execute(hoveredObject, pointerData, ExecuteEvents.pointerEnterHandler);
                }

                lastHovered = hoveredObject;
            }
        }

        private void HandleUIClick(RaycastResult result)
        {
            if (result.gameObject != null)
            {
                var pointerData = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(eventCamera, result.worldPosition)
                };

                ExecuteEvents.Execute(result.gameObject, pointerData, ExecuteEvents.pointerClickHandler);
            }
        }

        private void ClearHover()
        {
            if (lastHovered != null)
            {
                ExecuteEvents.Execute(lastHovered, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
                lastHovered = null;
            }
        }

        private void ShowLaser(Vector3 endPoint)
        {
            if (laserLine != null)
            {
                laserLine.enabled = true;
                laserLine.SetPosition(0, handTransform.position);
                laserLine.SetPosition(1, endPoint);
            }
        }

        private void HideLaser()
        {
            if (laserLine != null)
            {
                laserLine.enabled = false;
            }
        }

        private void OnDisable()
        {
            ClearHover();
            HideLaser();
        }
    }
}
