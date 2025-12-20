using GorillaLocomotion;
using GPhys;
using GPhys.Abstracts;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Navigation;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Abstracts
{
    /// <summary>
    /// Abstract base class for generic NPCs, providing health, ground checking, thinking, and coroutine management.
    /// </summary>
    public abstract class GNPC : MonoBehaviour
    {
        /// <summary>
        /// The maximum health value for this NPC.
        /// </summary>
        public float maxHealth = 100f;

        /// <summary>
        /// The layer mask used for ground detection.
        /// </summary>
        public LayerMask groundLayer = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

        /// <summary>
        /// The distance to check for ground beneath the NPC.
        /// </summary>
        public float groundCheckDistance = 0.1f;

        /// <summary>
        /// The transform used as the origin for ground checking.
        /// </summary>
        public Transform groundCheckPoint;

        // Core properties

        /// <summary>
        /// The current health value of the NPC.
        /// </summary>
        protected float currentHealth;

        /// <summary>
        /// Indicates whether the NPC is currently grounded.
        /// </summary>
        protected bool isGrounded;

        /// <summary>
        /// Indicates whether the NPC is dead.
        /// </summary>
        protected bool isDead = false;

        /// <summary>
        /// Indicates whether the NPC is dangerous (can attack without reason).
        /// </summary>
        protected bool isDangerous = true;

        /// <summary>
        /// Indicates whether the NPC is combined with others (e.g., ManHacks, CityScanners, Striders, etc).
        /// </summary>
        protected bool isCombine = false;

        // Thinking system

        /// <summary>
        /// Reference to the main thinking coroutine.
        /// </summary>
        private Coroutine thinkingCoroutine;

        /// <summary>
        /// The next time the NPC should think.
        /// </summary>
        private float nextThinkTime = 0f;

        /// <summary>
        /// The interval between Think calls.
        /// </summary>
        private float thinkInterval = 0.1f;

        /// <summary>
        /// Queue of scheduled tasks to be executed.
        /// </summary>
        private Queue<System.Action> scheduledTasks = new Queue<System.Action>();

        /// <summary>
        /// Dictionary of named coroutines for management.
        /// </summary>
        private Dictionary<string, Coroutine> namedCoroutines = new Dictionary<string, Coroutine>();

        // Events

        /// <summary>
        /// Event invoked when the NPC dies.
        /// </summary>
        public System.Action<GNPC> OnDeath;

        public System.Action<GameObject> CustomRagdollManag;

        public bool isMachineryOrPowerful = false;

        public GameObject RagdollCounterpart;

        public Mesh[] BakedMeshCache;

        protected NavigationAgent navigationAgent;
        protected bool useNavigation = false;
        protected Vector3 navigationTarget;
        protected bool hasNavigationTarget = false;

        public static bool globalDisableThinking = false;
        public bool disableThinking = false;

        public bool canThink
        {
            get
            {
                if (globalDisableThinking) return false;
                return !disableThinking;
            }
        }

        /// <summary>
        /// Unity Start method. Initializes the NPC and starts the thinking system.
        /// </summary>
        protected virtual void Start()
        {
            InitializeGNPC();
            StartThinking();

            if (!ModdingLockedMeasures.isInModdedLobby)
            {
                // spit, tape, and a prayer to god
                Plugin.Instance.IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, this.gameObject.GetComponent<Collider>());
                this.gameObject.layer = 18;
            }

            if (this.gameObject.TryGetComponent<Rigidbody>(out Rigidbody rb))
            {
                rb.interpolation = RigidbodyInterpolation.None; // now causes issues with physics, so disabling for now
            }

            Plugin.SpawnedGNPCs.Add(gameObject.name);
            Plugin.SpawnedGNPCs_GNPCType.Add(this);

            try
            {
                if (useNavigation)
                {
                    InitializeNavigation();
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("GNPC Start: Failed to initialize Navigation Agent. " + e.Message);
            }

                // if it fails, it doesnt break the whole fucking npc spawn
            try
            {
                Plugin.Instance.OnNetworkEventHappened();
            }
            catch
            {
                Debug.LogWarning("GNPC Start: Failed to notify network event.");
            }
        }
        protected virtual void InitializeNavigation()
        {
            if (useNavigation)
            {
                navigationAgent.Initialize(transform, GetComponent<Rigidbody>());
                navigationAgent.OnDestinationReached += OnNavigationDestinationReached;
                navigationAgent.OnPathNotFound += OnNavigationPathNotFound;
            }
        }

        public void LateUpdate()
        {
            if (isDead) return;

            if (useNavigation)
                UpdateNavigation();
        }

        /// <summary>
        /// Update navigation
        /// </summary>
        protected virtual void UpdateNavigation()
        {
            if (useNavigation && navigationAgent != null)
            {
                navigationAgent.UpdateMovement();
            }
        }

        /// <summary>
        /// Navigate to a specific world position
        /// </summary>
        protected bool NavigateTo(Vector3 target)
        {
            if (!useNavigation)
                return false;

            navigationTarget = target;
            hasNavigationTarget = navigationAgent.SetDestination(target);
            return hasNavigationTarget;
        }

        /// <summary>
        /// Stop current navigation
        /// </summary>
        protected void StopNavigation()
        {
            if (useNavigation && navigationAgent != null)
            {
                navigationAgent.Stop();
                hasNavigationTarget = false;
            }
        }

        /// <summary>
        /// Check if NPC has reached its navigation destination
        /// </summary>
        protected bool HasReachedDestination()
        {
            return !useNavigation || (navigationAgent != null && navigationAgent.HasReachedDestination());
        }

        /// <summary>
        /// Called when navigation destination is reached
        /// </summary>
        protected virtual void OnNavigationDestinationReached()
        {
            hasNavigationTarget = false;
        }

        /// <summary>
        /// Called when no path could be found to destination
        /// </summary>
        protected virtual void OnNavigationPathNotFound()
        {
            hasNavigationTarget = false;
            Debug.LogWarning($"{name}: Could not find path to destination");
        }

        /// <summary>
        /// Get current navigation target
        /// </summary>
        protected Vector3 GetNavigationTarget() => navigationTarget;

        /// <summary>
        /// Check if NPC has a navigation target
        /// </summary>
        protected bool HasNavigationTarget() => hasNavigationTarget;

        /// <summary>
        /// Unity Update method. Handles ground checking and thinking updates.
        /// </summary>
        protected virtual void Update()
        {
            if (isDead) return;

            UpdateGrounded();
            UpdateThinking();
        }

        public virtual void FixedUpdate()
        {
            if (isDead) return;
            // look at target smoothing
            if (currentTargetLookAt != Vector3.zero)
            {
                currentLookAtTime += Time.fixedDeltaTime * currentTargetLookAtSpeed;
                Quaternion targetRotation = Quaternion.LookRotation(currentTargetLookAt);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, currentLookAtTime);
            }
        }

        /// <summary>
        /// Unity OnDestroy method. Cleans up coroutines and stops thinking.
        /// </summary>
        protected virtual void OnDestroy()
        {
            StopThinking();
            CleanupCoroutines();

            Plugin.SpawnedGNPCs.Remove(gameObject.name);
            Plugin.SpawnedGNPCs_GNPCType.Remove(this);
            Plugin.Instance.OnNetworkEventHappened();
        }

        #region Initialization

        /// <summary>
        /// Initializes the NPC's health and ground check point.
        /// </summary>
        protected virtual void InitializeGNPC()
        {
            currentHealth = maxHealth;

            if (groundCheckPoint == null)
                groundCheckPoint = transform;
        }

        #endregion Initialization

        #region Thinking System

        /// <summary>
        /// Starts the main thinking coroutine if not already running.
        /// </summary>
        protected void StartThinking()
        {
            if (thinkingCoroutine == null)
                thinkingCoroutine = StartCoroutine(ThinkingLoop());
        }

        /// <summary>
        /// Stops the main thinking coroutine if running.
        /// </summary>
        protected void StopThinking()
        {
            if (thinkingCoroutine != null)
            {
                StopCoroutine(thinkingCoroutine);
                thinkingCoroutine = null;
            }
        }

        /// <summary>
        /// The main thinking loop coroutine, periodically calls Think and processes scheduled tasks.
        /// </summary>
        /// <returns>IEnumerator for coroutine.</returns>
        private IEnumerator ThinkingLoop()
        {
            while (!isDead)
            {
                if (Time.time >= nextThinkTime)
                {
                    if(canThink)
                        Think();
                    nextThinkTime = Time.time + thinkInterval;
                }

                ProcessScheduledTasks();
                yield return null;
            }
        }

        /// <summary>
        /// Processes scheduled tasks if it's time to think.
        /// </summary>
        private void UpdateThinking()
        {
            if(!canThink) return;
            if (Time.time >= nextThinkTime)
            {
                ProcessScheduledTasks();
            }
        }

        /// <summary>
        /// Executes all scheduled tasks in the queue.
        /// </summary>
        private void ProcessScheduledTasks()
        {
            if(!canThink) return;
            while (scheduledTasks.Count > 0)
            {
                var task = scheduledTasks.Dequeue();
                task?.Invoke();
            }
        }

        /// <summary>
        /// Sets the next time the NPC should think.
        /// </summary>
        /// <param name="delay">Delay in seconds until the next think.</param>
        protected void SetNextThink(float delay)
        {
            if (!canThink) return;
            nextThinkTime = Time.time + delay;
        }

        /// <summary>
        /// Schedules a task to be executed on the next think.
        /// </summary>
        /// <param name="task">The action to schedule.</param>
        protected void ScheduleTask(System.Action task)
        {
            if (!canThink) return;
            scheduledTasks.Enqueue(task);
        }

        public void ScheduleTaskPublic(System.Action task)
        {
            if (!canThink) return;
            scheduledTasks.Enqueue(task);
        }

        /// <summary>
        /// Schedules a task to be executed after a delay.
        /// </summary>
        /// <param name="task">The action to schedule.</param>
        /// <param name="delay">Delay in seconds before execution.</param>
        protected void ScheduleTask(System.Action task, float delay)
        {
            if (!canThink) return;
            StartCoroutine(DelayedTask(task, delay));
        }

        public void ScheduleTaskPublic(System.Action task, float delay)
        {
            if (!canThink) return;
            StartCoroutine(DelayedTask(task, delay));
        }

        /// <summary>
        /// Coroutine to execute a task after a delay.
        /// </summary>
        /// <param name="task">The action to execute.</param>
        /// <param name="delay">Delay in seconds.</param>
        /// <returns>IEnumerator for coroutine.</returns>
        private IEnumerator DelayedTask(System.Action task, float delay)
        {
            if (!canThink) yield return null;
            yield return new WaitForSeconds(delay);
            if (!isDead)
                task?.Invoke();
        }

        /// <summary>
        /// Called periodically by the thinking system. Must be implemented by derived classes.
        /// </summary>
        protected abstract void Think();

        #endregion Thinking System

        #region Named Coroutines

        /// <summary>
        /// Starts a named coroutine, stopping any existing coroutine with the same name.
        /// </summary>
        /// <param name="name">The name of the coroutine.</param>
        /// <param name="routine">The coroutine routine.</param>
        /// <returns>The started Coroutine.</returns>
        protected Coroutine StartNamedCoroutine(string name, IEnumerator routine)
        {
            StopNamedCoroutine(name);
            var coroutine = StartCoroutine(routine);
            namedCoroutines[name] = coroutine;
            return coroutine;
        }

        /// <summary>
        /// Stops a named coroutine if it is running.
        /// </summary>
        /// <param name="name">The name of the coroutine.</param>
        protected void StopNamedCoroutine(string name)
        {
            if (namedCoroutines.TryGetValue(name, out var coroutine) && coroutine != null)
            {
                StopCoroutine(coroutine);
                namedCoroutines.Remove(name);
            }
        }

        /// <summary>
        /// Checks if a named coroutine is currently running.
        /// </summary>
        /// <param name="name">The name of the coroutine.</param>
        /// <returns>True if running, otherwise false.</returns>
        protected bool IsCoroutineRunning(string name)
        {
            return namedCoroutines.ContainsKey(name) && namedCoroutines[name] != null;
        }

        /// <summary>
        /// Stops and clears all named coroutines.
        /// </summary>
        private void CleanupCoroutines()
        {
            foreach (var kvp in namedCoroutines)
            {
                if (kvp.Value != null)
                    StopCoroutine(kvp.Value);
            }
            namedCoroutines.Clear();
        }

        #endregion Named Coroutines

        #region Health System

        /// <summary>
        /// Applies damage to the NPC. Triggers death if health falls below zero.
        /// </summary>
        /// <param name="damage">Amount of damage to apply.</param>
        public virtual void TakeDamage(float damage)
        {
            if (isDead) return;

            if (gameObject.TryGetComponent<NetworkedObject>(out var nobj))
            {
                Debug.Log("[NETW] " + damage + " damage detected for object " + this.name);
                AddonMain.SendNetwEvent("harm", this.name, damage.ToString());
            }

            currentHealth -= damage;
            OnTakeDamage(damage);

            if (currentHealth <= 0)
            {
                Die();
            }
        }

        /// <summary>
        /// Sets the NPC's health to a specific value, clamping it between 0 and maxHealth.
        /// </summary>
        /// <param name="health"></param>
        public virtual void SetHealth(float health)
        {
            if (isDead) return;
            currentHealth = Mathf.Clamp(health, 0, maxHealth);
            if (currentHealth <= 0)
            {
                Die();
            }
        }

        /// <summary>
        /// Heals the NPC by a specified amount, up to maxHealth.
        /// </summary>
        /// <param name="amount">Amount to heal.</param>
        public virtual void Heal(float amount)
        {
            if (isDead) return;

            currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
        }

        /// <summary>
        /// Gets the current health as a percentage of maxHealth.
        /// </summary>
        /// <returns>Health percentage (0 to 1).</returns>
        public float GetHealthPercentage()
        {
            return currentHealth / maxHealth;
        }

        /// <summary>
        /// Called when the NPC takes damage. Can be overridden for custom reactions.
        /// </summary>
        /// <param name="damage">Amount of damage taken.</param>
        protected virtual void OnTakeDamage(float damage)
        {
            // Override in derived classes for damage reactions
        }

        /// <summary>
        /// Handles NPC death, triggers OnDeath event and stops thinking.
        /// </summary>
        protected void Die()
        {
            if (isDead) return;

            isDead = true;
            OnDeath?.Invoke(this);
            StopThinking();

            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gib, transform.position, 2f, 17, true);

            Plugin.SpawnedGNPCs.Remove(gameObject.name);

            if (RagdollCounterpart != null)
            {
                GameObject ragdoll = Instantiate(RagdollCounterpart, transform.position, transform.rotation);

                // find all of the bones and set their position/rotation to match the current npc
                foreach (Transform bone in ragdoll.GetComponentsInChildren<Transform>())
                {
                    Transform correspondingBone = transform.Find(bone.name);
                    if (correspondingBone != null)
                    {
                        bone.localPosition = correspondingBone.localPosition;
                        bone.localRotation = correspondingBone.localRotation;
                    }
                }

                // get all colliders and set their layer to all layers
                foreach (Collider col in ragdoll.GetComponentsInChildren<Collider>())
                {
                    col.includeLayers = ~0;
                }

                Plugin.Instance.createdObjects.Add(ragdoll);
                CustomRagdollManag.Invoke(ragdoll);
            }

            OnDie();
        }

        /// <summary>
        /// Called when the NPC dies. Must be implemented by derived classes.
        /// </summary>
        protected abstract void OnDie();

        #endregion Health System

        #region Utility Methods

        /// <summary>
        /// Updates the grounded state by performing a raycast.
        /// </summary>
        protected void UpdateGrounded()
        {
            isGrounded = Physics.Raycast(groundCheckPoint.position, Vector3.down, groundCheckDistance, groundLayer);
        }

        public Vector3 currentTargetLookAt;
        public float currentTargetLookAtSpeed = 5f;
        public float currentLookAtTime = 0f;

        /// <summary>
        /// Rotates the NPC to look at a target position, with optional turn speed.
        /// </summary>
        /// <param name="targetPosition">The position to look at.</param>
        /// <param name="turnSpeed">The speed of rotation.</param>
        protected void LookAt(Vector3 targetPosition, float turnSpeed = 5f)
        {
            /*Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0;

            if (direction != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }*/
            Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0;
            currentTargetLookAt = direction;
            currentTargetLookAtSpeed = turnSpeed;
            currentLookAtTime = 0f;
        }

        public void ForceChangeState(string newState) => HandleForceChangeState(newState);

        #endregion Utility Methods

        #region Abstract Methods

        /// <summary>
        /// Handles state changes for the NPC. Must be implemented by derived classes.
        /// </summary>
        protected abstract void HandleStateChange();

        /// <summary>
        /// Gets the current state of the NPC as a string.
        /// </summary>
        /// <returns>The current state.</returns>
        public abstract string GetCurrentState();

        public abstract void HandleForceChangeState(string newState);

        #endregion Abstract Methods

        #region Properties

        /// <summary>
        /// Gets whether the NPC is dead.
        /// </summary>
        public bool IsDead => isDead;

        /// <summary>
        /// Gets the current health value.
        /// </summary>
        public float CurrentHealth => currentHealth;

        /// <summary>
        /// Gets whether the NPC is grounded.
        /// </summary>
        public bool IsGrounded => isGrounded;

        /// <summary>
        /// the evil stuff
        /// </summary>
        public bool IsDangerous => isDangerous;

        /// <summary>
        /// combine yeah
        ///
        public bool IsCombine => isCombine;

        public GameObject Ragdoll => RagdollCounterpart;

        public static Transform GlobalGorillaTransform;

        #endregion Properties
    }
}