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
using UnityEngine.Events;

namespace GPhys.Types.Objects
{
    public class PathCorner : MonoBehaviour
    {
        internal float Wait, Speed;
        internal string Activity;
        internal GameObject PassingEntity { get; private set; }
        private PathCorner m_target;
        public UnityEvent m_OnPass = new UnityEvent();
        private bool m_debugDraw = false;

        public Dictionary<string, bool> m_params = new Dictionary<string, bool>();

        public bool DoesHaveParam(string paramName)
        {
            return m_params.ContainsKey(paramName);
        }

        public bool GetParam(string paramName)
        {
            if (m_params.TryGetValue(paramName, out bool value))
            {
                return value;
            }
            return false;
        }

        public void SetParam(string paramName, bool value)
        {
            m_params[paramName] = value;
        }

        public float GetDelay() => Wait;

        public void SetNextPathCorner(PathCorner nextCorner)
        {
            m_target = nextCorner;
        }

        public void InputInPass()
        {
            m_OnPass.Invoke();
        }

        public PathCorner GetNextPathCorner()
        {
            if(m_target != null)
            {
                return m_target;
            }
            return null;
        }
        public void InputSetNextPathCorner(PathCorner nextCorner) => SetNextPathCorner(nextCorner);
        public void InputPass() => InputInPass();

        internal void Pass(GameObject npc)
        {
            PassingEntity = npc;
            try { InputPass(); }
            finally { PassingEntity = null; }
        }
    }

    public class PathCornerCrash : PathCorner
    {
    }
}
