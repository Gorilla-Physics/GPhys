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
    public class RicManager : Singleton<RicManager>
    {
        public List<Ric> rics = new List<Ric>();

        private GameObject ricochetPrefab;

        public class Ric
        {
            public Vector3 position;
            public Quaternion rotation;

            public Ric(Vector3 position, Quaternion rotation)
            {
                this.position = position;
                this.rotation = rotation;
            }
        }

        protected override void Awake()
        {
            base.Awake();
            ricochetPrefab = PrecacheAsset<GameObject>("RicMachine");
        }

        public void SpawnRicochet(Vector3 position, Quaternion rotation = default, bool useSound = true)
        {
            if (rotation == default) rotation = Quaternion.identity;
            if (ricochetPrefab != null)
            {
                Vector3 posOffset = position + rotation * Vector3.forward * 0.1f; 
                Quaternion offset = Quaternion.Euler(270f, 0f, 0f);
                GameObject effect = UnityEngine.Object.Instantiate(ricochetPrefab, posOffset, rotation * offset);
                UnityEngine.Object.Destroy(effect, 5f);
            }
            if (useSound)
            {
                ComponentExtensions.PlayClipAtPoint(ImpactSoundManager.Instance.GetRandomTink(), position);
            }
            rics.Add(new Ric(position, rotation));
        }

        public void ItsAliveee()
        {
            Debug.Log("RicManager is alive and ready to spawn ricochets!");
        }
    }
}
