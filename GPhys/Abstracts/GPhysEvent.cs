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

using GPhys;
using GPhys.Abstracts;

using GPhys.Abstracts;

using GPhys.Types;
using UnityEngine;

namespace GPhys.Abstracts
{
    /// <summary>
    /// events
    /// </summary>
    public abstract class GPhysEvent : MonoBehaviour
    {
        public bool IsStarted { get; protected set; }

        public bool IsFinished { get; protected set; }

        public virtual void StartEvent()
        {
            if (IsStarted) return;
            IsStarted = true;
            OnEventStarted();
        }

        public virtual void UpdateEvent(float deltaTime)
        {
            if (!IsStarted || IsFinished) return;
            OnEventUpdate(deltaTime);
        }

        public virtual void EndEvent()
        {
            if (!IsStarted || IsFinished) return;
            IsFinished = true;
            OnEventEnded();
        }

        protected abstract void OnEventStarted();

        protected abstract void OnEventUpdate(float deltaTime);

        protected abstract void OnEventEnded();
    }
}
