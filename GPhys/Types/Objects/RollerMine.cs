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

using GPhys.Abstracts;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using static Photon.Pun.UtilityScripts.PunTeams;
using Quaternion = UnityEngine.Quaternion;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;

namespace GPhys.Types.Objects
{
    public class RollerMine : GNPC
    {
        public override string NpcClass => "Combine";

        public const float rollermine_max_torque_factor = 5f;

        public const float rollermine_idle_see_dist = 2048 * 0.019f;

        public const float rollermine_normal_see_dist = 2048 * 0.019f;
        public const float rollermine_wakeup_dist = 256 * 0.019f;
        public const float rollermine_see_vehiclesonly_beyond_idle = 300 * 0.019f; // See every other than vehicles upto this distance (i.e. old idle see dist)
        public const float rollermine_see_vehiclesonly_beyond_normal = 800 * 0.019f; // See every other than vehicles upto this distance (i.e. old normal see dist)

        public const float rollermine_return_to_player_dist = 200 * 0.019f;

        public const float rollermine_min_attack_dist = 1 * 0.019f;
        public const float rollermine_max_attack_dist = 4096 * 0.019f;

        public const float rollermine_open_threshold = 256 * 0.019f;
        public const float rollermine_close_threshold = 620 * 0.019f; 

        public const float rollermine_vehicle_open_threshold = 400 * 0.019f;
        public const float rollermine_vehicle_hop_threshold = 300 * 0.019f;

        public const float rollermine_hop_delay = 2f; // minimum time between hops

        public const float rollermine_fear_distance = 300 * 0.019f;

        public float m_flSeeVehiclesOnlyBeyond;
        public float m_flActiveTime;
        public float m_flChargeTime;
        public float m_flGoIdleTime;
        public float m_flShockTime;
        public float m_flForwardSpeed;
        public bool m_bIsOpen;
        public bool m_bHeld;
        public GVehicle m_hVehicleStuckTo;
        public FixedJoint m_pConstraint;
        public float m_flPreventUnstickUntil;
        public float m_flNextHop;
        public bool m_bIsPrimed;
        public rollingsoundstate_t m_rollingSoundState;

        public bool m_bStartBuried;
        public bool m_bBuried;
        public bool m_wakeUp;
        public bool m_bEmbedOnGroundImpact;
        public bool m_bHackedByAlyx;

        public bool m_bPowerDown;
        public bool m_bTurnedOff;
        public float m_flPowerDownTime;
        public float m_flPowerDownDetonateTime;

        public bool m_bUniformSight;

        public Action<Transform> onCollisionNPC;

        public AudioSource rollingSoundSource;
        public AudioSource pingSoundSource;

        public bool m_bPingSound = false;

        public float m_flarpMass = 1.5f;

        public enum rollingsoundstate_t { ROLL_SOUND_NOT_READY = 0, ROLL_SOUND_OFF, ROLL_SOUND_CLOSED, ROLL_SOUND_OPEN };

        public enum State
        {
            NPC_STATE_IDLE,
            NPC_STATE_ALERT,
            NPC_STATE_COMBAT,
            NPC_STATE_DEAD
        }
        public State currentState = State.NPC_STATE_IDLE;

        public Rigidbody rb;
        public GameObject prongsOut;
        public GameObject prongsIn;

        public Transform currentTarget;

        public Transform[] shapPoints;
        public Dictionary<Transform, Beam> shapBeams = new Dictionary<Transform, Beam>();

        public bool m_takedamage = true;

        protected override void Start()
        {
            maxHealth = 1;
            currentHealth = maxHealth;

            rb = GetComponent<Rigidbody>();
            rb.drag = 0.8f;
            rb.mass = 1.5f;
            rb.maxAngularVelocity = 95f;
            rb.angularDamping = 0f;
            rb.linearDamping = 0f;
            rb.angularDrag = 1.5f;

            m_bPowerDown = false;
            m_wakeUp = true;

            m_flActiveTime = 0;
            m_rollingSoundState = rollingsoundstate_t.ROLL_SOUND_CLOSED;

            if (m_bUniformSight)
            {
                m_flSeeVehiclesOnlyBeyond = rollermine_idle_see_dist;
            }
            else
            {
                m_flSeeVehiclesOnlyBeyond = rollermine_see_vehiclesonly_beyond_idle;
            }

            m_flForwardSpeed = 1200 * 0.019f;

            m_pConstraint = null;
            m_hVehicleStuckTo = null;
            m_flPreventUnstickUntil = 0;
            m_flNextHop = 0;

            m_flPowerDownDetonateTime = 0.0f;
            m_bPowerDown = false;
            m_flPowerDownTime = 0.0f;

            prongsOut = transform.FindBone("Rollermine_reference").gameObject;
            prongsIn = transform.FindBone("Rollermine_reference_closed").gameObject;
            shapPoints = prongsOut.GetComponentsInChildren<Transform>();

            for (int i = 0; i < shapPoints.Length; i++)
            {
                shapPoints[i].AddComponent<Billboard>();
            }

            rollingSoundSource = transform.GetChild(0).GetComponent<AudioSource>();
            pingSoundSource = transform.GetChild(1).GetComponent<AudioSource>();

            m_bIsOpen = true;
            Close();

            base.Start();

            if (m_bStartBuried) Bury();
        }


        public const float sk_rollermine_stun_delay = 3f;

        public bool IsEnemy(GNPC npc)
        {
            if (!npc || npc == this || npc.IsDead) return false;
            if (SourceMapCanTarget?.Invoke(npc.transform) is bool hostile) return hostile;
            if (npc is RollerMine other) return other.m_bHackedByAlyx != m_bHackedByAlyx;
            bool combine = npc.IsCombine || npc.NpcClass == "Combine";
            return m_bHackedByAlyx ? combine : !combine;
        }

        bool IsValidTarget(Transform t)
        {
            if (!t || !t.gameObject.activeInHierarchy) return false;
            if (t.TryGetComponent<GNPC>(out var npc)) return IsEnemy(npc);
            return SourceMapCanTarget?.Invoke(t) ?? !m_bHackedByAlyx;
        }

        bool CanSeeAtRange(Transform t)
        {
            float dist = Vector3.Distance(transform.position, t.position);
            if (dist > rollermine_idle_see_dist) return false;
            if (dist <= m_flSeeVehiclesOnlyBeyond) return true;
            return t == GlobalGorillaTransform && GPhysGorTag.isInVehicle;
        }

        public bool IsActive() => Time.time >= m_flActiveTime;
        float GetStunDelay() => m_bHackedByAlyx ? 0.1f : sk_rollermine_stun_delay;

        void WakeNeighbors()
        {
            if (!m_wakeUp || !IsActive()) return;
            m_wakeUp = false;
            int woken = 0;
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType.ToArray())
            {
                if (!(npc is RollerMine mine) || mine == this || mine.currentState != State.NPC_STATE_IDLE || mine.m_bHackedByAlyx != m_bHackedByAlyx) continue;
                bool squadmate = currentSquad != null && mine.currentSquad == currentSquad;
                Vector3 d = mine.transform.position - transform.position;
                bool near = Mathf.Abs(d.x) <= rollermine_wakeup_dist && Mathf.Abs(d.z) <= rollermine_wakeup_dist && Mathf.Abs(d.y) <= 64 * HU;
                if (currentSquad != null ? !squadmate : !near) continue;
                mine.m_wakeUp = false;
                mine.currentTarget = currentTarget;
                if (currentSquad == null && ++woken >= 2) return;
            }
        }


        public void Hack()
        {
            if (m_bHackedByAlyx) return;
            m_bHackedByAlyx = true;
            currentTarget = null;
            currentState = State.NPC_STATE_IDLE;
            UnstickFromVehicle();
            this.EmitSound("rmine_reprogram1");
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.name == "rollerglow") r.material.color = new Color(1f, 0.6f, 0.1f, r.material.color.a);
            Open();
        }

        void ReturnToPlayer()
        {
            var player = GlobalGorillaTransform;
            if (!player || !rb || m_bHeld || !IsActive()) return;
            Vector3 toPlayer = player.position - transform.position;
            toPlayer.y = 0;
            if (toPlayer.magnitude <= rollermine_return_to_player_dist) return;
            float yaw = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
            Vector3 vecRight = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            rb.AddTorque(vecRight * m_flForwardSpeed * 0.75f, ForceMode.Force);
            if (m_bIsOpen) Close();
        }


        bool m_bPoweredOff;

        public void InputTurnOn()
        {
            m_bTurnedOff = false;
            disableThinking = false;
        }

        public void InputTurnOff()
        {
            m_bTurnedOff = true;
            disableThinking = true;
        }

        public void PowerDown()
        {
            if (m_bPowerDown) return;
            m_bPowerDown = true;
            m_flPowerDownTime = Time.time + UnityEngine.Random.Range(0.1f, 0.5f);
            m_flPowerDownDetonateTime = m_flPowerDownTime + UnityEngine.Random.Range(1.5f, 4.0f);
        }

        void PowerDownThink()
        {
            if (!m_bPoweredOff && Time.time >= m_flPowerDownTime)
            {
                m_bPoweredOff = true;
                UnstickFromVehicle();
                Close();
                if (rollingSoundSource) rollingSoundSource.Stop();
                this.EmitSound("rm_rmine_blip3");
            }
            if (Time.time >= m_flPowerDownDetonateTime) Explode();
        }


        const float HU = 0.019f;
        Coroutine unburrowRoutine;

        public void Bury()
        {
            if (!rb) rb = GetComponent<Rigidbody>();
            UnstickFromVehicle();
            Vector3 start = transform.position + Vector3.up * 64 * HU;
            foreach (var hit in Physics.SphereCastAll(start, 16 * HU, Vector3.down, 4096 * HU, groundLayer, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.distance <= 0) continue;
                transform.position = start + Vector3.down * hit.distance - Vector3.up * 16 * HU;
                break;
            }
            if (rb) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.isKinematic = true; }
            m_bBuried = true;
        }

        void BuriedThink()
        {
            if (unburrowRoutine != null) return;
            Look();
            if (currentTarget) unburrowRoutine = StartCoroutine(Unburrow());
        }

        IEnumerator Unburrow()
        {
            var colliders = GetComponentsInChildren<Collider>();
            foreach (var c in colliders) c.enabled = false;
            Open();
            if (Physics.Raycast(transform.position + Vector3.up * HU, Vector3.down, out var tr, 64 * HU, groundLayer, QueryTriggerInteraction.Ignore))
                HL2FXLibrary.Instance.Dust(tr.point + Vector3.up * 24 * HU, Vector3.up, 64f, 128f);

            float giveUp = Time.time + 3f;
            while (Time.time < giveUp)
            {
                transform.position += Vector3.up * 256f * HU * Time.deltaTime;
                bool stuck = false;
                foreach (var c in Physics.OverlapSphere(transform.position, 16 * HU, groundLayer, QueryTriggerInteraction.Ignore))
                    if (!c.transform.IsChildOf(transform)) { stuck = true; break; }
                if (!stuck) break;
                yield return null;
            }

            foreach (var c in colliders) if (c) c.enabled = true;
            if (rb) { rb.isKinematic = false; rb.WakeUp(); }
            m_bBuried = false;
            m_flNextHop = 0;
            Hop(256);
            currentState = State.NPC_STATE_ALERT;
            unburrowRoutine = null;
        }


        float m_flNextJolt;

        GVehicle PlayerVehicleFrom(Collision col)
        {
            if (!GPhysGorTag.isInVehicle || !GPhysGorTag.Vehicle) return null;
            var vehicle = col.collider.GetComponentInParent<GVehicle>();
            return vehicle && vehicle == GPhysGorTag.Vehicle ? vehicle : null;
        }

        void StickToVehicle(GVehicle vehicle)
        {
            var otherBody = vehicle.GetComponent<Rigidbody>();
            if (!otherBody || !rb) return;

            UnstickFromVehicle();
            m_hVehicleStuckTo = vehicle;

            m_pConstraint = gameObject.AddComponent<FixedJoint>();
            m_pConstraint.connectedBody = otherBody;
            m_pConstraint.breakForce = rb.mass * 200 * HU / Time.fixedDeltaTime;
            m_pConstraint.breakTorque = rb.mass * 800 * HU / Time.fixedDeltaTime;

            Vector3 impulse = (vehicle.transform.position - transform.position).normalized;
            impulse.y = -0.75f;
            otherBody.AddForceAtPosition(impulse.normalized * 600 * HU * rb.mass * 10, transform.position, ForceMode.Impulse);
            rb.angularVelocity = Vector3.zero;

            m_flPreventUnstickUntil = Time.time + 1;
            if (CountRollersOn(vehicle) > 1)
            {
                this.EmitSound("rm_rmine_chirp_quest1");
                foreach (var npc in Plugin.SpawnedGNPCs_GNPCType.ToArray())
                    if (npc is RollerMine other && other != this && other.m_hVehicleStuckTo == vehicle)
                        other.StartCoroutine(other.RespondToChirp(UnityEngine.Random.Range(2f, 3f)));
            }
            Open();
            m_flNextJolt = Time.time + UnityEngine.Random.Range(3f, 6f);
        }

        IEnumerator RespondToChirp(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (m_hVehicleStuckTo) this.EmitSound("rm_rmine_chirp_answer1");
        }

        int CountRollersOn(GVehicle vehicle)
        {
            int n = 0;
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
                if (npc is RollerMine mine && mine.m_hVehicleStuckTo == vehicle) n++;
            return n;
        }

        void JoltVehicle()
        {
            var body = m_hVehicleStuckTo ? m_hVehicleStuckTo.GetComponent<Rigidbody>() : null;
            if (!body || !m_pConstraint) { UnstickFromVehicle(); return; }

            m_flPreventUnstickUntil = Time.time + 1;
            Vector3 impulse = (m_hVehicleStuckTo.transform.position - transform.position).normalized;
            impulse.y = UnityEngine.Random.Range(0.5f, 1.0f);
            body.AddForceAtPosition(impulse.normalized * body.mass * UnityEngine.Random.Range(150f, 250f) * HU, transform.position, ForceMode.Impulse);
            this.EmitSound("rm_rmine_shockvehicle" + RandomInt(1, 2));
            if (GTHealth.Instance && GPhysGorTag.isInVehicle && GPhysGorTag.Vehicle == m_hVehicleStuckTo)
                GTHealth.Instance.Damage(10f, GTHealth.DamageType.Shock, "RollerMine");
            m_flNextJolt = Time.time + UnityEngine.Random.Range(3f, 6f);
        }

        void OnJointBreak(float breakForce)
        {
            if (m_flPreventUnstickUntil > Time.time) return;
            m_pConstraint = null;
            UnstickFromVehicle();
            Close();
            m_flActiveTime = Time.time + 1f;
        }

        public void ToggleShapBeams(bool enable)
        {

        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse(newState, out State parsedState))
            {
                currentState = parsedState;
            }
            else
            {
                throw new ArgumentException($"Invalid state: {newState}");
            }
        }

        public void Open()
        {
            if (m_bIsOpen) return;

            this.EmitSound("rm_rmine_blades_out" + RandomInt(1, 3));

            SetTouch((t) => ShockTouch(t));
            ToggleShapBeams(true);
            m_bIsOpen = true;

            m_rollingSoundState = rollingsoundstate_t.ROLL_SOUND_OPEN;

            prongsIn.SetActive(false);
            prongsOut.SetActive(true);

            if (!m_pConstraint)
            {
                if (EnemyInVehicle())
                {
                    Hop(256);
                }
                else if (!currentTarget)       // no hopping while attacking bullseyes
                {
                    Hop(128);
                }
            }
        }

        const float MAX_ROLLING_SPEED = 720 * 0.019f;
        public float RollingSpeed()
        {
            if (rb)
            {
                Vector3 angVel = rb.angularVelocity;
                float rollingSpeed = angVel.magnitude - (90f * 0.019f);
                rollingSpeed = Mathf.Clamp(rollingSpeed, 1f, 1000f * 0.019f);
                rollingSpeed *= (1f / MAX_ROLLING_SPEED);
                return rollingSpeed;
            }
            return 0f;
        }

        public void PreDetonate()
        {
            Hop(300);

            SetTouch(null);
            currentState = State.NPC_STATE_DEAD;
            // SetNextThink(Time.time + 0.5f);
            this.DelayedAction(0.5f, () => Explode());

            this.EmitSound("rm_rmine_predetonate");
        }

        public void Explode()
        {
            m_takedamage = false;

            //FIXME: Hack to make thrown mines more deadly and fun
            float expDamage = m_bIsPrimed ? 100 : 25;

            // hacked mines that get shut down go off with moderate damage
            if (m_bPowerDown == true)
            {
                expDamage = 50;
            }

            ExplosionLibrary.Instance.Explode(new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    PrecacheAsset<AudioClip>("explode3normal"),
                    PrecacheAsset<AudioClip>("explode4normal"),
                    PrecacheAsset<AudioClip>("explode5normal"),
                },
                ParticlePrefab = PrecacheAsset<GameObject>("ExplosionEffect"),
                DamagePlayer = true,
                DamageAmount = expDamage,
                earRing = false,
            }, transform);

            Destroy(gameObject, 0.001f);
        }

        public void Hop(float height)
        {
            if (m_flNextHop > Time.time)
                return;

            if (rb)
            {
                float finalHeight = height * 0.019f;
                rb.AddForce(Vector3.up * finalHeight * m_flarpMass, ForceMode.Impulse);
                rb.AddTorque(UnityEngine.Random.insideUnitSphere * (400f * 0.019f), ForceMode.Impulse);

                m_flNextHop = Time.time + rollermine_hop_delay;
            }
        }

        public bool EnemyInVehicle()
        {
            if (currentTarget != GlobalGorillaTransform) return false; // NPCS cant drive.
            if (GPhysGorTag.isInVehicle) return true;
            return false;
        }

        public void Close()
        {
            if (m_bIsPrimed)
                return;

            if (m_bIsOpen && !IsShocking())
            {
                m_rollingSoundState = rollingsoundstate_t.ROLL_SOUND_CLOSED;

                prongsIn.SetActive(true);
                prongsOut.SetActive(false);

                ToggleShapBeams(false);
                SetTouch(null);

                m_bIsOpen = false;
            }
        }

        public bool IsShocking()
        {
            // return gpGlobals->curtime < m_flShockTime ? true : false;
            return Time.time < m_flShockTime;
        }

        public void SetTouch(Action<Transform> action)
        {
            onCollisionNPC = action;
        }

        #region possession

        const float PossessedBladeTime = .75f;
        float nextPossessedRoll, possessedOpenUntil;

        protected internal override Vector3? PossessedEyePosition => transform.position + Vector3.up * (24 * HU);
        protected internal override float PossessedAttackInterval => .1f;
        protected internal override bool PossessedCanMelee => false;

        protected internal override void OnPossessed()
        {
            currentTarget = null;
            UnstickFromVehicle();
            possessedOpenUntil = 0f;
            if (m_bBuried && unburrowRoutine == null) unburrowRoutine = StartCoroutine(Unburrow());
        }

        protected internal override void OnPossessionEnded()
        {
            currentTarget = null;
            currentState = State.NPC_STATE_IDLE;
            Close();
        }

        // same torque on the same clock as its own think, just pointed where the player wants.
        protected internal override bool DrivePossessedGround(Vector3 input, bool sprint, bool jump)
        {
            if (!rb || currentState == State.NPC_STATE_DEAD) return true;
            if (isInWater())
            {
                Explode();
                return true;
            }
            if (m_bPowerDown)
            {
                PowerDownThink();
                return true;
            }
            if (m_bIsOpen && Time.time > possessedOpenUntil) Close();
            if (m_bBuried || m_bHeld || !IsActive()) return true;
            if (jump) Hop(256);
            if (Time.time < nextPossessedRoll || input.sqrMagnitude < .01f) return true;
            nextPossessedRoll = Time.time + thinkInterval;
            Vector3 along = new Vector3(rb.linearVelocity.z, 0, -rb.linearVelocity.x);
            if (along.sqrMagnitude > .001f) rb.AddTorque(along.normalized * m_flForwardSpeed * -.75f, ForceMode.Force);
            rb.AddTorque(Vector3.Cross(Vector3.up, input) * m_flForwardSpeed * (sprint ? rollermine_max_torque_factor : 3f), ForceMode.Force);
            return true;
        }

        // blades stay out while you hold it. reload is the self destruct.
        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (m_bBuried || currentState == State.NPC_STATE_DEAD) return false;
            if (reload)
            {
                PreDetonate();
                return true;
            }
            if (!IsActive()) return false;
            possessedOpenUntil = Time.time + PossessedBladeTime;
            Open();
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (rb && !m_bBuried && IsActive() && Time.time >= m_flNextHop)
            {
                Hop(256);
                rb.AddForce(Vector3.ProjectOnPlane(aim, Vector3.up).normalized * (200 * HU * rb.mass), ForceMode.Impulse);
            }
            return true;
        }

        void PossessedTouch(Collider other)
        {
            if (!m_bIsOpen || currentState == State.NPC_STATE_DEAD || Time.time < m_flShockTime) return;
            var npc = other.GetComponentInParent<GNPC>();
            var victim = npc ? npc.transform : AGrunt.HitTarget(other);
            if (!victim || victim == transform || victim == GlobalGorillaTransform) return;
            ShockTouch(victim);
        }

        #endregion possession

        public void ShockTouch(Transform target)
        {
            if (Time.time < m_flShockTime) return;
            if (!isBeingMindControlled && m_bHackedByAlyx && (target.root == GlobalGorillaTransform.root || !target.root.TryGetComponent<GNPC>(out _))) return;
            m_flActiveTime = Time.time + GetStunDelay();
            Beam beam = new GameObject("ShockBeam").AddComponent<Beam>();
            bool isPlayer = !isBeingMindControlled && target.root == GlobalGorillaTransform.root;
            float life = isPlayer ? 0.2f : 0.5f;
            float endWidth = isPlayer ? 0.2f : 0.5f;
            float noise = isPlayer ? 0.4f : 0.5f;

            var info = new Beam.BeamInfo_t(
                Beam.BeamInfo_t.BeamType.TE_BEAMTESLA,
                transform,
                isPlayer ? GlobalGorillaTransform : target,                                 // end ent
                transform.position,                     // fallback start
                target.position,                        // fallback end
                PrecacheAsset<Material>("rollermine_shock"),
                life,                                   // LiveForTime
                isPlayer ? 0.2f : 0.5f,                                     // SetWidth
                endWidth,                               // SetEndWidth
                0f,                                     // fade
                noise,                                  // SetNoise -> amplitude
                32f,                                    // speed of the visual jitter
                1f,                                     // damping
                0f, 0f, 0f,                             // pitch/yaw/roll
                1f,                                     // scale
                0f,                                     // rotation
                0f, 0f, 0f,                             // rotationX/Y/Z
                new Color32(255, 255, 255, 255)        // brightness + color white
            );

            beam.Activate(info);

            if (isPlayer)
            {
                GTHealth.Instance.Damage(10f, "RollerMine");
            }
            else if (isBeingMindControlled)
                DamageWhilePossessed(target, target.TryGetComponent<CombineSoldier>(out var soldier) ? soldier.maxHealth / 2f : 10f, GTHealth.DamageType.Shock);
            else if (target.root.TryGetComponent<GNPC>(out GNPC npc))
            {
                npc.TakeDamage(npc is CombineSoldier ? npc.maxHealth / 2f : 10f, "RollerMine");
            }

            this.EmitSound("rm_rmine_explode_shock1", 0.7f, RandomFloat(1f, 1.2f));

            Vector3 impulse = WorldSpaceCenter() - target.position;
            impulse.y = 0;
            VectorNormalize(ref impulse);
            impulse.y = 0.75f;
            VectorNormalize(ref impulse);
            impulse *= (600 * 0.019f);

            m_flShockTime = Time.time + 1f;

            rb.AddForce(-impulse * m_flarpMass * 2f, ForceMode.Impulse);
            if (!isBeingMindControlled) GTHealth.Instance.DoLaunch(impulse * 0.5f);
        }

        public void OnCollisionEnter(Collision col)
        {
            if (!m_bBuried && !m_bHeld && !m_hVehicleStuckTo && Time.time >= m_flActiveTime && EnemyInVehicle() && PlayerVehicleFrom(col) is { } vehicle)
            {
                StickToVehicle(vehicle);
                return;
            }
            if (GlobalGorillaTransform && col.gameObject.transform.root == GlobalGorillaTransform.root)
            {
                onCollisionNPC?.Invoke(col.transform.root);
            }
            if (isBeingMindControlled)
            {
                PossessedTouch(col.collider);
                return;
            }
            if (col.transform.root.gameObject.TryGetComponent<GNPC>(out GNPC g))
            {
                if (IsEnemy(g))
                    onCollisionNPC?.Invoke(col.transform.root);
            }
        }

        public void OnPhysGunPickup()
        {
            rb.angularVelocity = Vector3.zero;

            UnstickFromVehicle();

            m_bHeld = true;
            this.EmitSound("rm_rmine_taunt2", 0.7f, RandomFloat(0.90f, 1.10f));
        }

        public void OnPhysGunDrop(bool thrown)
        {
            m_bHeld = false;
            m_flActiveTime = Time.time + GetStunDelay();

            if (thrown)
            {
                if (m_bIsOpen)
                {
                    SetTouch((t) => ShockTouch(t));
                }
                this.EmitSound("rm_rmine_tossed1");
            }
        }

        public void FixedUpdate()
        {
            Physics.SyncTransforms();
        }

        public void UnstickFromVehicle()
        {
            if (m_pConstraint) Destroy(m_pConstraint);
            m_pConstraint = null;
            m_hVehicleStuckTo = null;
        }

        protected override void HandleStateChange()
        {
        }

        protected override void OnDie()
        {
            PreDetonate();
        }

        public void Update()
        {
            UpdateRollingSound();
            UpdatePingSound();
        }

        public void UpdatePingSound()
        {
            if (!pingSoundSource)
                return;
            float pingSpeed = 0;
            if (m_bIsOpen && !IsShocking() && !m_bHeld)
            {
                if (currentTarget)
                {
                    pingSpeed = Vector3.Distance(transform.position, currentTarget.position);
                    pingSpeed = Mathf.Clamp(pingSpeed, 1, rollermine_open_threshold);
                    pingSpeed *= (1f / rollermine_open_threshold);
                }
            }

            if (pingSpeed > 0)
            {
                pingSpeed = 1 - pingSpeed;
                if (!m_bPingSound)
                {
                    pingSoundSource.clip = PrecacheAsset<AudioClip>("rm_rmine_seek_loop2");
                    pingSoundSource.Play();
                    m_bPingSound = true;
                    this.DelayedAction(pingSoundSource.clip.length, () => m_bPingSound = false);
                }
                pingSoundSource.SoundChangePitch(0.9f + (1.30f - 0.9f) * pingSpeed, 0.1f);
            }
            else
            {
                if (m_bPingSound)
                {
                    pingSoundSource.Stop();
                    m_bPingSound = false;
                }
            }
        }

        public void UpdateRollingSound()
        {
            if (m_rollingSoundState == rollingsoundstate_t.ROLL_SOUND_NOT_READY)
                return;

            if (!rollingSoundSource)
                return;

            rollingsoundstate_t soundState = m_rollingSoundState;
            float rollingSpeed = RollingSpeed();

            AudioClip clip;
            switch (soundState)
            {
                case rollingsoundstate_t.ROLL_SOUND_CLOSED:
                    clip = PrecacheAsset<AudioClip>("rm_rmine_moveslow_loop1");
                    break;
                case rollingsoundstate_t.ROLL_SOUND_OPEN:
                    clip = PrecacheAsset<AudioClip>("rm_rmine_movefast_loop1");
                    break;
                case rollingsoundstate_t.ROLL_SOUND_OFF:
                default:
                    clip = null;
                    return;
            }

            if (rollingSoundSource.isPlaying)
            {
                m_rollingSoundState = soundState;
                rollingSoundSource.clip = clip;
                rollingSoundSource.loop = true;
            }
            else if (!rollingSoundSource.isPlaying)
            {
                rollingSoundSource.clip = clip;
                rollingSoundSource.loop = true;
                rollingSoundSource.Play();
            }

            rollingSoundSource.SoundChangePitch(85 + (150 - 85) * rollingSpeed, 0.1f);
            // lerp rollingSpeed 0.1 time
            rollingSoundSource.volume = Mathf.Lerp(rollingSoundSource.volume, rollingSpeed, 0.1f);
        }

        public bool taunted = false;

        protected override void Think()
        {
            if (!rb || !prongsOut || !prongsIn)
            {
                return;
            }
            if (isInWater())
            {
                Explode();
            }
            if (m_bPowerDown)
            {
                PowerDownThink();
                return;
            }
            if (m_bBuried)
            {
                BuriedThink();
                return;
            }
            if (m_hVehicleStuckTo)
            {
                if (!GPhysGorTag.isInVehicle || GPhysGorTag.Vehicle != m_hVehicleStuckTo) { UnstickFromVehicle(); Close(); }
                else if (Time.time >= m_flNextJolt) JoltVehicle();
                return;
            }
            switch (currentState)
            {
                case State.NPC_STATE_IDLE:
                    if (currentTarget != null)
                    {
                        currentState = State.NPC_STATE_ALERT;
                        m_flSeeVehiclesOnlyBeyond = m_bUniformSight ? rollermine_normal_see_dist : rollermine_see_vehiclesonly_beyond_normal;
                        WakeNeighbors();
                        break;
                    }
                    Look();
                    if (!currentTarget && m_bHackedByAlyx) ReturnToPlayer();
                    break;
                case State.NPC_STATE_ALERT:
                case State.NPC_STATE_COMBAT:
                    if (currentTarget)
                    {
                        if (m_bHeld || m_hVehicleStuckTo) return;
                        if (!IsValidTarget(currentTarget)) { currentTarget = null; break; }
                        if (!IsActive()) return;

                        Vector3 vecTargetPosition = currentTarget.position;

                        Vector3 predictedTargetPos = PredictTargetPosition(currentTarget, 0.5f);
                        Vector3 vecToTarget = predictedTargetPos - transform.position;
                        Vector3 vecToTargetNorm = vecToTarget.normalized;

                        float yaw = Mathf.Atan2(vecToTargetNorm.x, vecToTargetNorm.z) * Mathf.Rad2Deg;
                        Vector3 vecRight = Quaternion.Euler(0, yaw, 0) * Vector3.right;

                        Vector3 velocity = rb.velocity;
                        Vector3 velocityNorm = velocity.sqrMagnitude > 0.001f ? velocity.normalized : Vector3.zero;

                        float flDot = Vector3.Dot(velocityNorm, vecToTargetNorm);

                        float flTorqueFactor = 1f + (Time.time - m_flChargeTime) * 2f;
                        float flMaxTorque = rollermine_max_torque_factor;

                        flTorqueFactor = Mathf.Clamp(flTorqueFactor, 1f, flMaxTorque);

                        Vector3 vecCompensate = new Vector3(velocityNorm.z, 0, -velocityNorm.x);
                        if (vecCompensate.sqrMagnitude > 0.001f)
                            vecCompensate.Normalize();

                        rb.AddTorque(vecCompensate * m_flForwardSpeed * -0.75f, ForceMode.Force);
                        rb.AddTorque(vecRight * m_flForwardSpeed * flTorqueFactor, ForceMode.Force);

                        if (Vector3.Distance(transform.position, vecTargetPosition) <= 400 * 0.019f && !taunted)
                        {
                            this.EmitSound("rm_rmine_taunt1");
                            taunted = true; // only the once
                        }

                        float flOpenThreshold = rollermine_open_threshold;
                        float flCloseThreshold = rollermine_close_threshold;
                        if (EnemyInVehicle())
                        {
                            flOpenThreshold = rollermine_vehicle_open_threshold;
                            flCloseThreshold = rollermine_vehicle_open_threshold + 100 * 0.019f;
                        }

                        if (!m_bIsOpen && (Vector3.Distance(transform.position, currentTarget.position) <= flOpenThreshold))
                        {
                            Open();
                        }
                        else if (m_bIsOpen)
                        {
                            float flDistance = Vector3.Distance(transform.position, currentTarget.position);
                            if (flDistance >= flCloseThreshold)
                            {
                                Close();
                            }
                            else if (EnemyInVehicle() && flDistance < rollermine_vehicle_hop_threshold)
                            {
                                if (rb.velocity.sqrMagnitude > 0.1f)
                                {
                                    Hop(300);
                                }
                            }
                        }
                    }
                    else
                    {
                        currentState = State.NPC_STATE_IDLE;
                        m_flSeeVehiclesOnlyBeyond = m_bUniformSight ? rollermine_idle_see_dist : rollermine_see_vehiclesonly_beyond_idle;
                        m_wakeUp = true;
                        taunted = false;
                    }
                    break;
                case State.NPC_STATE_DEAD:
                    break;
            }
        }
        private Vector3 PredictTargetPosition(Transform target, float predictionTime = 0.5f)
        {
            var targetRb = target.GetComponent<Rigidbody>();
            if (targetRb != null)
            {
                return target.position + targetRb.velocity * predictionTime;
            }
            return target.position;
        }

        public void CalcClosestPointOnLine2D(Vector2 P, Vector2 vLineA, Vector2 vLineB, out Vector2 vClosest, out float outT)
        {
            Vector2 vDir = vLineB - vLineA;
            float lineLengthSquared = vDir.sqrMagnitude;
            if (lineLengthSquared == 0)
            {
                vClosest = vLineA;
                outT = 0;
                return;
            }
            float t = Vector2.Dot(P - vLineA, vDir) / lineLengthSquared;
            t = Mathf.Clamp01(t);
            vClosest = vLineA + t * vDir;
            outT = t;
        }

        public float UTIL_VecToYaw(Vector3 vec)
        {
            if (vec.y == 0 && vec.x == 0)
                return 0;
            float yaw = Mathf.Atan2(vec.y, vec.x);
            yaw = yaw * (180f / Mathf.PI);
            if (yaw < 0)
                yaw += 360;
            return yaw;
        }

        public float lastLookCheck = 0f;
        public float lookDelay = 1f;

        public override Transform Look()
        {
            if (Time.time - lastLookCheck < lookDelay)
                return null;
            lastLookCheck = Time.time;
            // looks for any targets to, yeah.
            // npc check first, closest and lowest health wins, dead get ignored.
            GNPC[] allGNPCs = GNPC.TargetableNPCs.ToArray();
            Transform closest = null;
            float closestDistance = float.MaxValue;
            float lowestHealth = float.MaxValue;
            for (int i = 0; i < allGNPCs.Length; i++)
            {
                GNPC npc = allGNPCs[i];
                if (!IsEnemy(npc) || !CanSeeAtRange(npc.transform))
                    continue;
                if (!CanSee(npc.transform))
                {
                    continue;
                }
                float distance = Vector3.Distance(transform.position, npc.transform.position);
                if (distance < closestDistance || (distance == closestDistance && npc.CurrentHealth < lowestHealth))
                {
                    closestDistance = distance;
                    lowestHealth = npc.CurrentHealth;
                    closest = npc.transform;
                }
            }
            Transform player = GlobalGorillaTransform;
            if (player != null && IsValidTarget(player) && CanSeeAtRange(player) && CanSee(player))
            {
                float distance = Vector3.Distance(transform.position, player.position);
                float health = GTHealth.Instance.currentHealth;
                if (distance < closestDistance || (distance == closestDistance && health < lowestHealth))
                {
                    closestDistance = distance;
                    lowestHealth = health;
                    closest = player;
                }
            }
            // finally, check all players
            for (int i = 0; i < GlobalPlayerManager.Instance.ActiveRigs.Count; i++)
            {
                VRRig rig = GlobalPlayerManager.Instance.ActiveRigs[i];
                if (rig == null || rig.isLocal || m_bHackedByAlyx)
                {
                    continue;
                }

                if (rig.headMesh?.transform == null)
                {
                    continue;
                }

                Transform playerHead = rig.headMesh.transform;
                if (playerHead != null)
                {
                    if (CanSeeAtRange(playerHead) && CanSee(playerHead))
                    {
                        float distance = Vector3.Distance(transform.position, playerHead.position);
                        float health = 100; // assumption
                        if (distance < closestDistance || (distance == closestDistance && health < lowestHealth))
                        {
                            closestDistance = distance;
                            lowestHealth = health;
                            closest = playerHead;
                        }
                    }
                }
            }

            if (closest == null)
                return null;

            currentTarget = closest;
            return closest;
        }

        public bool isInWater()
        {
            GPhysWaterVolume[] waterVols = Plugin.Instance.allWaterVolumes.ToArray();
            for (int i = 0; i < waterVols.Length; i++)
            {
                if (waterVols[i].IsPointInsideXZ(transform.position))
                {
                    return true;
                }
            }
            return false;
        }
        public override bool CanTakeDamageOfType(GTHealth.DamageType type)
        {
            return type == GTHealth.DamageType.Blast && m_takedamage;
        }

        public override bool DeflectProjectiles()
        {
            return true;
        }

        public override float GetBloodAlpha()
        {
            return 0f;
        }
    }
}
