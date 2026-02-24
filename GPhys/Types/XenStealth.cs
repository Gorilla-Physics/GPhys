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

using GPhys.Abstracts;
using GPhys.Types.Objects;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public class XenStealth : Singleton<XenStealth>
    {
        #region Stealth Bools

        public bool hasAlerted = false;

        #endregion Stealth Bools

        #region NPCs to Alert

        public event Action OnAlertAllNPCs;

        #endregion NPCs to Alert

        public void Init()
        {
            DontDestroyOnLoad(this.gameObject);
        }

        public void AlertAll()
        {
            if (hasAlerted) return;
            Debug.Log("[XenStealth] Alerting all NPCs.");
            hasAlerted = true;
            OnAlertAllNPCs?.Invoke();
        }
    }
}
