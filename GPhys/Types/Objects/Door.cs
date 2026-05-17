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
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Door : MonoBehaviour
    {
        public enum DoorType { Linear, Rotating, Nothing } // nothing is where somewhere else handles the movement.
        public enum DoorState { Closed, Opening, Open, Closing }

        public DoorType doorType = DoorType.Rotating;
        public bool isLocked = false;
        public bool startOpen = false;
        public bool autoClose = false;
        public float openSpeed = 2f;
        public float waitTime = 3f;
        public float blockDamage = 0f;
        public Vector3 moveDirection = Vector3.up;
        public float moveDistance = 2f;
        public Vector3 rotateAxis = Vector3.up;
        public float rotateAngle = 90f;

        public AudioClip openSound;
        public AudioClip closeSound;
        public AudioClip lockedSound;
        public AudioClip unlockedSound;
        public AudioSource audioSource;

        public event Action OnOpen;
        public event Action OnClose;
        public event Action OnBlockedOpening;
        public event Action OnBlockedClosing;
        public event Action OnFullyOpen;
        public event Action OnFullyClosed;
        public event Action OnLockedUse;

        private DoorState state = DoorState.Closed;
        private Vector3 closedPosition;
        private Vector3 openPosition;
        private Quaternion closedRotation;
        private Quaternion openRotation;
        private Coroutine moveCoroutine;

        public Bounds DoorBounds
        {
            get
            {
                if (TryGetComponent<Collider>(out var collider))
                {
                    return collider.bounds;
                }
                else if (TryGetComponent<Renderer>(out var renderer))
                {
                    return renderer.bounds;
                }
                else
                {
                    return new Bounds(transform.position, Vector3.one);
                }
            }
        }

        public bool LeftTrigger;
        public bool WasLeftTrigger;
        public bool RightTrigger;
        public bool WasRightTrigger;

        public GameObject Gibs;
        public bool CanDestroy = true;

        public bool isScripted = false;
        public Transform ButtonTransform; // if not null, we use this as a reference instead of the door itself for player distance checks

        public Transform DoorHandle;
        private const float HandleMinAngle = -30f;
        private const float HandleDefaultAngle = 0f;
        private const float HandleMoveDuration = 0.07f;
        private const float HandleJiggleCount = 3f;

        private Coroutine handleCoroutine;

        public bool isOpen => state == DoorState.Open || state == DoorState.Opening;

        private void Awake()
        {
            closedPosition = transform.localPosition;
            closedRotation = transform.localRotation;

            if (doorType == DoorType.Linear)
            {
                openPosition = closedPosition + moveDirection.normalized * moveDistance;
            }
            else if (doorType == DoorType.Rotating)
            {
                openRotation = closedRotation * Quaternion.AngleAxis(rotateAngle, rotateAxis.normalized);
            }
        }

        private void Start()
        {
            if (startOpen)
            {
                if (doorType == DoorType.Linear)
                    transform.localPosition = openPosition;
                else if (doorType == DoorType.Rotating)
                    transform.localRotation = openRotation;
                state = DoorState.Open;
            }
            else
            {
                state = DoorState.Closed;
            }

            if (CanDestroy)
            {
                Hint h = this.AddComponent<Hint>();
                h.hintType = Hint.Hint_e.HINT_HUNTER_DESTROYDOOR; // hunters can destroy us!
                h.hintData = new object[1];
                h.hintTypeTargets = new Type[1];
                h.hintData[0] = this;
                h.hintTypeTargets[0] = typeof(Hunter);
                h.noticeRange = 15f;
            }

            audioSource = gameObject.GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            if (openSound == null)
            {
                openSound = PrecacheAsset<AudioClip>("default_move");
                closeSound = PrecacheAsset<AudioClip>("default_stop");
                lockedSound = PrecacheAsset<AudioClip>("default_locked");
            }

            ButtonTransform = transform.FindBone("AlternativeButton");
            if (ButtonTransform == null)
                ButtonTransform = null; // just to be safe

            DoorHandle = transform.FindBone("Door01_Dynamic.handle");
            if (DoorHandle == null)
                DoorHandle = null; // just to be safe
        }

        public void Update()
        {
            if (isScripted) return; // if we're scripted, we dont want to be interactable by the player at all

            LeftTrigger = HEVSuit.Instance.leftHEVHand.manager.GetInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType.Trigger) > 0.5f;
            RightTrigger = HEVSuit.Instance.rightHEVHand.manager.GetInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType.Trigger) > 0.5f;
            Vector3 LHP = HEVSuit.Instance.leftHEVHand.handTransform.position;
            Vector3 RHP = HEVSuit.Instance.rightHEVHand.handTransform.position;
            const float triggerDistance = 1.5f;
            // on frame
            if (!WasLeftTrigger && LeftTrigger && !RightTrigger)
            {
                if (LHP.isCloseTo(ButtonTransform != null ? ButtonTransform.position : DoorBounds.ClosestPoint(LHP), triggerDistance))
                {
                    Toggle();
                }
                WasLeftTrigger = true;
            }
            else if (!LeftTrigger)
            {
                WasLeftTrigger = false;
            }
            if (!WasRightTrigger && RightTrigger && !LeftTrigger)
            {
                if (RHP.isCloseTo(ButtonTransform != null ? ButtonTransform.position : DoorBounds.ClosestPoint(RHP), triggerDistance))
                {
                    Toggle();
                }
                WasRightTrigger = true;
            }
            else if (!RightTrigger)
            {
                WasRightTrigger = false;
            }
        }

        public void Open()
        {
            if (isLocked)
            {
                PlaySound(lockedSound);
                OnLockedUse?.Invoke();
                if (DoorHandle != null)
                {
                    if (handleCoroutine != null) StopCoroutine(handleCoroutine);
                    handleCoroutine = StartCoroutine(JiggleHandle());
                }
                return;
            }
            if (state == DoorState.Open || state == DoorState.Opening)
                return;

            PlaySound(unlockedSound);
            if (moveCoroutine != null) StopCoroutine(moveCoroutine);
            moveCoroutine = StartCoroutine(MoveDoor(true));
            if (DoorHandle != null)
            {
                if (handleCoroutine != null) StopCoroutine(handleCoroutine);
                handleCoroutine = StartCoroutine(HandleOpenAnimation(true)); // pass true for opening
            }
            OnOpen?.Invoke();
        }

        private IEnumerator HandleOpenAnimation(bool opening)
        {
            float t = 0f;
            float speed = Mathf.Abs(HandleMinAngle - HandleDefaultAngle) / HandleMoveDuration;
            float current = HandleDefaultAngle;
            // Move toward -30
            while (!Mathf.Approximately(current, HandleMinAngle))
            {
                current = Mathf.MoveTowards(current, HandleMinAngle, speed * Time.deltaTime);
                DoorHandle.localRotation = Quaternion.Euler(0, 0, current);
                yield return null;
            }
        }

        private IEnumerator JiggleHandle()
        {
            float speed = Mathf.Abs(HandleMinAngle - HandleDefaultAngle) / HandleMoveDuration;
            for (int i = 0; i < HandleJiggleCount; i++)
            {
                float current = HandleDefaultAngle;
                while (!Mathf.Approximately(current, HandleMinAngle))
                {
                    current = Mathf.MoveTowards(current, HandleMinAngle, speed * Time.deltaTime);
                    DoorHandle.localRotation = Quaternion.Euler(0, 0, current);
                    yield return null;
                }
                while (!Mathf.Approximately(current, HandleDefaultAngle))
                {
                    current = Mathf.MoveTowards(current, HandleDefaultAngle, speed * Time.deltaTime);
                    DoorHandle.localRotation = Quaternion.Euler(0, 0, current);
                    yield return null;
                }
            }
            DoorHandle.localRotation = Quaternion.Euler(HandleDefaultAngle, 0, 0);
        }
        private IEnumerator ResetHandle()
        {
            float speed = Mathf.Abs(HandleMinAngle - HandleDefaultAngle) / HandleMoveDuration;
            float current = HandleMinAngle;
            while (!Mathf.Approximately(current, HandleDefaultAngle))
            {
                current = Mathf.MoveTowards(current, HandleDefaultAngle, speed * Time.deltaTime);
                DoorHandle.localRotation = Quaternion.Euler(0, 0, current);
                yield return null;
            }
            DoorHandle.localRotation = Quaternion.Euler(HandleDefaultAngle, 0, 0);
        }
        public void Close()
        {
            if (state == DoorState.Closed || state == DoorState.Closing)
                return;

            if (moveCoroutine != null) StopCoroutine(moveCoroutine);
            moveCoroutine = StartCoroutine(MoveDoor(false));
            if (DoorHandle != null)
            {
                if (handleCoroutine != null) StopCoroutine(handleCoroutine);
                handleCoroutine = StartCoroutine(HandleOpenAnimation(false));  // same here, but false since its closed
            }
            OnClose?.Invoke();
        }
        public void Toggle()
        {
            if (state == DoorState.Open || state == DoorState.Opening)
                Close();
            else
                Open();
        }

        public void DestroyDoor(Vector3 velocity, Vector3 globalHitPoint)
        {
            if (!CanDestroy) return;
            if (Gibs != null)
            {
                Gibs.SetActive(true);
                for (int i = 0; i < Gibs.transform.childCount; i++)
                {
                    var gib = Gibs.transform.GetChild(i);
                    if (gib.TryGetComponent<Rigidbody>(out var rb))
                    {
                        rb.velocity = velocity;
                        rb.AddExplosionForce(5f, globalHitPoint, 2f);
                    }
                }
            }
            Destroy(gameObject);
        }

        public void Lock() => isLocked = true;
        public void Unlock() => isLocked = false;

        private IEnumerator MoveDoor(bool opening)
        {
            state = opening ? DoorState.Opening : DoorState.Closing;
            PlaySound(openSound);

            float t = 0f;
            float duration = 1f / openSpeed;
            Vector3 startPos = transform.localPosition;
            Vector3 endPos = opening ? openPosition : closedPosition;
            Quaternion startRot = transform.localRotation;
            Quaternion endRot = opening ? openRotation : closedRotation;

            while (t < 1f)
            {
                t += Time.deltaTime / duration;
                if (doorType == DoorType.Linear)
                    transform.localPosition = Vector3.Lerp(startPos, endPos, t);
                else if (doorType == DoorType.Rotating)
                    transform.localRotation = Quaternion.Slerp(startRot, endRot, t);
                yield return null;
            }

            if (doorType == DoorType.Linear)
                transform.localPosition = endPos;
            else if (doorType == DoorType.Rotating)
                transform.localRotation = endRot;

            state = opening ? DoorState.Open : DoorState.Closed;
            if (opening)
            {
                OnFullyOpen?.Invoke();
                // Reset handle after fully open
                if (DoorHandle != null)
                    StartCoroutine(ResetHandle());
                if (autoClose && waitTime > 0f)
                    yield return new WaitForSeconds(waitTime);
                if (autoClose)
                    Close();
            }
            else
            {
                OnFullyClosed?.Invoke();

                if (DoorHandle != null)
                    StartCoroutine(ResetHandle());
            }
            PlaySound(closeSound);
        }

        private void PlaySound(AudioClip clip)
        {
            if (audioSource != null && clip != null)
            {
                audioSource.PlayOneShot(clip);
            }
        }
    }
}