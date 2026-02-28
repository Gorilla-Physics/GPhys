using GPhys.Types.Objects.RaceX.StandFamily;
using GPhys.Types.Objects;
using GPhys.Types;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Abstracts
{
    public abstract class GWeapon : MonoBehaviour
    {
        public Transform shootPoint;
        public ParticleSystem shootEffect;
        public float maxRange = 100f;
        public float damage = 25f;
        public float fireCooldown = 0.1f;
        public int maxAmmo = 30;
        public float reloadTime = 1.2f;

        public AudioSource audioSource;
        public AudioClip[] shootSounds;
        public AudioClip[] reloadSounds;
        public AudioClip[] emptyClickSounds;

        public GameObject bulletHolePrefab;
        public float bulletHoleLifetime = 10f;
        public GameObject bulletHoleBloodPrefab;

        public LineRenderer[] debugLines;
        public bool enableDebugLines = false;

        protected int currentAmmo;
        protected bool canShoot = true;
        protected bool isReloading = false;
        protected float lastShotTime = 0f;
        protected bool hasPlayedTriggerSound = false;

        protected GPhysHoldable devHoldable;
        protected Rigidbody rb;

        protected LineRenderer[] debugRenderes;

        public abstract int GetCurrentAmmo();
        public abstract int GetMaxAmmo();
        public abstract bool IsReloading();
        public abstract void Shoot(bool leftHand);
        public abstract void StartReload();
        public abstract void DoRecoil(Transform hand);

        public virtual void ProcessHit(RaycastHit hit)
        {
            GameObject hitObject = hit.collider.gameObject;
            if (hitObject.TryGetComponent<Rigidbody>(out var rb))
            {
                if (hitObject.transform.root.TryGetComponent<Ragdoll>(out var rag))
                {
                    Vector3 forceDirection = hit.point - shootPoint.position;
                    rb.AddForceAtPosition(forceDirection.normalized * damage * 0.4f, hit.point, ForceMode.Impulse);
                }
            }

            hit.PlayImpactSound(ImpactSoundManager.ImpactType.ImpactBullet);

            if (hitObject.TryGetComponent<Zombie>(out var zombie))
            {
                Transform crab = zombie.FindBone("ValveBiped.HC_Head_Bone");
                bool isHeadshot = Vector3.Distance(crab.position, hit.point) < 0.2f;

                if (isHeadshot)
                {
                    zombie.wasHeadshotted = true;
                    zombie.TakeDamage(float.MaxValue);
                    return;
                }
            }

            if (hitObject.TryGetComponent<GNPC>(out var npc))
            {
                npc.TakeDamage(damage);
                Debug.Log($"Hit NPC {npc.name} for {damage} damage");
                CreateBulletHole(hit, true);
                BloodSystem.SplashBlood(hit.point);
                return;
            }

            if (hitObject.TryGetComponent<ExplosiveObject>(out var explosive))
            {
                explosive.TryExplode();
                Debug.Log("Hit Explosive Object");
                return;
            }

            Collider[] nearby = Physics.OverlapSphere(hit.point, 8f);
            for (int i = 0; i < nearby.Length; i++)
            {
                if (!nearby[i].TryGetComponent<GNPC>(out var npc2)) continue;
                if (npc2.GetType() == typeof(Geneworm)) continue;

                Debug.Log($"Performing mesh hit test on NPC {npc2.name}");

                SkinnedMeshRenderer[] meshes = npc2.GetComponentsInChildren<SkinnedMeshRenderer>();

                for (int m = 0; m < meshes.Length; m++)
                {
                    Bounds worldBounds = meshes[m].bounds;
                    if (enableDebugLines)
                    {
                        if (debugRenderes == null || debugRenderes.Length == 0)
                        {
                            GameObject lineObj = new GameObject("DebugLineRenderer");
                            var lineRenderer = lineObj.AddComponent<LineRenderer>();
                            lineRenderer.loop = true;
                            lineRenderer.widthMultiplier = 0.02f;
                            lineRenderer.material = new Material(Shader.Find("GUI/Text Shader"));
                            debugRenderes = new LineRenderer[] { lineRenderer };
                        }

                        if (debugRenderes != null && debugRenderes.Length > 0)
                        {
                            var lineRenderer = debugRenderes[0];

                            Vector3 min = worldBounds.min;
                            Vector3 max = worldBounds.max;

                            Vector3[] corners = new Vector3[8]
                            {
                                    new Vector3(min.x, min.y, min.z),
                                    new Vector3(max.x, min.y, min.z),
                                    new Vector3(max.x, max.y, min.z),
                                    new Vector3(min.x, max.y, min.z),
                                    new Vector3(min.x, min.y, max.z),
                                    new Vector3(max.x, min.y, max.z),
                                    new Vector3(max.x, max.y, max.z),
                                    new Vector3(min.x, max.y, max.z)
                            };

                            Vector3[] linePositions = new Vector3[]
                            {
                                    corners[0], corners[1],
                                    corners[1], corners[2],
                                    corners[2], corners[3],
                                    corners[3], corners[0],

                                    corners[4], corners[5],
                                    corners[5], corners[6],
                                    corners[6], corners[7],
                                    corners[7], corners[4],

                                    corners[0], corners[4],
                                    corners[1], corners[5],
                                    corners[2], corners[6],
                                    corners[3], corners[7]
                            };

                            lineRenderer.positionCount = linePositions.Length;
                            lineRenderer.SetPositions(linePositions);
                            lineRenderer.startColor = Color.red;
                            lineRenderer.endColor = Color.red;
                            lineRenderer.enabled = true;

                            Invoke(nameof(DisableDebugLine), 2f);
                        }
                    }
                    bool hitConfirmed = false;
                    Ray ray = new Ray(shootPoint.position, shootPoint.forward);

                    if (worldBounds.IntersectRay(ray, out float distanceToBounds))
                    {
                        if (distanceToBounds <= hit.distance)
                        {
                            hitConfirmed = true;
                            Debug.Log($"Confirmed hit on NPC {npc2.name} via raycast-world bounds intersection");
                            npc2.TakeDamage(damage);
                            CreateBulletHole(hit, true);
                            Vector3 intersectPoint = ray.GetPoint(distanceToBounds);
                            BloodSystem.SplashBlood(intersectPoint);
                        }
                    }

                    if (!hitConfirmed)
                    {
                        Debug.Log($"Hit on NPC {npc2.name} ignored, raycast outside world bounds");
                    }
                }
            }

            if (hitObject.TryGetComponent<Geneworm.GenewormEye>(out Geneworm.GenewormEye eye))
            {
                eye.TakeDamage(damage);
                Debug.Log($"Hit Geneworm Eye for {damage} damage");
                CreateBulletHole(hit, true);
                return;
            }
            if (hitObject.TryGetComponent<Geneworm.GenewormOrb>(out Geneworm.GenewormOrb orbit))
            {
                orbit.TakeDamage(damage);
                Debug.Log($"Hit Geneworm Orbit for {damage} damage");
                CreateBulletHole(hit, true);
                return;
            }
            if (hitObject.TryGetComponent<Geneworm>(out Geneworm geneworm))
            {
                return;
            }
            CreateBulletHole(hit);
        }

        protected void DisableDebugLine()
        {
            if (debugRenderes != null)
            {
                foreach (var lineRenderer in debugRenderes)
                {
                    lineRenderer.enabled = false;
                }
            }
        }

        protected void CreateBulletHole(RaycastHit hit, bool isBlood = false)
        {
            GameObject prefab = isBlood ? bulletHoleBloodPrefab : bulletHolePrefab;
            Debug.Log($"Creating bullet hole at {hit.point} with normal {hit.normal}");
            if (prefab == null)
            {
                Debug.LogWarning("Bullet hole prefab is not set.");
                return;
            }

            GameObject hole = null;

            try
            {
                Quaternion bulletRotation = Quaternion.FromToRotation(Vector3.forward, hit.normal);
                Vector3 position = hit.point + hit.normal * 0.001f;

                hole = Instantiate(prefab, position, bulletRotation);
                hole.transform.SetParent(hit.collider.transform, true);

                Vector3 worldScale = Vector3.one;
                if (hole.transform.parent != null)
                {
                    Vector3 parentLossyScale = hole.transform.parent.lossyScale;
                    worldScale = new Vector3(
                        parentLossyScale.x != 0 ? 1f / parentLossyScale.x : 1f,
                        parentLossyScale.y != 0 ? 1f / parentLossyScale.y : 1f,
                        parentLossyScale.z != 0 ? 1f / parentLossyScale.z : 1f
                    );
                }
                hole.transform.localScale = worldScale;
            }
            catch (Exception e)
            {
                Debug.LogError($"Error creating bullet hole: {e.Message}");
                return;
            }

            Destroy(hole, bulletHoleLifetime);
        }
    }
}
