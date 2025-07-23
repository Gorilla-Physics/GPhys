using GorillaLocomotion;
using GPhys.Types.Abstracts;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects.BossNPCs
{
    public class Nihilanth : GNPC
    {
        private enum State
        {
            Idle,
            Startup,
            Hunt,
            Recharge,
            Attack,
            Teleport,
            Dying,
            Dead
        }

        private State currentState = State.Idle;
        private State previousState;

        public float maxZ = 900f;
        public float minZ = -900f;
        public float floatForce = 40f;
        public float irritation = 0f;
        public int level = 1;
        public int teleportStage = 1;
        public int maxSpheres = 20;
        public float rechargeHealthThreshold = 0.5f;
        public float attackRange = 60f;
        public float zapDamage = 80f;
        public float zapCooldown = 2.5f;
        public float teleportCooldown = 8f;
        public float rechargeCooldown = 12f;
        public float deathRiseSpeed = 8f;

        public GameObject energyBallPrefab;
        public Transform[] handAttachments;
        public Transform headAttachment;
        public AudioClip[] attackSounds;
        public AudioClip[] zapSounds;
        public AudioClip[] rechargeSounds;
        public AudioClip[] laughSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] ballSounds;
        public AudioSource audioSource;
        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;

        private Transform playerTransform;
        private float lastZapTime = -100f;
        private float lastTeleportTime = -100f;
        private float lastRechargeTime = -100f;
        private float lastPainSoundTime = -100f;
        private float nextStateChangeTime = 0f;
        private float nextAttackTime = 0f;
        private float nextRechargeCheck = 0f;
        private float deathStartTime = 0f;
        private bool isDying = false;
        private Vector3 desiredPosition;
        private Vector3 desiredDirection;
        private Vector3 targetPosition;
        private Vector3 velocity;
        private Vector3 avelocity;
        private List<GameObject> activeSpheres = new List<GameObject>();
        private int activeSphereCount = 0;

        protected override void Start()
        {
            maxHealth = 12000f;
            base.Start();

            rb = GetComponent<Rigidbody>();
            bodyCollider = this.GetComponent<Collider>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            animator = GetComponentInChildren<Animator>();

            if (GorillaTagger.Instance != null)
                playerTransform = GorillaTagger.Instance.transform;

            desiredDirection = Vector3.right;
            desiredPosition = transform.position + Vector3.up * 60f;
            currentState = State.Startup;
            nextStateChangeTime = Time.time + 0.1f;

            handAttachments = findBones(new string[] { "Hand_L", "Hand_R" });
            headAttachment = findBone("Head_1");

            if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 200f, groundLayer))
            {
                minZ = hit.point.y + 40f;
            }
            else
            {
                minZ = transform.position.y - 100f;
            }

            if (Physics.Raycast(transform.position, Vector3.up, out hit, 300f, groundLayer))
            {
                maxZ = hit.point.y - 40f;
            }
            else
            {
                maxZ = transform.position.y + 200f;
            }
        }

        protected override void Think()
        {
            if (isDead) return;

            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
        }
        Transform findBone(string name)
        {
            var stack = new Stack<Transform>();
            stack.Push(transform);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name == name)
                    return current;

                for (int i = 0; i < current.childCount; i++)
                {
                    stack.Push(current.GetChild(i));
                }
            }
            return null;
        }
        Transform[] findBones(string[] names)
        {
            List<Transform> foundBones = new List<Transform>();
            foreach (var name in names)
            {
                var bone = findBone(name);
                if (bone != null)
                    foundBones.Add(bone);
            }
            if (foundBones.Count > 0)
                return foundBones.ToArray();
            else
                return null;
        }
        private void UpdateTargetDetection()
        {
            if (playerTransform == null && GorillaTagger.Instance != null)
                playerTransform = GorillaTagger.Instance.transform;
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
                    else if (playerTransform != null && Vector3.Distance(transform.position, playerTransform.position) < attackRange)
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
                case State.Dead:
                    break;
            }
        }

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.Startup:
                    FloatSequence();
                    break;
                case State.Hunt:
                    HuntBehavior();
                    break;
                case State.Recharge:
                    RechargeBehavior();
                    break;
                case State.Attack:
                    AttackBehavior();
                    break;
                case State.Teleport:
                    TeleportBehavior();
                    break;
                case State.Dying:
                    DyingBehavior();
                    break;
            }
        }

        private void FloatSequence()
        {
            rb.velocity = Vector3.zero;
        }

        private void HuntBehavior()
        {
            if (playerTransform == null) return;
            Vector3 toPlayer = playerTransform.position - transform.position;
            desiredDirection = toPlayer.normalized;
            desiredPosition = new Vector3(playerTransform.position.x, Mathf.Clamp(playerTransform.position.y + 60f, minZ, maxZ), playerTransform.position.z);
            MoveTowards(desiredPosition, floatForce);
            LookAt(playerTransform.position, 1.5f);
        }

        private void RechargeBehavior()
        {
            Heal(maxHealth * 0.01f * Time.deltaTime);
            rb.velocity = Vector3.zero;
        }

        private void AttackBehavior()
        {
            if (playerTransform == null) return;
            if (Time.time - lastZapTime > zapCooldown)
            {
                lastZapTime = Time.time;
                ShootZapAt(playerTransform.position);
            }
        }

        private void TeleportBehavior()
        {
            rb.velocity = Vector3.zero;
        }

        private void DyingBehavior()
        {
            rb.velocity = Vector3.up * deathRiseSpeed;
            if (Time.time - deathStartTime > 5f)
            {
                ChangeState(State.Dead);
                Destroy(gameObject, 2f);
            }
        }

        private void MoveTowards(Vector3 target, float force)
        {
            Vector3 dir = (target - transform.position);
            float dist = dir.magnitude;
            if (dist < 1f)
            {
                rb.velocity = Vector3.zero;
                return;
            }
            dir.Normalize();
            rb.velocity = dir * Mathf.Min(force, dist * 0.5f);
        }

        private void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
            {
                animator.CrossFade(animName, 0.2f);
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null) return;
            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null) audioSource.PlayOneShot(clip);
        }

        private void ShootZapAt(Vector3 target)
        {
            if (energyBallPrefab == null || handAttachments == null || handAttachments.Length == 0 || bodyCollider == null)
                return;
            foreach (var hand in handAttachments)
            {
                if (hand == null) continue;
                GameObject zap = Instantiate(energyBallPrefab, hand.position, Quaternion.identity);
                var zapCollider = zap.GetComponent<Collider>();
                if (zapCollider != null && bodyCollider != null)
                    Physics.IgnoreCollision(zapCollider, bodyCollider);
                var rbZap = zap.GetComponent<Rigidbody>();
                var energyBall = zap.AddComponent<EnergyBall>();
                if (energyBall != null)
                {
                    energyBall.damage = zapDamage;
                    energyBall.transform.LookAt(target);
                }
                PlaySound(zapSounds);
            }
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void OnDie()
        {
            currentState = State.Dying;
            isDead = true;
            PlayAnim("nihilanth_death");
            PlaySound(deathSounds);
            if (rb != null) rb.isKinematic = true;
            if (bodyCollider != null) bodyCollider.enabled = false;
            Destroy(gameObject, 8f);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (Time.time - lastPainSoundTime > 2f)
            {
                lastPainSoundTime = Time.time;
                if (currentHealth > maxHealth * 0.5f)
                    PlaySound(laughSounds);
                else
                    PlaySound(painSounds);
            }
            irritation += damage * 0.001f;
            if (currentHealth <= maxHealth * 0.2f && currentState != State.Dying)
            {
                ChangeState(State.Dying);
            }
        }

        public class EnergyBall : MonoBehaviour
        {
            public float speed = 60f;
            public float lifeTime = 12f;
            public float damage = 50f;

            public GameObject impactVFX;
            public AudioClip humSound;
            public AudioClip impactSound;

            private AudioSource audioSource;
            private Rigidbody rb;

            void Start()
            {
                rb = GetComponent<Rigidbody>();

                if (humSound != null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                    audioSource.clip = humSound;
                    audioSource.loop = true;
                    audioSource.spatialBlend = 1;
                    audioSource.Play();
                }

                Destroy(gameObject, lifeTime);
            }

            void Update()
            {
                if (rb != null)
                {
                    rb.velocity = transform.forward * speed;
                }
            }

            void OnCollisionEnter(Collision collision)
            {
                if (impactVFX)
                    Instantiate(impactVFX, transform.position, Quaternion.identity);

                if (impactSound)
                    AudioSource.PlayClipAtPoint(impactSound, transform.position);

                var health = collision.collider.transform.root == GTPlayer.Instance.transform.root;
                if (health)
                {
                    GTHealth.Instance.Damage(damage);
                }

                Destroy(gameObject);
            }
        }
    }
}
