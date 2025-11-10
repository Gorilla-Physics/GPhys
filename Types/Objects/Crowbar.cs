using GPhys.Abstracts;
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Crowbar : MonoBehaviour
    {
        public float damage = 50f;
        public float swingCooldown = 0.1f;
        public float hitRange = 1.5f;
        public float minSwingVelocity = 3f;
        public LayerMask hitLayers = -1;

        public AudioSource audioSource;
        public AudioClip[] swingSounds;
        public AudioClip[] hitSounds;
        public AudioClip[] hitMetalSounds;

        public ParticleSystem sparkEffect;
        public GameObject impactPrefab;

        private GPhysHoldable devHoldable;
        private Rigidbody rb;
        private bool canSwing = true;
        private float lastSwingTime = 0f;
        private Vector3 lastPosition;
        private Vector3 velocity;
        private bool hasSwung = false;

        private const float VELOCITY_CHECK_THRESHOLD = 0.4f;
        private const float IMPACT_OFFSET = 0.01f;

        public VelocityTracker VelocityTracker { get; private set; }

        private void Start()
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            devHoldable = GetComponent<GPhysHoldable>();
            rb = GetComponent<Rigidbody>();
            VelocityTracker = gameObject.AddComponent<VelocityTracker>();
            lastPosition = transform.position;
        }

        public void Update()
        {
            bool inHand = devHoldable.InHand;
            bool inLeftHand = devHoldable.InLeftHand;

            if (inHand)
            {
                rb.isKinematic = true;

                velocity = VelocityTracker.LinearVelocity;
                lastPosition = transform.position;

                if (velocity.magnitude > minSwingVelocity && canSwing && !hasSwung)
                {
                    PerformSwing(inLeftHand);
                    hasSwung = true;
                }
                else if (velocity.magnitude < VELOCITY_CHECK_THRESHOLD)
                {
                    hasSwung = false;
                }

                if (!canSwing && Time.time - lastSwingTime >= swingCooldown)
                {
                    canSwing = true;
                }
            }
            else
            {
                rb.isKinematic = false;
                hasSwung = false;
            }
        }

        private void PerformSwing(bool leftHand)
        {
            canSwing = false;
            lastSwingTime = Time.time;

            PlayRandomSound(swingSounds);

            Vector3 swingDirection = velocity.normalized;
            Vector3 startPos = transform.position;

            RaycastHit[] hits = Physics.RaycastAll(startPos, swingDirection, hitRange, hitLayers);

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.gameObject == gameObject)
                    continue;

                ProcessHit(hit);
                break;
            }

            if (
                Physics.SphereCast(
                    startPos,
                    0.1f,
                    swingDirection,
                    out RaycastHit sphereHit,
                    hitRange,
                    hitLayers
                )
            )
            {
                if (sphereHit.collider.gameObject != gameObject)
                {
                    ProcessHit(sphereHit);
                }
            }
        }

        private void ProcessHit(RaycastHit hit)
        {
            GameObject hitObject = hit.collider.gameObject;

            if (hitObject.TryGetComponent<GNPC>(out var npc))
            {
                npc.TakeDamage(damage);
                Debug.Log($"Hit NPC {npc.name} for {damage} damage with crowbar");
                PlayRandomSound(hitSounds);
                CreateImpactEffect(hit);
                BloodSystem.SplashBlood(hit.point);
                return;
            }

            if (hitObject.TryGetComponent<HeadcrabAI>(out var headcrab))
            {
                headcrab.TakeDamage(damage);
                Debug.Log($"Hit Headcrab for {damage} damage with crowbar");
                PlayRandomSound(hitSounds);
                CreateImpactEffect(hit);
                return;
            }

            if (hitObject.TryGetComponent<Houndeye>(out var houndeye))
            {
                houndeye.TakeDamage(damage);
                Debug.Log($"Hit Houndeye for {damage} damage with crowbar");
                PlayRandomSound(hitSounds);
                CreateImpactEffect(hit);
                return;
            }

            if (hitObject.TryGetComponent<Barnacle>(out var barnacle))
            {
                barnacle.TakeDamage(damage);
                Debug.Log($"Hit Barnacle for {damage} damage with crowbar");
                PlayRandomSound(hitSounds);
                CreateImpactEffect(hit);
                return;
            }

            if (hitObject.TryGetComponent<ExplosiveObject>(out var explosive))
            {
                explosive.Explode();
                Debug.Log("Hit Explosive Object with crowbar");
                PlayRandomSound(hitMetalSounds);
                CreateSparkEffect(hit);
                return;
            }

            if (IsMetalSurface(hit.collider))
            {
                PlayRandomSound(hitMetalSounds);
                CreateSparkEffect(hit);
            }
            else
            {
                PlayRandomSound(hitSounds);
                CreateImpactEffect(hit);
            }
        }

        private bool IsMetalSurface(Collider collider)
        {
            return collider.GetComponent<GorillaSurfaceOverride>().overrideIndex == 18;
        }

        private void CreateImpactEffect(RaycastHit hit)
        {
            if (impactPrefab != null)
            {
                Vector3 position = hit.point + hit.normal * IMPACT_OFFSET;
                Quaternion rotation = Quaternion.LookRotation(hit.normal);
                GameObject impact = Instantiate(impactPrefab, position, rotation);
                Destroy(impact, 2f);
            }
        }

        private void CreateSparkEffect(RaycastHit hit)
        {
            if (sparkEffect != null)
            {
                sparkEffect.transform.position = hit.point;
                sparkEffect.transform.rotation = Quaternion.LookRotation(hit.normal);
                sparkEffect.Play();
            }
        }

        private void PlayRandomSound(AudioClip[] sounds)
        {
            if (audioSource != null && sounds != null && sounds.Length > 0)
            {
                AudioClip clip = sounds[UnityEngine.Random.Range(0, sounds.Length)];
                audioSource.PlayOneShot(clip);
            }
        }

        public bool CanSwing() => canSwing;

        public float GetSwingCooldown() => swingCooldown;
    }
}