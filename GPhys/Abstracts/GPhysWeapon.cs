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

using GPhys.Types;
using GPhys.Types.Objects;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Abstracts
{
    public abstract class GPhysWeapon : MonoBehaviour
    {
        public bool enableInputDebouncing = true;
        public float inputDebounceTime = 0.1f;

        public GPhysHoldable holdableComponent;
        public AudioSource audioSource;
        public Rigidbody weaponRigidbody;

        private Dictionary<HEVSuit.HEVHand.HEVInput.HEVHandInputType, bool> inputStates =
            new Dictionary<HEVSuit.HEVHand.HEVInput.HEVHandInputType, bool>();

        private Dictionary<HEVSuit.HEVHand.HEVInput.HEVHandInputType, float> lastInputTime =
            new Dictionary<HEVSuit.HEVHand.HEVInput.HEVHandInputType, float>();

        protected bool isInHand = false;
        protected bool isInLeftHand = false;
        protected bool wasInHand = false;
        protected float lastActionTime = 0f;

        public virtual void Start()
        {
            holdableComponent = GetComponent<GPhysHoldable>();
            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();
            if (weaponRigidbody == null)
                weaponRigidbody = GetComponent<Rigidbody>();

            InitializeInputStates();
            OnWeaponInitialize();
        }

        private void InitializeInputStates()
        {
            foreach (HEVSuit.HEVHand.HEVInput.HEVHandInputType inputType in
                     Enum.GetValues(typeof(HEVSuit.HEVHand.HEVInput.HEVHandInputType)))
            {
                inputStates[inputType] = false;
                lastInputTime[inputType] = 0f;
            }
        }

        public virtual void Update()
        {
            if (holdableComponent == null)
                return;

            wasInHand = isInHand;
            isInHand = holdableComponent.InHand;
            isInLeftHand = holdableComponent.InLeftHand;

            if (isInHand && !wasInHand)
            {
                OnWeaponPickup(isInLeftHand);
            }
            else if (!isInHand && wasInHand)
            {
                OnWeaponDrop();
            }

            if (isInHand)
            {
                HandleWeaponInHand();
                ProcessInputs();
            }
            else
            {
                HandleWeaponNotInHand();
            }

            OnWeaponUpdate();
        }

        private void ProcessInputs()
        {
            HEVSuit.HEVHand handManager = isInLeftHand
                ? HEVSuit.Instance.HEVHands.leftHand
                : HEVSuit.Instance.HEVHands.rightHand;

            foreach (HEVSuit.HEVHand.HEVInput.HEVHandInputType inputType in
                     Enum.GetValues(typeof(HEVSuit.HEVHand.HEVInput.HEVHandInputType)))
            {
                float inputValue = handManager.manager.GetInput(inputType);
                bool isPressed = inputValue > 0.5f;
                bool wasPressed = inputStates[inputType];

                if (isPressed && !wasPressed)
                {
                    OnInputPressed(inputType, inputValue);
                }
                else if (!isPressed && wasPressed)
                {
                    OnInputReleased(inputType);
                }
                else if (isPressed && wasPressed)
                {
                    OnInputHeld(inputType, inputValue);
                }

                inputStates[inputType] = isPressed;

                if (isPressed && ShouldProcessInput(inputType))
                {
                    OnAction(inputType);
                    lastInputTime[inputType] = Time.time;
                    lastActionTime = Time.time;
                }
            }
        }

        private bool ShouldProcessInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType inputType)
        {
            if (!enableInputDebouncing)
                return true;

            return Time.time - lastInputTime[inputType] >= inputDebounceTime;
        }

        private void HandleWeaponInHand()
        {
            if (weaponRigidbody != null)
            {
                weaponRigidbody.isKinematic = true;
            }
        }

        private void HandleWeaponNotInHand()
        {
            if (weaponRigidbody != null)
            {
                weaponRigidbody.isKinematic = false;
            }
        }

        protected bool IsInputPressed(HEVSuit.HEVHand.HEVInput.HEVHandInputType inputType)
        {
            return inputStates.ContainsKey(inputType) && inputStates[inputType];
        }

        protected float GetInputValue(HEVSuit.HEVHand.HEVInput.HEVHandInputType inputType)
        {
            if (holdableComponent == null || !isInHand)
                return 0f;

            HEVSuit.HEVHand handManager = isInLeftHand
                ? HEVSuit.Instance.HEVHands.leftHand
                : HEVSuit.Instance.HEVHands.rightHand;

            return handManager.manager.GetInput(inputType);
        }

        protected bool CanPerformAction(float cooldownTime = 0f)
        {
            return Time.time - lastActionTime >= cooldownTime;
        }

        protected void PlayRandomSound(AudioClip[] sounds, float volumeScale = 1f)
        {
            if (audioSource != null && sounds != null && sounds.Length > 0)
            {
                AudioClip clip = sounds[UnityEngine.Random.Range(0, sounds.Length)];
                audioSource.PlayOneShot(clip, volumeScale);
            }
        }

        protected Transform GetHandTransform()
        {
            if (!isInHand)
                return null;

            return isInLeftHand
                ? GorillaTagger.Instance.leftHandTransform
                : GorillaTagger.Instance.rightHandTransform;
        }

        public abstract void OnAction(HEVSuit.HEVHand.HEVInput.HEVHandInputType inputType);

        protected virtual void OnWeaponInitialize()
        { }

        protected virtual void OnWeaponUpdate()
        { }

        protected virtual void OnWeaponPickup(bool isLeftHand)
        { }

        protected virtual void OnWeaponDrop()
        { }

        protected virtual void OnInputPressed(HEVSuit.HEVHand.HEVInput.HEVHandInputType inputType, float inputValue)
        { }

        protected virtual void OnInputReleased(HEVSuit.HEVHand.HEVInput.HEVHandInputType inputType)
        { }

        protected virtual void OnInputHeld(HEVSuit.HEVHand.HEVInput.HEVHandInputType inputType, float inputValue)
        { }

        public bool IsInHand => isInHand;
        public bool IsInLeftHand => isInLeftHand;
        public float TimeSinceLastAction => Time.time - lastActionTime;
    }
}
