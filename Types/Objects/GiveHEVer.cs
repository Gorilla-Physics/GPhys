using GPhys.Abstracts;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    /// <summary>
    /// yuh
    /// </summary>
    public class GiveHEVer : MonoBehaviour
    {
        public void Update()
        {
            if (Vector3.Distance(this.transform.position, GNPC.GlobalGorillaTransform.position) < 1.7f)
            {
                HEVSuit.Instance.PlayPredefinedSequence("logon", true);
                MusicPlayer.PlayMusic(14, false, 0f, 0f, false, 0.7f);
                HEVSuit.Instance.hevEquiped = true;
                HEVSuit.Instance.currentIntroStage = HEVSuit.SuitIntroStage.Logon;
                Destroy(this.gameObject, 0.001f);
            }
        }
    }
}