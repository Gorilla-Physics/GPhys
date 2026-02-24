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
    public class CampaignTrigger : MonoBehaviour
    {
        public string triggerName = "Trigger";

        public event EventHandler<CampaignTriggerActivatedEventArgs> OnCampaignTriggerActivated;

        public void OnTriggerEnter(Collider other)
        {
            if (
                other != GorillaTagger.Instance.bodyCollider
                && other != GorillaTagger.Instance.headCollider && other.transform.root != GorillaTagger.Instance.transform
            )
            {
                return;
            }
            Debug.Log($"[CampaignTrigger] Trigger '{triggerName}' activated by player.");
            OnCampaignTriggerActivated?.Invoke(this, new CampaignTriggerActivatedEventArgs(triggerName));
        }
    }

    public class CampaignTriggerActivatedEventArgs : EventArgs
    {
        public string TriggerName { get; private set; }

        public CampaignTriggerActivatedEventArgs(string triggerName)
        {
            TriggerName = triggerName;
        }
    }
}
