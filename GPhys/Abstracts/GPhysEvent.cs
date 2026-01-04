using GPhys;
using GPhys.Abstracts;

using GPhys.Abstracts;

using GPhys.Types;
using UnityEngine;

namespace GPhys.Abstracts
{
    /// <summary>
    /// Abstract base class for a scripted event, such as a live event or scenario ending.
    /// </summary>
    public abstract class GPhysEvent : MonoBehaviour
    {
        /// <summary>
        /// Gets whether the event has started.
        /// </summary>
        public bool IsStarted { get; protected set; }

        /// <summary>
        /// Gets whether the event has finished.
        /// </summary>
        public bool IsFinished { get; protected set; }

        /// <summary>
        /// Called to start the event.
        /// </summary>
        public virtual void StartEvent()
        {
            if (IsStarted) return;
            IsStarted = true;
            OnEventStarted();
        }

        /// <summary>
        /// Called to update the event logic. Should be called every frame while the event is active.
        /// </summary>
        public virtual void UpdateEvent(float deltaTime)
        {
            if (!IsStarted || IsFinished) return;
            OnEventUpdate(deltaTime);
        }

        /// <summary>
        /// Called to end the event.
        /// </summary>
        public virtual void EndEvent()
        {
            if (!IsStarted || IsFinished) return;
            IsFinished = true;
            OnEventEnded();
        }

        /// <summary>
        /// Override to implement event start logic.
        /// </summary>
        protected abstract void OnEventStarted();

        /// <summary>
        /// Override to implement event update logic.
        /// </summary>
        protected abstract void OnEventUpdate(float deltaTime);

        /// <summary>
        /// Override to implement event end logic.
        /// </summary>
        protected abstract void OnEventEnded();
    }
}