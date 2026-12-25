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
using UnityEngine;
using UnityEngine.Events;

namespace GPhys.Types.Objects
{
    public enum TrackOrientationType
    {
        FacePath = 0,       
        FacePathAngles = 1,          
    }

    public class PathTrack : MonoBehaviour
    {
        private const int SF_PATH_DISABLED = 0x00000001;
        private const int SF_PATH_ALTERNATE = 0x00008000;
        private const int SF_PATH_ALTREVERSE = 0x00000004;

        public PathTrack m_pnext;
        public PathTrack m_pprevious;
        public PathTrack m_paltpath;
        public float m_flRadius = 0f;
        public float m_length = 0f;
        public string m_altName = "";
        public TrackOrientationType m_eOrientationType = TrackOrientationType.FacePath;
        internal float Speed;
        internal int Flags { set => m_spawnflags = value; }
        internal GameObject PassingEntity { get; private set; }
        private int m_spawnflags = 0;
        public UnityEvent m_OnPass = new UnityEvent();
        public UnityEvent m_OnTeleport = new UnityEvent();

        private static int s_nCurrIterVal = 0;
        private static bool s_bIsIterating = false;

        private int m_nIterVal = -1;

        private void Awake()
        {
            m_nIterVal = -1;
        }

        private void Start()
        {
            if (!string.IsNullOrEmpty(gameObject.name))
            {
                Link();
            }
        }

        public static PathTrack GeneratePathTrackFromPoints(Vector3[] points, string name, TrackOrientationType orientationType)
        {
            if (points == null || points.Length == 0) return null;
            PathTrack firstTrack = null;
            PathTrack prevTrack = null;
            for (int i = 0; i < points.Length; i++)
            {
                GameObject trackObj = new GameObject($"{name}_Track_{i}");
                trackObj.transform.localPosition = points[i];
                trackObj.transform.parent = null;
                PathTrack track = trackObj.AddComponent<PathTrack>();
                track.m_eOrientationType = orientationType;
                if (firstTrack == null)
                    firstTrack = track;
                if (prevTrack != null)
                {
                    prevTrack.m_pnext = track;
                    track.m_pprevious = prevTrack;
                }
                prevTrack = track;
            }
            if (prevTrack != null)
            {
                prevTrack.m_pnext = firstTrack;
                firstTrack.m_pprevious = prevTrack;
            }
            return firstTrack;
        }

        public void Link()
        {
            if (m_pnext != null)
            {
                if (m_pnext == this)
                {
                    Log.Warn($"[PathTrack] ERROR: path_track ({gameObject.name}) refers to itself as a target!");
                }
                else
                {
                    m_pnext.SetPrevious(this);
                }
            }

            if (!string.IsNullOrEmpty(m_altName) && m_paltpath != null)
            {
                m_paltpath.SetPrevious(this);
            }
        }

        public static void BeginIteration()
        {
            Debug.Assert(!s_bIsIterating, "[PathTrack] BeginIteration called while already iterating!");
            ++s_nCurrIterVal;
            s_bIsIterating = true;
        }

        public static void EndIteration()
        {
            Debug.Assert(s_bIsIterating, "[PathTrack] EndIteration called without a matching BeginIteration!");
            s_bIsIterating = false;
        }

        public void Visit()
        {
            m_nIterVal = s_nCurrIterVal;
        }

        public bool HasBeenVisited()
        {
            return m_nIterVal == s_nCurrIterVal;
        }

        public bool HasAlternatePath() => m_paltpath != null;

        public void EnableAlternatePath()
        {
            if (m_paltpath != null)
                m_spawnflags |= SF_PATH_ALTERNATE;
        }

        public void DisableAlternatePath()
        {
            if (m_paltpath != null)
                m_spawnflags &= ~SF_PATH_ALTERNATE;
        }

        public void ToggleAlternatePath()
        {
            if (m_paltpath != null)
            {
                if ((m_spawnflags & SF_PATH_ALTERNATE) == 0)
                    EnableAlternatePath();
                else
                    DisableAlternatePath();
            }
        }

        public bool IsPathEnabled() => (m_spawnflags & SF_PATH_DISABLED) == 0;

        public void EnablePath() => m_spawnflags &= ~SF_PATH_DISABLED;
        public void DisablePath() => m_spawnflags |= SF_PATH_DISABLED;

        public void TogglePath()
        {
            if ((m_spawnflags & SF_PATH_DISABLED) != 0)
                EnablePath();
            else
                DisablePath();
        }

        public void InputPass() { m_OnPass.Invoke(); }

        internal void Pass(GameObject npc)
        {
            PassingEntity = npc;
            try { InputPass(); }
            finally { PassingEntity = null; }
        }
        public void InputTeleport() { m_OnTeleport.Invoke(); }
        public void InputEnableAlternatePath() { EnableAlternatePath(); }
        public void InputDisableAlternatePath() { DisableAlternatePath(); }
        public void InputToggleAlternatePath() { ToggleAlternatePath(); }
        public void InputEnablePath() { EnablePath(); }
        public void InputDisablePath() { DisablePath(); }
        public void InputTogglePath() { TogglePath(); }

        public static PathTrack ValidPath(PathTrack path, bool testFlag)
        {
            if (path == null) return null;
            if (testFlag && (path.m_spawnflags & SF_PATH_DISABLED) != 0) return null;
            return path;
        }

        public static void Project(PathTrack pstart, PathTrack pend, ref Vector3 origin, float dist)
        {
            if (pstart != null && pend != null)
            {
                Vector3 dir = (pend.transform.localPosition - pstart.transform.localPosition).normalized;
                origin = pend.transform.localPosition + dir * dist;
            }
        }

        public PathTrack GetNext()
        {
            if (m_paltpath != null
                && (m_spawnflags & SF_PATH_ALTERNATE) != 0
                && (m_spawnflags & SF_PATH_ALTREVERSE) == 0)
            {
                return m_paltpath;
            }
            return m_pnext;
        }

        public PathTrack GetPrevious()
        {
            if (m_paltpath != null
                && (m_spawnflags & SF_PATH_ALTERNATE) != 0
                && (m_spawnflags & SF_PATH_ALTREVERSE) != 0)
            {
                return m_paltpath;
            }
            return m_pprevious;
        }

        public PathTrack GetNextInDir(bool bForward)
            => bForward ? GetNext() : GetPrevious();

        public void SetPrevious(PathTrack pprev)
        {
            if (pprev != null && pprev.gameObject.name != m_altName)
                m_pprevious = pprev;
        }

        public PathTrack LookAhead(ref Vector3 origin, float dist, bool move, out PathTrack pNextNext)
        {
            pNextNext = null;
            PathTrack pcurrent = this;
            float originalDist = dist;
            Vector3 currentPos = origin;

            bool bForward = true;
            if (dist < 0f)
            {
                dist = -dist;
                bForward = false;
            }

            while (dist > 0f)
            {
                PathTrack nextInDir = pcurrent.GetNextInDir(bForward);

                if (ValidPath(nextInDir, !move) == null)
                {
                    if (!move)
                        Project(pcurrent.GetNextInDir(!bForward), pcurrent, ref origin, dist);
                    return null;
                }

                Vector3 dir = nextInDir.transform.localPosition - currentPos;
                float length = dir.magnitude;

                if (length == 0f && ValidPath(nextInDir.GetNextInDir(bForward), !move) == null)
                {
                    pNextNext = null;
                    if (dist == originalDist)
                        return null;     
                    return nextInDir;
                }

                if (length > dist)
                {
                    origin = currentPos + dir * (dist / length);
                    pNextNext = nextInDir;
                    return pcurrent;
                }

                dist -= length;
                currentPos = nextInDir.transform.localPosition;
                pcurrent = nextInDir;
                origin = currentPos;
            }

            pNextNext = pcurrent.GetNextInDir(bForward);
            return pcurrent;
        }

        public PathTrack Nearest(Vector3 origin)
        {
            Vector3 delta = origin - transform.localPosition;
            delta.y = 0f;
            float minDist = delta.magnitude;
            PathTrack pnearest = this;
            PathTrack ppath = GetNext();

            int deadCount = 0;
            while (ppath != null && ppath != this)
            {
                if (++deadCount > 9999)
                {
                    Log.Warn($"[PathTrack] Bad sequence of path_tracks from {gameObject.name}");
                    Debug.Assert(false);
                    return null;
                }

                delta = origin - ppath.transform.localPosition;
                delta.y = 0f;
                float dist = delta.magnitude;

                if (dist < minDist)
                {
                    minDist = dist;
                    pnearest = ppath;
                }

                ppath = ppath.GetNext();
            }

            return pnearest;
        }

        public TrackOrientationType GetOrientationType() => m_eOrientationType;

        public Quaternion GetOrientation(bool bForwardDir)
        {
            if (m_eOrientationType == TrackOrientationType.FacePathAngles)
                return transform.localRotation;

            PathTrack pPrev = this;
            PathTrack pNext = GetNextInDir(bForwardDir);

            if (pNext == null)
            {
                pPrev = GetNextInDir(!bForwardDir);
                pNext = this;
            }

            Vector3 vecDir = pNext.transform.localPosition - pPrev.transform.localPosition;
            if (vecDir == Vector3.zero)
                return Quaternion.identity;

            return Quaternion.LookRotation(vecDir, Vector3.up);
        }

        public void Update()
        {
            if (GConsole.gphys_debug.GetInt() != 1) return;
            var next = GetNext();
            if (next && next != this) VisualDebug.Instance.DrawLine(transform.position, next.transform.position, Color.green);
        }
    }
}