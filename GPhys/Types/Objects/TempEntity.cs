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
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public abstract class TempEntity : MonoBehaviour
    {
        public static List<TempEntity> ActiveTempEntities = new List<TempEntity>();
        private bool didExpire;

        public virtual void Start()
        {
            ActiveTempEntities.Add(this);
            Spawn();
        }

        public virtual void Spawn()
        {
        }

        public virtual void Expire()
        {
            didExpire = true;
            if (gameObject != null)
                Destroy(gameObject);
        }

        public void Destroy()
        {
            if (!didExpire)
                Expire();
            ActiveTempEntities.Remove(this);
        }
    }
}
