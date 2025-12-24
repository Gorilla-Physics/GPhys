using GPhys.Abstracts;
using GPhys.Abstracts;
using System;
using System.Collections;
using UnityEngine;

namespace GPhys.Types.Objects
{
    [Unused]
    public class FetchToy : MonoBehaviour
    { }

    [Unused]
    public class Fetchbot : GNPC
    {
        public override string NpcClass => "Friendly";
        private enum AIState
        {
            Idle,
            Following,
            SeekingToy,
            CarryingToy,
            ReturningToPlayer,
            Shutdown
        }

        private enum AnimationType
        {
            Idle,
            Walk,
            Run,
            Grab,
            Drop,
            Bark,
            Shutdown
        }

        public float followDistance = 2.5f;
        public float toyDetectRange = 12f;
        public float toyGrabRange = 1.2f;
        public float moveSpeed = 3f;
        public float runSpeed = 6f;
        public float turnSpeed = 8f;
        public Animator animator;
        public AudioSource audioSource;
        public AudioClip[] barkSounds;
        public AudioClip[] grabSounds;
        public AudioClip[] dropSounds;
        public AudioClip[] idleSounds;
        public AudioClip[] shutdownSounds;
        public Transform playerTransform;

        private AIState currentState = AIState.Idle;
        private AIState previousState;
        private AnimationType currentAnimation = AnimationType.Idle;
        private Transform currentToy;
        private bool toyInMouth = false;
        private float decisionTimer = 0f;
        private float barkTimer = 0f;
        private float barkInterval = 6f;
        private float searchToyCooldown = 0f;
        private Vector3 toyCarryOffset = new Vector3(0, 0.5f, 0.7f);

        protected override void Start()
        {
            base.Start();
            animator = GetComponentInChildren<Animator>();
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            if (playerTransform == null)
                FindPlayer();
        }

        private void FindPlayer()
        {
            // should never be called in production or testing, i'm actually smart enough to assign the player transform when it is spawned via #Plugin.cs
            // Whoever made this use a tag and made it a marker, you have been warned!
        }

        protected override void Think()
        {
            if (isDead || currentState == AIState.Shutdown) return;

            decisionTimer += Time.deltaTime;
            barkTimer += Time.deltaTime;
            if (decisionTimer < 0.1f) return;
            decisionTimer = 0f;

            if (playerTransform == null)
                FindPlayer();

            previousState = currentState;

            switch (currentState)
            {
                case AIState.Idle:
                    if (playerTransform != null && Vector3.Distance(transform.position, playerTransform.position) > followDistance + 1f)
                        currentState = AIState.Following;
                    else if (CanSeeToy() && !toyInMouth)
                        currentState = AIState.SeekingToy;
                    break;

                case AIState.Following:
                    if (playerTransform != null)
                    {
                        float dist = Vector3.Distance(transform.position, playerTransform.position);
                        if (dist > followDistance + 0.5f)
                        {
                            MoveTowards(playerTransform.position, moveSpeed);
                            LookAt(playerTransform.position);
                        }
                        else
                        {
                            currentState = AIState.Idle;
                        }
                    }
                    if (CanSeeToy() && !toyInMouth)
                        currentState = AIState.SeekingToy;
                    break;

                case AIState.SeekingToy:
                    if (currentToy == null || !currentToy.gameObject.activeInHierarchy)
                    {
                        currentToy = FindNearestToy();
                        if (currentToy == null)
                        {
                            currentState = AIState.Following;
                            break;
                        }
                    }
                    float toyDist = Vector3.Distance(transform.position, currentToy.position);
                    if (toyDist > toyDetectRange * 1.5f)
                    {
                        currentToy = null;
                        currentState = AIState.Following;
                        break;
                    }
                    if (toyDist > toyGrabRange)
                    {
                        MoveTowards(currentToy.position, runSpeed);
                        LookAt(currentToy.position);
                    }
                    else
                    {
                        StartNamedCoroutine("GrabToy", GrabToyRoutine());
                        currentState = AIState.CarryingToy;
                    }
                    break;

                case AIState.CarryingToy:
                    if (!toyInMouth)
                    {
                        if (currentToy != null)
                        {
                            AttachToyToMouth();
                            toyInMouth = true;
                        }
                    }
                    if (playerTransform != null)
                    {
                        float distToPlayer = Vector3.Distance(transform.position, playerTransform.position);
                        if (distToPlayer > followDistance + 0.5f)
                        {
                            MoveTowards(playerTransform.position, runSpeed);
                            LookAt(playerTransform.position);
                        }
                        else
                        {
                            StartNamedCoroutine("DropToy", DropToyRoutine());
                            currentState = AIState.ReturningToPlayer;
                        }
                    }
                    break;

                case AIState.ReturningToPlayer:
                    if (!toyInMouth)
                    {
                        currentToy = null;
                        currentState = AIState.Idle;
                    }
                    break;
            }

            if (previousState != currentState)
                HandleStateChange();

            if (barkTimer > barkInterval && currentState != AIState.Shutdown)
            {
                PlaySound(barkSounds);
                barkTimer = 0f;
            }
        }

        private void MoveTowards(Vector3 target, float speed)
        {
            Vector3 dir = (target - transform.position);
            dir.y = 0;
            if (dir.sqrMagnitude < 0.01f) return;
            dir.Normalize();
            if (TryGetComponent<Rigidbody>(out var rb))
            {
                rb.velocity = dir * speed + new Vector3(0, rb.velocity.y, 0);
            }
            else
            {
                transform.position += dir * speed * Time.deltaTime;
            }
        }

        private void LookAt(Vector3 target)
        {
            Vector3 dir = (target - transform.position);
            dir.y = 0;
            if (dir.sqrMagnitude < 0.01f) return;
            Quaternion targetRot = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * Time.deltaTime);
        }

        private bool CanSeeToy()
        {
            if (Time.time < searchToyCooldown) return false;
            currentToy = FindNearestToy();
            return currentToy != null;
        }

        private Transform FindNearestToy()
        {
            var toys = GameObject.FindObjectsOfType<FetchToy>();
            float minDist = float.MaxValue;
            Transform nearest = null;
            foreach (var toy in toys)
            {
                var t = toy.transform;
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                var rb = t.GetComponent<Rigidbody>();
                if (rb != null && rb.isKinematic) continue;
                float dist = Vector3.Distance(transform.position, t.position);
                if (dist < toyDetectRange && dist < minDist)
                {
                    minDist = dist;
                    nearest = t;
                }
            }
            return nearest;
        }

        private IEnumerator GrabToyRoutine()
        {
            SetAnimation(AnimationType.Grab);
            PlaySound(grabSounds);
            yield return new WaitForSeconds(0.4f);
            AttachToyToMouth();
            toyInMouth = true;
        }

        private void AttachToyToMouth()
        {
            if (currentToy == null) return;
            currentToy.SetParent(transform);
            currentToy.localPosition = toyCarryOffset;
            currentToy.localRotation = Quaternion.identity;
            if (currentToy.TryGetComponent<Rigidbody>(out var rb))
            {
                rb.isKinematic = true;
            }
        }
        public override void HandleForceChangeState(string newState)
        {
            
        }
        private IEnumerator DropToyRoutine()
        {
            SetAnimation(AnimationType.Drop);
            PlaySound(dropSounds);
            yield return new WaitForSeconds(0.3f);
            DetachToyFromMouth();
            toyInMouth = false;
        }

        private void DetachToyFromMouth()
        {
            if (currentToy == null) return;
            currentToy.SetParent(null);
            if (currentToy.TryGetComponent<Rigidbody>(out var rb))
            {
                rb.isKinematic = false;
                rb.velocity = transform.forward * 2f + Vector3.up * 1f;
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null) return;
            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null) audioSource.PlayOneShot(clip);
        }

        private void SetAnimation(AnimationType type)
        {
            if (currentAnimation == type) return;
            currentAnimation = type;
            if (animator != null)
            {
                animator.CrossFade(type.ToString(), 0.15f);
            }
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case AIState.Idle:
                    SetAnimation(AnimationType.Idle);
                    break;

                case AIState.Following:
                    SetAnimation(AnimationType.Walk);
                    break;

                case AIState.SeekingToy:
                    SetAnimation(AnimationType.Run);
                    break;

                case AIState.CarryingToy:
                    SetAnimation(AnimationType.Grab);
                    break;

                case AIState.ReturningToPlayer:
                    SetAnimation(AnimationType.Run);
                    break;

                case AIState.Shutdown:
                    SetAnimation(AnimationType.Shutdown);
                    PlaySound(shutdownSounds);
                    break;
            }
        }

        protected override void OnDie()
        {
            currentState = AIState.Shutdown;
            toyInMouth = false;
            if (currentToy != null)
            {
                DetachToyFromMouth();
                currentToy = null;
            }
            HandleStateChange();
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }
    }
}