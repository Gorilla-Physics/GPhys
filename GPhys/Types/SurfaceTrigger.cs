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

using System;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    [RequireComponent(typeof(Collider))]
    public class SurfaceTrigger : MonoBehaviour
    {
        public bool useIncludeList = true;
        public List<GameObject> objectList = new List<GameObject>();
        public List<Type> componentTypeList = new List<Type>();

        public event Action<Collider> OnSurfaceDetected;
        public event Action<Collider> OnSurfaceLost;

        private readonly HashSet<Collider> _currentColliders = new HashSet<Collider>();

        private void OnCollisionEnter(Collision collision)
        {
            HandleEnter(collision.collider);
        }

        private void OnCollisionExit(Collision collision)
        {
            HandleExit(collision.collider);
        }

        private void OnTriggerEnter(Collider other)
        {
            HandleEnter(other);
        }

        private void OnTriggerExit(Collider other)
        {
            HandleExit(other);
        }

        private void HandleEnter(Collider col)
        {
            if (IsValid(col) && _currentColliders.Add(col))
            {
                OnSurfaceDetected?.Invoke(col);
            }
        }

        private void HandleExit(Collider col)
        {
            if (_currentColliders.Remove(col))
            {
                OnSurfaceLost?.Invoke(col);
            }
        }

        private bool IsValid(Collider col)
        {
            if (col == null) return false;
            if (col.transform.root == transform.root) return false;

            bool inObjectList = objectList.Contains(col.gameObject) || objectList.Contains(col.transform.root.gameObject);

            bool hasComponent = false;
            foreach (var type in componentTypeList)
            {
                if (col.GetComponent(type) != null || col.transform.root.GetComponent(type) != null)
                {
                    hasComponent = true;
                    break;
                }
            }

            bool inList = inObjectList || hasComponent;
            return useIncludeList ? inList : !inList;
        }

        public static SurfaceTrigger CreateFromCollider(
            Collider collider,
            Action<Collider> OnSurfaceDetected,
            Action<Collider> OnSurfaceLost,
            bool useIncludeList = true,
            List<GameObject> objectList = null,
            List<Type> componentTypeList = null)
        {
            var trigger = collider.gameObject.AddComponent<SurfaceTrigger>();
            trigger.useIncludeList = useIncludeList;
            trigger.objectList = objectList ?? new List<GameObject>();
            trigger.componentTypeList = componentTypeList ?? new List<Type>();
            trigger.OnSurfaceDetected += OnSurfaceDetected;
            trigger.OnSurfaceLost += OnSurfaceLost;
            return trigger;
        }
    }
}
