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
using UnityEngine;
using UnityEngine.Events;

namespace GPhys.Types.Objects
{
    public class PathCorner : MonoBehaviour
    {
        private float m_flWait = 0f;
        private PathCorner m_target;
        public UnityEvent m_OnPass = new UnityEvent();
        private bool m_debugDraw = false;

        public float GetDelay() => m_flWait;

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
    }

    public class PathCornerCrash : PathCorner
    {
    }
}
