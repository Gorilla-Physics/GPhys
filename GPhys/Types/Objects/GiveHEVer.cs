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

using GPhys.Abstracts;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using static GPhys.Types.HEVSuit;

namespace GPhys.Types.Objects
{
    /// <summary>
    /// yuh
    /// </summary>
    public class GiveHEVer : MonoBehaviour
    {
        public void Update()
        {
            var player = GNPC.GlobalGorillaTransform;
            if (player != null && (transform.position - player.position).sqrMagnitude < 1.7f * 1.7f)
            {
                if (PlayerPrefs.GetInt("DidHEV", 0) == 0)
                {
                    HEVSuit.Instance.PlayPredefinedSequence("logon", true);
                    MusicPlayer.PlayMusic(14, false, 0f, 0f, false, 0.7f);
                    HEVSuit.Instance.hevEquiped = true;
                    HEVSuit.Instance.currentIntroStage = HEVSuit.SuitIntroStage.Logon;
                    PlayerPrefs.SetInt("DidHEV", 1);
                }
                else
                {
                    // skip the bullshit
                    HEVSuit.Instance.hevEquiped = true;
                    HEVSuit.Instance.PlayPredefinedSequence("logon_short", true);
                    MusicPlayer.PlayMusic(174, false, 0f, 0f, false, 0.7f);
                }
                Destroy(this.gameObject, 0.001f);
            }
        }
    }
}
