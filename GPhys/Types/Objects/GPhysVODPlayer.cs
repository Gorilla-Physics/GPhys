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
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Video;

namespace GPhys.Types.Objects
{
    public class GPhysVODPlayer : MonoBehaviour
    {
        private static int currentIndex = 0;
        private static float currentTime = 0f;
        public static VideoClip curentClip;

        private static GPhysVODPlayer host;
        private static readonly List<GPhysVODPlayer> activePlayers = new List<GPhysVODPlayer>();

        public VideoPlayer videoPlayer;

        private static VideoClip[] _clipsCache;

        private void Awake()
        {
            if (_clipsCache == null || _clipsCache.Length == 0)
            {
                _clipsCache = Plugin.Instance.VideoClips;
            }
        }

        private void OnEnable()
        {
            if (!activePlayers.Contains(this))
                activePlayers.Add(this);
            if (host == null)
                host = this;
        }

        private void OnDisable()
        {
            activePlayers.Remove(this);
            if (host == this)
                host = activePlayers.Count > 0 ? activePlayers[0] : null;
        }

        public void Start()
        {
            videoPlayer.loopPointReached += (VideoPlayer vp) => OnFinished();
            SyncToShared();
        }

        public void Update()
        {
            if (host == this)
            {
                if (videoPlayer.isPlaying)
                {
                    currentTime = (float)videoPlayer.time;
                }
                if (currentIndex == 0 && curentClip == null)
                {
                    OnFinished();
                }
            }
            else
            {
                SyncToShared();
            }
        }

        private void SyncToShared()
        {
            if (curentClip == null)
            {
                if (host == this)
                    OnFinished();
                return;
            }

            if (videoPlayer.clip != curentClip)
            {
                videoPlayer.clip = curentClip;
                videoPlayer.time = currentTime;
                videoPlayer.Play();
                return;
            }

            if (!videoPlayer.isPlaying)
            {
                videoPlayer.Play();
            }

            if (Mathf.Abs((float)videoPlayer.time - currentTime) > 1.5f)
            {
                videoPlayer.time = currentTime;
            }
        }

        public void OnFinished()
        {
            if (host != this)
                return;

            if (_clipsCache == null || _clipsCache.Length == 0)
            {
                _clipsCache = Plugin.Instance.VideoClips;
            }
            if (_clipsCache.Length == 0)
                return;

            VideoClip nextClip;
            if (_clipsCache.Length == 1)
            {
                nextClip = _clipsCache[0];
            }
            else
            {
                int safety = 0;
                do
                {
                    nextClip = _clipsCache[UnityEngine.Random.Range(0, _clipsCache.Length)];
                } while (nextClip == curentClip && ++safety < 20);
            }

            curentClip = nextClip;
            currentIndex = Array.IndexOf(_clipsCache, curentClip);
            currentTime = 0f;

            for (int i = 0; i < activePlayers.Count; i++)
            {
                var player = activePlayers[i];
                if (player == null || player.videoPlayer == null)
                    continue;
                player.videoPlayer.clip = curentClip;
                player.videoPlayer.time = 0;
                player.videoPlayer.Play();
            }
        }
    }
}