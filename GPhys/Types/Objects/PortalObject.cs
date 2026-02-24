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

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(Collider))]
    public class PortalObject : MonoBehaviour
    {
        private GameObject cloneObject;

        private int inPortalCount = 0;

        public Portal inPortal;
        public Portal outPortal;

        private new Rigidbody rigidbody;
        protected new Collider collider;

        private static readonly Quaternion halfTurn = Quaternion.Euler(0.0f, 180.0f, 0.0f);

        public float lastPortalSide = 0f;

        public static List<PortalObject> allPortalObjects = new List<PortalObject>();

        private Coroutine cloneDisableCoroutine;
        private bool isExitingPortal = false;

        protected virtual void Awake()
        {
            StartCoroutine(WaitForPrefabAndInitialize());
        }

        private IEnumerator WaitForPrefabAndInitialize()
        {
            GameObject prefab = null;
            int tries = 0;
            const int maxTries = 30;

            while ((prefab = GetPrefab()) == null && tries < maxTries)
            {
                tries++;
                yield return null;
            }

            if (prefab == null)
            {
                Debug.LogWarning($"PortalObject: Prefab not found after {maxTries} tries for '{gameObject.name}'. Clone will not be created.");
                yield break;
            }

            cloneObject = Instantiate(prefab, new Vector3(-1000.0f, 1000.0f, -1000.0f), Quaternion.identity);
            cloneObject.SetActive(false);

            rigidbody = GetComponent<Rigidbody>();
            collider = GetComponent<Collider>();

            for (int i = 0; i < cloneObject.transform.childCount; ++i)
            {
                var child = cloneObject.transform.GetChild(i);
                var childMeshFilter = child.GetComponent<MeshFilter>();
                var childMeshRenderer = child.GetComponent<MeshRenderer>();
                foreach (var comp in child.GetComponents<Component>())
                {
                    if (comp != childMeshFilter && comp != childMeshRenderer && !(comp is Transform))
                        Destroy(comp);
                }
            }
            foreach (var comp in cloneObject.GetComponents<Component>())
            {
                if (comp != cloneObject.GetComponent<MeshFilter>() &&
                    comp != cloneObject.GetComponent<MeshRenderer>() &&
                    !(comp is Transform))
                {
                    Destroy(comp);
                }
            }
            foreach (var rb in cloneObject.GetComponentsInChildren<Rigidbody>())
                Destroy(rb);
            foreach (var col in cloneObject.GetComponentsInChildren<Collider>())
                Destroy(col);

            allPortalObjects.Add(this);
        }

        private GameObject GetPrefab()
        {
            string nameWithoutClone = gameObject.name.Replace("(Clone)", "").Trim();
            var prefabEntry = Plugin.Instance.allPrefabs.Find(p => p.Prefab.name.Trim().Contains(nameWithoutClone));
            return prefabEntry?.Prefab;
        }

        public virtual void OnDestroy()
        {
            allPortalObjects.Remove(this);
            Portal.portalObjects.Remove(this);
            if (cloneObject != null)
                Destroy(cloneObject);
        }

        private void LateUpdate()
        {
            if (inPortal == null || outPortal == null || cloneObject == null)
            {
                if (cloneObject != null)
                    cloneObject.SetActive(false);
                return;
            }

            if (cloneObject.activeSelf && inPortal.IsPlaced && outPortal.IsPlaced)
            {
                var inTransform = inPortal.transform;
                var outTransform = outPortal.transform;

                Vector3 relativePos = inTransform.InverseTransformPoint(transform.position);
                relativePos = halfTurn * relativePos;
                cloneObject.transform.position = outTransform.TransformPoint(relativePos);

                Quaternion relativeRot = Quaternion.Inverse(inTransform.rotation) * transform.rotation;
                relativeRot = halfTurn * relativeRot;
                cloneObject.transform.rotation = outTransform.rotation * relativeRot;
            }
            else
            {
                cloneObject.transform.position = new Vector3(-1000.0f, 1000.0f, -1000.0f);
            }
        }

        public bool insidePortal = false;

        public void SetIsInPortal(Portal inPortal, Portal outPortal)
        {
            this.inPortal = inPortal;
            this.outPortal = outPortal;
            insidePortal = true;
            lastPortalSide = inPortal.transform.InverseTransformPoint(transform.position).z;

            collider.excludeLayers = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
            if (cloneObject != null && inPortal.IsPlaced && outPortal.IsPlaced)
                cloneObject.SetActive(true);

            ++inPortalCount;
            StartCoroutine(DisableInterpolationTemporarily(3f));

            if (cloneDisableCoroutine != null)
            {
                StopCoroutine(cloneDisableCoroutine);
                cloneDisableCoroutine = null;
            }
            isExitingPortal = false;
        }
        private IEnumerator DisableInterpolationTemporarily(float duration)
        {
            var originalMode = rigidbody.interpolation;
            rigidbody.interpolation = RigidbodyInterpolation.None;
            yield return new WaitForSeconds(duration);
            rigidbody.interpolation = originalMode;
        }
        public void ExitPortal()
        {
            --inPortalCount;
            if (inPortalCount <= 0)
            {
                inPortalCount = 0;
                insidePortal = false;
                inPortal = null;
                outPortal = null;
                lastPortalSide = 0f;
                collider.excludeLayers = 0;
            }
        }

        public bool isWarping = false;
        public void Warp()
        {
            if (inPortal == null || outPortal == null) return;
            if (isWarping) return; 
            isWarping = true;

            var inTransform = inPortal.transform;
            var outTransform = outPortal.transform;

            Vector3 relativePos = inTransform.InverseTransformPoint(transform.position);
            relativePos = halfTurn * relativePos;
            transform.position = outTransform.TransformPoint(relativePos);

            Quaternion relativeRot = Quaternion.Inverse(inTransform.rotation) * transform.rotation;
            relativeRot = halfTurn * relativeRot;
            transform.rotation = outTransform.rotation * relativeRot;

            Vector3 relativeVel = inTransform.InverseTransformDirection(rigidbody.velocity);
            relativeVel = halfTurn * relativeVel;
            rigidbody.velocity = outTransform.TransformDirection(relativeVel);

            var tmp = inPortal;
            inPortal = outPortal;
            outPortal = tmp;

            lastPortalSide = 0.1f;
            collider.excludeLayers = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
            StartCoroutine(WarpCooldown());
        }

        private IEnumerator WarpCooldown()
        {
            yield return new WaitForSeconds(0.1f);
            isWarping = false;
            cloneObject.SetActive(false);
        }
        public class PortalObjectWarpedFlag : MonoBehaviour { }
    }
}
