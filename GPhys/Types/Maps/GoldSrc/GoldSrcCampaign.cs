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

using System;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcCampaign
    {
        internal readonly Dictionary<string, int> Globals = new(StringComparer.OrdinalIgnoreCase);
        internal readonly Dictionary<string, (bool Removed, bool On)> SharedEntities = new(StringComparer.OrdinalIgnoreCase);
        internal readonly Dictionary<string, Dictionary<int, (bool Removed, bool On)>> EntitiesByMap = new(StringComparer.OrdinalIgnoreCase);
        internal AudioSource MusicSource;
        internal int MusicIndex = -1;
        internal int PendingTrack;

        internal void DiscardMusic()
        {
            if (MusicIndex >= 0 && MusicPlayer.CurrentIndex == MusicIndex) MusicPlayer.StopMusic();
            if (MusicSource)
            {
                if (MusicSource.clip) UnityEngine.Object.Destroy(MusicSource.clip);
                UnityEngine.Object.Destroy(MusicSource.gameObject);
            }
            MusicSource = null;
            MusicIndex = -1;
            PendingTrack = 0;
        }

        internal sealed class Arrival
        {
            internal readonly List<TravelingNpc> Npcs = new();
            internal string PreviousMap, Landmark, Train;
            internal Vector3 Offset, TrainOffset;
            internal Vector3? SourceLandmark;
            internal Quaternion Rotation, TrainRotation;
        }

        internal sealed class TravelingNpc
        {
            internal MapEntity Entity;
            internal Vector3 Offset;
            internal Quaternion Rotation;
            internal float Health;
            internal bool InTransitionVolume;
        }
    }
}
