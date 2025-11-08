using GPhys.Types.Abstracts;
using GPhys.Types.Objects;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public class XenStealth : MonoBehaviour
    {
        private static XenStealth instance = null;

        public static XenStealth Instance
        {
            get
            {
                if (instance == null)
                {
                    var obj = new GameObject("XenStealth");
                    instance = obj.AddComponent<XenStealth>();
                    instance.Init();
                }
                return instance;
            }
        }

        #region Stealth Bools

        public bool hasAlerted = false;

        #endregion Stealth Bools

        #region NPCs to Alert

        public event Action OnAlertAllNPCs;

        #endregion NPCs to Alert

        public void Init()
        {
            instance = this;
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