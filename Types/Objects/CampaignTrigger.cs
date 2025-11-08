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