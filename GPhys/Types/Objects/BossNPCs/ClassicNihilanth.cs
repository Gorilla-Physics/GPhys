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

using GorillaLocomotion;
using GPhys.Abstracts;

using GPhys.Abstracts;

using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.BossNPCs
{
    public class ClassicNihilanth : GNPC
    {
        private static AudioClip[] _NihilanthattackSoundsClips;
        internal static AudioClip[] NihilanthattackSounds => _NihilanthattackSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("nihilanth_attack01"),
            GSounds.Get("nihilanth_attack02"),
            GSounds.Get("nihilanth_attack03"),
        };
        private static AudioClip[] _NihilanthballSoundsClips;
        internal static AudioClip[] NihilanthballSounds => _NihilanthballSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("pportal_throw_attack01"),
        };
        private static AudioClip[] _NihilanthdeathSoundsClips;
        internal static AudioClip[] NihilanthdeathSounds => _NihilanthdeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("nihilanth_death01"),
        };
        private static AudioClip[] _NihilanthlaughSoundsClips;
        internal static AudioClip[] NihilanthlaughSounds => _NihilanthlaughSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("nihilanth_chuckle01"),
            GSounds.Get("nihilanth_chuckle02"),
            GSounds.Get("nihilanth_chuckle03"),
            GSounds.Get("nihilanth_chuckle04"),
        };
        private static AudioClip[] _NihilanthpainSoundsClips;
        internal static AudioClip[] NihilanthpainSounds => _NihilanthpainSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("nihilanth_pain01"),
        };
        private static AudioClip[] _NihilanthrechargeSoundsClips;
        internal static AudioClip[] NihilanthrechargeSounds => _NihilanthrechargeSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("breath1"),
        };
        private static AudioClip[] _NihilanthzapSoundsClips;
        internal static AudioClip[] NihilanthzapSounds => _NihilanthzapSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("pportal_hangloop"),
        };

        public override string NpcClass => "Extremely-Hostile";

        private enum State
        { Idle, Startup, Hunt, Recharge, Attack, Teleport, Dying, Dead }

        private State currentState = State.Idle;
        private State previousState;

        public float maxZ = 900f, minZ = -900f;
        public float floatForce = 40f;
        public float irritation = 0f;
        public int level = 1, teleportStage = 1, maxSpheres = 20;
        public float rechargeHealthThreshold = 0.5f;
        public float attackRange = 60f;
        public float zapDamage = 30f, zapCooldown = 2.5f, teleportCooldown = 8f, rechargeCooldown = 12f, deathRiseSpeed = 8f;

        public GameObject energyBallPrefab;
        public Transform[] handAttachments;
        public Transform headAttachment;
        public AudioClip[] attackSounds, zapSounds, rechargeSounds, laughSounds, painSounds, deathSounds, ballSounds;
        public AudioSource audioSource;
        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;

        private Transform playerTransform;
        private float lastZapTime = -100f, lastTeleportTime = -100f, lastRechargeTime = -100f;
        private float lastPainSoundTime = -100f, nextStateChangeTime = 0f, nextAttackTime = 0f, nextRechargeCheck = 0f;
        private float deathStartTime = 0f;
        private bool isDying = false;

        private Vector3 desiredPosition, desiredDirection;
        private readonly List<GameObject> activeSpheres = new List<GameObject>();
        private int activeSphereCount = 0;

        private static readonly float minDist = 1f;

        protected override void Start()
        {
            maxHealth = 800f;
            base.Start();

            rb = TryGetComponent(out Rigidbody rigid) ? rigid : gameObject.AddComponent<Rigidbody>();
            bodyCollider = TryGetComponent(out Collider col) ? col : gameObject.AddComponent<BoxCollider>();
            audioSource = TryGetComponent(out AudioSource aud) ? aud : gameObject.AddComponent<AudioSource>();
            animator = GetComponentInChildren<Animator>();

            if (bodyCollider != null)
            {
                bodyCollider.enabled = false;
            }

            playerTransform = GorillaTagger.Instance ? GorillaTagger.Instance.transform : null;

            desiredDirection = Vector3.right;
            desiredPosition = transform.position + Vector3.up * 60f;

            currentState = State.Startup;
            nextStateChangeTime = Time.time + 0.1f;

            handAttachments = FindBones(new[] { "Hand_L", "Hand_R" });
            headAttachment = FindBone("Head_1");

            if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit downHit, 200f, groundLayer))
                minZ = downHit.point.y + 40f;
            else
                minZ = transform.position.y - 100f;

            if (Physics.Raycast(transform.position, Vector3.up, out RaycastHit upHit, 300f, groundLayer))
                maxZ = upHit.point.y - 40f;
            else
                maxZ = transform.position.y + 200f;
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        protected override void Think()
        {
            if (isDead) return;

            if (playerTransform == null && GorillaTagger.Instance != null)
                playerTransform = GorillaTagger.Instance.transform;

            UpdateState();
            HandleCurrentState();
        }

        private Transform FindBone(string name)
        {
            var stack = new Stack<Transform>();
            stack.Push(transform);
            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name == name) return current;
                for (int i = 0, c = current.childCount; i < c; i++)
                    stack.Push(current.GetChild(i));
            }
            return null;
        }

        private Transform[] FindBones(string[] names)
        {
            List<Transform> found = new List<Transform>();
            foreach (var name in names)
            {
                var bone = FindBone(name);
                if (bone != null)
                    found.Add(bone);
            }
            return found.Count > 0 ? found.ToArray() : null;
        }

        private void UpdateState()
        {
            previousState = currentState;

            switch (currentState)
            {
                case State.Startup:
                    if (Time.time > nextStateChangeTime)
                        ChangeState(State.Hunt);
                    break;

                case State.Hunt:
                    if (currentHealth < maxHealth * rechargeHealthThreshold && Time.time > nextRechargeCheck)
                    {
                        nextRechargeCheck = Time.time + rechargeCooldown;
                        ChangeState(State.Recharge);
                    }
                    else if (playerTransform && Vector3.SqrMagnitude(transform.position - playerTransform.position) < attackRange * attackRange)
                    {
                        if (Time.time > nextAttackTime)
                            ChangeState(State.Attack);
                    }
                    break;

                case State.Recharge:
                    if (currentHealth >= maxHealth * rechargeHealthThreshold)
                        ChangeState(State.Hunt);
                    break;

                case State.Attack:
                    if (Time.time > nextAttackTime)
                        ChangeState(State.Hunt);
                    break;

                case State.Teleport:
                    if (Time.time > lastTeleportTime + teleportCooldown)
                        ChangeState(State.Hunt);
                    break;

                case State.Dying:
                    if (!isDying)
                    {
                        isDying = true;
                        deathStartTime = Time.time;
                    }
                    break;
            }
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState) return;
            previousState = currentState;
            currentState = newState;
            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Startup:
                    PlayAnim("nihilanth_idle");
                    nextStateChangeTime = Time.time + 1.5f;
                    break;

                case State.Hunt:
                    PlayAnim("nihilanth_float");
                    break;

                case State.Recharge:
                    PlayAnim("nihilanth_recharge");
                    PlaySound(rechargeSounds);
                    nextRechargeCheck = Time.time + rechargeCooldown;
                    break;

                case State.Attack:
                    PlayAnim("nihilanth_attack");
                    PlaySound(attackSounds);
                    nextAttackTime = Time.time + zapCooldown;
                    break;

                case State.Teleport:
                    PlayAnim("nihilanth_teleport");
                    PlaySound(ballSounds);
                    lastTeleportTime = Time.time;
                    break;

                case State.Dying:
                    PlayAnim("nihilanth_death");
                    PlaySound(deathSounds);
                    break;
            }
        }

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.Startup:
                    rb.velocity = Vector3.zero;
                    break;

                case State.Hunt:
                    if (playerTransform)
                    {
                        Vector3 toPlayer = playerTransform.position - transform.position;
                        desiredDirection = toPlayer.normalized;
                        desiredPosition = new Vector3(playerTransform.position.x, Mathf.Clamp(playerTransform.position.y + 60f, minZ, maxZ), playerTransform.position.z);
                        MoveTowards(desiredPosition, floatForce);
                        LookAt(playerTransform.position, 1.5f);
                    }
                    break;

                case State.Recharge:
                    Heal(maxHealth * 0.01f * Time.deltaTime);
                    rb.velocity = Vector3.zero;
                    break;

                case State.Attack:
                    if (playerTransform && Time.time - lastZapTime > zapCooldown)
                    {
                        lastZapTime = Time.time;
                        ShootZapAt(playerTransform.position);
                    }
                    break;

                case State.Teleport:
                    rb.velocity = Vector3.zero;
                    break;

                case State.Dying:
                    rb.velocity = Vector3.up * deathRiseSpeed;
                    if (Time.time - deathStartTime > 5f)
                    {
                        ChangeState(State.Dead);
                        Destroy(gameObject, 2f);
                    }
                    break;
            }
        }

        private void MoveTowards(Vector3 target, float force)
        {
            Vector3 dir = target - transform.position;
            float dist = dir.magnitude;
            if (dist < minDist)
            {
                rb.velocity = Vector3.zero;
                return;
            }
            rb.velocity = dir.normalized * Mathf.Min(force, dist * 0.5f);
        }

        private void PlayAnim(string animName)
        {
            if (animator && !string.IsNullOrEmpty(animName))
                animator.CrossFade(animName, 0.2f);
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || !audioSource) return;
            var clip = clips[Random.Range(0, clips.Length)];
            if (clip) audioSource.PlayOneShot(clip);
        }

        protected internal override float PossessedAttackInterval => .1f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || isDying || Time.time < lastZapTime + zapCooldown) return false;
            lastZapTime = Time.time;
            ShootZapAt(PossessionAimPoint(aim, 100f));
            return true;
        }

        protected internal override void OnPossessionEnded()
        {
            if (currentState != State.Dying) ChangeState(State.Hunt);
        }

        private void ShootZapAt(Vector3 target)
        {
            if (energyBallPrefab == null || handAttachments == null || bodyCollider == null)
                return;

            for (int i = 0; i < handAttachments.Length; i++)
            {
                var hand = handAttachments[i];
                if (!hand) continue;

                GameObject zap = Instantiate(energyBallPrefab, hand.position, Quaternion.identity);
                var zapCol = zap.GetComponent<Collider>();
                if (zapCol)
                    Physics.IgnoreCollision(zapCol, bodyCollider);

                var zapRb = zap.GetComponent<Rigidbody>();
                var energyBall = zap.AddComponent<EnergyBall>();
                if (energyBall)
                {
                    energyBall.damage = zapDamage;
                    energyBall.owner = this;
                    energyBall.transform.LookAt(target);
                }

                PlaySound(zapSounds);
            }
        }

        public override string GetCurrentState() => currentState.ToString();

        protected override void OnDie()
        {
            currentState = State.Dying;
            isDead = true;
            PlayAnim("nihilanth_death");
            PlaySound(deathSounds);
            rb.isKinematic = true;
            bodyCollider.enabled = false;
            Destroy(gameObject, 8f);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (Time.time - lastPainSoundTime > 2f)
            {
                lastPainSoundTime = Time.time;
                PlaySound(currentHealth > maxHealth * 0.5f ? laughSounds : painSounds);
            }

            irritation += damage * 0.001f;

            if (currentHealth <= maxHealth * 0.2f && currentState != State.Dying)
                ChangeState(State.Dying);
        }

        public class EnergyBall : MonoBehaviour
        {
            public float speed = 60f, lifeTime = 12f, damage = 50f;
            public GameObject impactVFX;
            public ClassicNihilanth owner;
            public AudioClip humSound, impactSound;

            private AudioSource audioSource;
            private Rigidbody rb;

            private void Start()
            {
                rb = GetComponent<Rigidbody>();
                if (humSound)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                    audioSource.clip = humSound;
                    audioSource.loop = true;
                    audioSource.spatialBlend = 1;
                    audioSource.Play();
                }

                Destroy(gameObject, lifeTime);
            }

            private void Update()
            {
                if (rb)
                    rb.velocity = transform.forward * speed;
            }

            private void OnCollisionEnter(Collision collision)
            {
                if (impactVFX)
                    Instantiate(impactVFX, transform.position, Quaternion.identity);
                if (impactSound)
                    AudioSource.PlayClipAtPoint(impactSound, transform.position);

                if (owner && owner.isBeingMindControlled)
                {
                    var npc = collision.collider.GetComponentInParent<GNPC>();
                    owner.DamageWhilePossessed(npc ? npc.transform : AGrunt.HitTarget(collision.collider), damage, GTHealth.DamageType.Shock);
                }
                else if (collision.collider.transform.root == GTPlayer.Instance.transform.root)
                    GTHealth.Instance.Damage(damage, GTHealth.DamageType.Shock, "Nihilanth");

                Destroy(gameObject);
            }
        }
    }
}
