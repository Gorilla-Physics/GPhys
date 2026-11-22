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
using GPhys.PhysNetwork;
using GPhys.Types.Audial;
using GPhys.Types.Objects;
using GPhys.Types.Objects.BossNPCs;
using GPhys.Types.Objects.FlyingNPCs;
using GPhys.Types.Objects.RaceX.StandFamily;
using Photon.Pun;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static GPhys.Types.ImpactSoundManager;
using static UnityEngine.UI.Image;

namespace GPhys.Types
{
    public enum BulletType
    {
        Pistol,            
        Rifle,              
        Shotgun,              
        ChainGun,            
        Rocket,             
        StriderCannon,       
        GunshipMachine, 
        HunterChopper,
        HunterFlechette,
        PlasmaGunshipFlechette,
        Airboat,
        AR2,
        Chopper,
        Turret,
        Laser,
        Tau,
        Defense
    }

    public enum ShotType
    {
        Hitscan,             
        Projectile,
        Laser
    }

    [System.Serializable]
    public class BulletConfig
    {
        public BulletType bulletType;
        public ShotType shotType;
        public float damage;
        public float range;
        public float fireRate;
        public GameObject projectilePrefab;     
        public GameObject impactEffectPrefab;
        public GameObject fleshImpactPrefab;
        public ParticleSystem muzzleEffect;       
        public AudioClip[] fireSounds;           
        public bool usesTracer = true; // tracers can be used for debug, SHOULD NEVER BE USED FOR PRODUCTION!!! IT LOOKS BAD
        public Color tracerColor = Color.yellow;
        public float tracerWidth = 0.05f;
        public float tracerDuration = 0.1f;
        public bool penetratesTargets = false;
        public float spread = 0f;                  
        public int pelletsPerShot = 1;
        public GameObject laserPrefab; 
        public Color laserColour = Color.red;
        public float impactEffectInterval = 0.1f;
        public float impactEffectDuration = 15f;
        public float laserWidth = 0.1f;
        public float laserMaxDistance = 100f;
    }

    public class ShootLibrary : Singleton<ShootLibrary>
    {
        private BulletConfig[] bulletConfigs;

        private GameObject muzzleFlashPrefab;
        private Material tracerMaterial;

        private Dictionary<BulletType, BulletConfig> configLookup = new Dictionary<BulletType, BulletConfig>();
        private Queue<LineRenderer> tracerPool = new Queue<LineRenderer>();
        private Queue<ParticleSystem> muzzleFlashPool = new Queue<ParticleSystem>();

        protected override void Awake()
        {
            base.Awake();
            InitializeBulletConfigs();
            InitializePools();
        }

        private void InitializeBulletConfigs()
        {
            bulletConfigs = new BulletConfig[]
            {
                                                new BulletConfig
                {
                    bulletType = BulletType.Pistol,
                    shotType = ShotType.Projectile,
                    damage = 25f,
                    range = 900f,
                    fireRate = 0.001f,
                    pelletsPerShot = 1,
                    projectilePrefab = Plugin.Instance.DefaultProjectile,
                    usesTracer = true,
                    tracerColor = Color.blue,
                    tracerWidth = 0.05f,
                    tracerDuration = 0.07f
                },
                                                                               new BulletConfig
                {
                    bulletType = BulletType.Defense,
                    shotType = ShotType.Projectile,
                    damage = 25f,
                    range = 35f,
                    fireRate = 0.001f,
                    pelletsPerShot = 1,
                    projectilePrefab = PrecacheAsset<GameObject>("DefenseProjectile"),
                    usesTracer = true,
                    tracerColor = Color.blue,
                    tracerWidth = 0.05f,
                    tracerDuration = 0.07f
                },
                new BulletConfig
                {
                    bulletType = BulletType.Rifle,
                    shotType = ShotType.Hitscan,
                    damage = 12f,
                    range = 25f,
                    fireRate = 0.05f,
                    usesTracer = true,
                    tracerColor = Color.white,
                    tracerWidth = 0.03f,
                    tracerDuration = 0.08f
                },
                new BulletConfig
                {
                    bulletType = BulletType.Shotgun,
                    shotType = ShotType.Hitscan,
                    damage = 20f,
                    range = 15f,
                    fireRate = 0.8f,
                    usesTracer = false,
                    spread = 8f,
                    pelletsPerShot = 6
                },
                new BulletConfig
                {
                    bulletType = BulletType.ChainGun,
                    shotType = ShotType.Projectile,
                    damage = 8f,
                    range = 50f,
                    fireRate = 0.08f,
                    projectilePrefab = Plugin.Instance.ChainGunProjectile,
                    impactEffectPrefab = Plugin.Instance.ChainGunProjectile_Hit,
                    usesTracer = false,
                    tracerColor = Color.cyan,
                    tracerWidth = 0.04f,
                    tracerDuration = 0.1f,
                    spread = 2f
                },
                new BulletConfig
                {
                    bulletType = BulletType.Rocket,
                    shotType = ShotType.Projectile,
                    damage = 100f,
                    range = 80f,
                    fireRate = 3f,
                    usesTracer = false
                },
                new BulletConfig
                {
                    bulletType = BulletType.StriderCannon,
                    shotType = ShotType.Projectile,
                    damage = 8f,
                    range = 50f,
                    fireRate = 0.08f,
                    projectilePrefab = Plugin.Instance.ChainGunProjectile,
                    impactEffectPrefab = Plugin.Instance.ChainGunProjectile_Hit,
                    usesTracer = false,
                    tracerColor = Color.cyan,
                    tracerWidth = 0.04f,
                    tracerDuration = 0.1f,
                    spread = 2f
                },
                                new BulletConfig
                {
                    bulletType = BulletType.Tau,
                    shotType = ShotType.Projectile,
                    damage = 20f,
                    range = 50f,
                    fireRate = 0.08f,
                    projectilePrefab = PrecacheAsset<GameObject>("TauMachine"),
                    impactEffectPrefab = PrecacheAsset<GameObject>("TauMachine_Impact"),
                    usesTracer = false,
                    tracerColor = Color.cyan,
                    tracerWidth = 0.04f,
                    tracerDuration = 0.1f,
                    spread = 2f
                },
                new BulletConfig
                {
                    bulletType = BulletType.GunshipMachine,
                    shotType = ShotType.Projectile,
                    damage = 25f,
                    range = 900f,
                    fireRate = 0.1f,
                    pelletsPerShot = 1,
                    projectilePrefab = Plugin.Instance.GunshipMachineProjectile,
                    impactEffectPrefab = Plugin.Instance.GunshipMachineProjectile_Hit,
                    fleshImpactPrefab = Plugin.Instance.GunshipMachineProjectile_FleshHit,
                    usesTracer = true,
                    tracerColor = Color.blue,
                    tracerWidth = 0.05f,
                    tracerDuration = 0.07f
                },
                new BulletConfig
                {
                    bulletType = BulletType.HunterChopper,
                    shotType = ShotType.Projectile,
                    damage = 25f,
                    range = 900f,
                    fireRate = 0.1f,
                    pelletsPerShot = 5,
                    spread = 15,
                    projectilePrefab = Plugin.Instance.GunshipMachineProjectile,
                    impactEffectPrefab = Plugin.Instance.GunshipMachineProjectile_Hit,
                    fleshImpactPrefab = Plugin.Instance.GunshipMachineProjectile_FleshHit,
                    usesTracer = true,
                    tracerColor = Color.blue,
                    tracerWidth = 0.05f,
                    tracerDuration = 0.07f
                },
                                new BulletConfig
                {
                    bulletType = BulletType.Chopper,
                    shotType = ShotType.Projectile,
                    damage = 75f,
                    range = 900f,
                    fireRate = 0.08f,
                    pelletsPerShot = 8,
                    spread = 5,
                    projectilePrefab = Plugin.Instance.ChopperProjectile,
                    impactEffectPrefab = Plugin.Instance.ChopperProjectile_Hit,
                    usesTracer = true,
                    tracerColor = Color.blue,
                    tracerWidth = 0.05f,
                    tracerDuration = 0.07f
                },
                new BulletConfig
{
    bulletType = BulletType.HunterFlechette,
    shotType = ShotType.Projectile,
    damage = 5f,
    range = 1200f,
    fireRate = 0.6f,
    projectilePrefab = Plugin.Instance.HunterFlechetteProjectile,
    usesTracer = false,
    spread = 2f,
    pelletsPerShot = 1
},
                                new BulletConfig
{
    bulletType = BulletType.PlasmaGunshipFlechette,
    shotType = ShotType.Projectile,
    damage = 5f,
    range = 1200f,
    fireRate = 0.6f,
    projectilePrefab = PrecacheAsset<GameObject>("PlasmaGunshipFlechette_P"),
    usesTracer = false,
    spread = 2f,
    pelletsPerShot = 1
},
                                new BulletConfig
                {
                    bulletType = BulletType.Airboat,
                    shotType = ShotType.Projectile,
                    damage = 25f,
                    range = 900f,
                    fireRate = 0.1f,
                    pelletsPerShot = 1,
                    spread = 0,
                    projectilePrefab = Plugin.Instance.GunshipMachineProjectile,
                    impactEffectPrefab = Plugin.Instance.GunshipMachineProjectile_Hit,
                    fleshImpactPrefab = Plugin.Instance.GunshipMachineProjectile_FleshHit,
                    usesTracer = true,
                    tracerColor = Color.blue,
                    tracerWidth = 0.05f,
                    tracerDuration = 0.07f
                },
                                                new BulletConfig
                {
                    bulletType = BulletType.AR2,
                    shotType = ShotType.Projectile,
                    damage = 25f,
                    range = 900f,
                    fireRate = 0.1f,
                    pelletsPerShot = 1,
                    projectilePrefab = Plugin.Instance.GunshipMachineProjectile,
                    impactEffectPrefab = Plugin.Instance.GunshipMachineProjectile_Hit,
                    fleshImpactPrefab = Plugin.Instance.GunshipMachineProjectile_FleshHit,
                    usesTracer = true,
                    tracerColor = Color.blue,
                    tracerWidth = 0.05f,
                    tracerDuration = 0.07f
                },
                                                                                                new BulletConfig
                {
                    bulletType = BulletType.Turret,
                    shotType = ShotType.Projectile,
                    damage = 25f,
                    range = 900f,
                    fireRate = 0.1f,
                    pelletsPerShot = 1,
                    projectilePrefab = Plugin.Instance.GunshipMachineProjectile,
                    impactEffectPrefab = Plugin.Instance.GunshipMachineProjectile_Hit,
                    fleshImpactPrefab = Plugin.Instance.GunshipMachineProjectile_FleshHit,
                    usesTracer = true,
                    tracerColor = Color.blue,
                    tracerWidth = 0.05f,
                    tracerDuration = 0.07f
                },
                                                                                                new BulletConfig
                                                                                                {
                                                                                                    bulletType = BulletType.Laser,
                                                                                                    shotType = ShotType.Laser,
                                                                                                    damage = 15f,
                                                                                                    range = 99900f,
                                                                                                    fireRate = 0.1f,
                                                                                                    laserPrefab = PrecacheAsset<GameObject>("DefaultLaser"),
                                                                                                    impactEffectPrefab = PrecacheAsset<GameObject>("DefaultLaserImpact"),
                                                                                                    laserColour = Color.white,
                                                                                                    laserWidth = 0.05f,
                                                                                                    impactEffectInterval = 0.005f,
                                                                                                    impactEffectDuration = 15f
                                                                                                }

            };

            foreach (var config in bulletConfigs)
            {
                configLookup[config.bulletType] = config;
            }
        }

        private void InitializePools()
        {
            for (int i = 0; i < 50; i++)
            {
                GameObject tracerObj = new GameObject("TracerLine");
                tracerObj.transform.SetParent(transform);
                LineRenderer lr = tracerObj.AddComponent<LineRenderer>();
                SetupLineRenderer(lr);
                lr.gameObject.SetActive(false);
                tracerPool.Enqueue(lr);
            }

            for (int i = 0; i < 30; i++)
            {
                if (muzzleFlashPrefab != null)
                {
                    GameObject flashObj = Instantiate(muzzleFlashPrefab, transform);
                    ParticleSystem ps = flashObj.GetComponent<ParticleSystem>();
                    if (ps != null)
                    {
                        flashObj.SetActive(false);
                        muzzleFlashPool.Enqueue(ps);
                    }
                }
            }
        }

        private void SetupLineRenderer(LineRenderer lr)
        {
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.material = tracerMaterial ?? new Material(Shader.Find("GUI/Text Shader"));
            lr.startColor = Color.white;
            lr.endColor = Color.white;
            lr.startWidth = 0.05f;
            lr.endWidth = 0.02f;
        }

        public bool FireShot(BulletType bulletType, Vector3 shootOrigin, Vector3 targetPosition,
            Transform shooterTransform, System.Action<Transform, float, Vector3> onHit = null,
            float damageMultiplier = 1f, List<Transform> ignoreTransforms = null, bool networkShot = false) // NETWORK SHOT SHOULD ONLY BE USED BY USER WEAPONS
        {
            if (!configLookup.TryGetValue(bulletType, out BulletConfig config))
            {
                Debug.LogError($"No configuration found for bullet type: {bulletType}");
                return false;
            }

            Vector3 shootDirection = (targetPosition - shootOrigin).normalized;

            if (config.spread > 0f)
            {
                Vector3 spread = UnityEngine.Random.insideUnitSphere * config.spread * Mathf.Deg2Rad;
                shootDirection = (shootDirection + spread).normalized;
            }

            PlayMuzzleEffects(config, shootOrigin, shootDirection);

            // now THIS, is how you make deathmatch...
            if(networkShot)
            {
                PhysNetworking.SendNetwEvent("shootprojectile", shootOrigin.ToString("F3"), shootDirection.ToString("F3"), bulletType.ToString(), damageMultiplier.ToString());
            }

            if (config.shotType == ShotType.Hitscan)
            {
                return FireHitscan(config, shootOrigin, shootDirection, onHit, damageMultiplier);
            }
            else
            {
                return FireProjectile(config, shootOrigin, shootDirection, shooterTransform, onHit, damageMultiplier, ignoreTransforms);
            }
        }

        private bool FireHitscan(BulletConfig config, Vector3 origin, Vector3 direction,
            System.Action<Transform, float, Vector3> onHit, float damageMultiplier)
        {
            bool hitSomething = false;

            for (int i = 0; i < config.pelletsPerShot; i++)
            {
                Vector3 pelletDirection = direction;

                if (config.pelletsPerShot > 1)
                {
                    Vector3 spread = UnityEngine.Random.insideUnitSphere * (config.spread * 0.5f) * Mathf.Deg2Rad;
                    pelletDirection = (direction + spread).normalized;
                }

                if(config.projectilePrefab != null)
                {
                    // spawn a visual projectile for hitscan weapons that have a projectile prefab
                    GameObject projectile = Instantiate(config.projectilePrefab, origin, Quaternion.LookRotation(pelletDirection));
                    Rigidbody rb = projectile.GetComponent<Rigidbody>();
                    if (rb != null)
                    {
                        float speed = GetProjectileSpeed(config.bulletType);
                        rb.velocity = pelletDirection * speed;
                    }
                }

                RaycastHit hit;
                Vector3 endPosition = origin + pelletDirection * config.range;

                if (Physics.Raycast(origin, pelletDirection, out hit, config.range))
                {
                    endPosition = hit.point;

                    DecalSystem.CreateBulletHole(hit, pelletDirection);
                    PlayBulletImpactEffects(hit.point, hit.normal, config, false);

                    float damage = config.damage * damageMultiplier;
                    Transform hitTransform = hit.transform;
                    var npc = hit.collider.GetComponentInParent<GNPC>();

                    if (npc != null || BulletDecals.FindPlayer(hit.collider, out _) != null)
                    {
                        PlayShotBlood(npc, hit.point);
                        onHit?.Invoke(hitTransform, damage, hit.point);
                        hit.PlayImpactSound(ImpactSoundManager.ImpactType.ImpactBullet);
                        hitSomething = true;
                    }
                    else
                    {
                        // just one more check, do a spherecast
                        RaycastHit[] sphereHits = Physics.SphereCastAll(origin, 0.4f, pelletDirection, config.range);
                        foreach (var sphereHit in sphereHits)
                        {
                            var sphereNpc = sphereHit.collider.GetComponentInParent<GNPC>();
                            if (sphereNpc == null && BulletDecals.FindPlayer(sphereHit.collider, out _) == null) continue;
                            DecalSystem.CreateBulletHole(sphereHit, pelletDirection);
                            PlayShotBlood(sphereNpc, sphereHit.point);
                            onHit?.Invoke(sphereHit.transform, damage, sphereHit.point);
                            hitSomething = true;
                            break;
                        }
                    }

                    if (!config.penetratesTargets)
                        continue;
                }

                if (config.usesTracer)
                {
                    ShowTracer(origin, endPosition, config);
                }
            }

            return hitSomething;
        }

        private static void PlayShotBlood(GNPC npc, Vector3 point)
        {
            if (npc == null)
                BloodSystem.SplashBlood(point);
            else if (BulletDecals.CanBleed(npc))
                npc.OnBleedEffect(point);
        }

        private bool FireProjectile(BulletConfig config, Vector3 origin, Vector3 direction,
            Transform shooterTransform, System.Action<Transform, float, Vector3> onHit, float damageMultiplier, List<Transform> ignoredTransforms)
        {
            if (config.projectilePrefab == null)
            {
                Debug.LogError($"No projectile prefab configured for {config.bulletType}");
                return false;
            }

            GameObject projectile = Instantiate(config.projectilePrefab, origin, Quaternion.LookRotation(direction));

            ShootLibraryProjectile projComponent = projectile.GetComponent<ShootLibraryProjectile>();
            if (projComponent == null)
            {
                projComponent = projectile.AddComponent<ShootLibraryProjectile>();
            }

            // do a cast in the direction we're shooting to see if we hit an NPC right away, if we do then set the projComponent's weAlreadyKnowWereGonnaHitTheNPC boolean to true so that it can skip the npc detection code in its update loop and just be guaranteed to hit the npc
            projComponent.weAlreadyKnowWereGonnaHitTheNPC = false;
            RaycastHit hit;
            if (Physics.Raycast(origin, direction, out hit, 8f))
            {
                if (hit.transform.GetComponent<GNPC>() != null ||
                    hit.transform.root == GorillaTagger.Instance.transform.root)
                {
                    projComponent.weAlreadyKnowWereGonnaHitTheNPC = true;
                }
            }
            projComponent.Initialize(config, shooterTransform, onHit, damageMultiplier, ignoredTransforms);

            Rigidbody rb = projectile.GetComponent<Rigidbody>();
            if (rb != null)
            {
                float speed = GetProjectileSpeed(config.bulletType);
                rb.velocity = direction * speed;
            }

            return true;
        }

        public float GetProjectileSpeed(BulletType bulletType)
        {
            switch (bulletType)
            {
                case BulletType.Pistol: return 195f;
                case BulletType.Defense: return 195f;
                case BulletType.Rocket: return 25f;
                case BulletType.ChainGun: return 60f;
                case BulletType.StriderCannon: return 180f;
                case BulletType.HunterFlechette: return 25f; 
                case BulletType.PlasmaGunshipFlechette: return 45f;
                case BulletType.AR2: return 135f;
                case BulletType.Chopper: return 120f;
                default: return 35f;
            }
        }

        private void PlayMuzzleEffects(BulletConfig config, Vector3 position, Vector3 direction)
        {
            if (config.muzzleEffect != null)
            {
                config.muzzleEffect.transform.position = position;
                config.muzzleEffect.transform.rotation = Quaternion.LookRotation(direction);
                config.muzzleEffect.Play();
            }
            else if (muzzleFlashPool.Count > 0)
            {
                ParticleSystem flash = muzzleFlashPool.Dequeue();
                flash.transform.position = position;
                flash.transform.rotation = Quaternion.LookRotation(direction);
                flash.gameObject.SetActive(true);
                flash.Play();

                StartCoroutine(ReturnMuzzleFlashToPool(flash, 1f));
            }

            if (config.fireSounds != null && config.fireSounds.Length > 0)
            {
                AudioClip clip = config.fireSounds[UnityEngine.Random.Range(0, config.fireSounds.Length)];
                AudioSource.PlayClipAtPoint(clip, position);
            }
        }

        private void ShowTracer(Vector3 startPos, Vector3 endPos, BulletConfig config)
        {
            if (tracerPool.Count > 0)
            {
                LineRenderer tracer = tracerPool.Dequeue();
                tracer.gameObject.SetActive(true);
                tracer.SetPosition(0, startPos);
                tracer.SetPosition(1, endPos);
                tracer.startColor = config.tracerColor;
                tracer.endColor = config.tracerColor;
                tracer.startWidth = config.tracerWidth;
                tracer.endWidth = config.tracerWidth * 0.5f;

                StartCoroutine(ReturnTracerToPool(tracer, config.tracerDuration));
            }
        }

        public void CreateBulletHole(Vector3 position, Vector3 normal, BulletConfig config = null, bool didHitTarget = false) =>
            CreateBulletHole(null, position, normal, config, didHitTarget);

        public void CreateBulletHole(RaycastHit hit, BulletConfig config = null, bool didHitTarget = false) =>
            CreateBulletHole(hit.collider, hit.point, hit.normal, config, didHitTarget);

        internal void CreateBulletHole(Collider collider, Vector3 position, Vector3 normal, BulletConfig config, bool didHitTarget)
        {
            if (config?.shotType != ShotType.Laser)
                DecalSystem.CreateBulletHole(collider, position, normal);

            PlayBulletImpactEffects(position, normal, config, didHitTarget);
        }

        internal void PlayBulletImpactEffects(Vector3 position, Vector3 normal, BulletConfig config, bool didHitTarget)
        {
            if (didHitTarget && config != null && config.fleshImpactPrefab != null)
            {
                Quaternion offset = Quaternion.Euler(-270f, 0f, 0f);
                GameObject fleshImpact = Instantiate(
                    config.fleshImpactPrefab,
                    position,
                    Quaternion.LookRotation(normal) * offset
                );
                Destroy(fleshImpact, 12f);
            }

            if (config != null && config.impactEffectPrefab != null)
            {
                // local offset, x is 270, everything else zero
                Quaternion offset = Quaternion.Euler(-270f, 0f, 0f);
                GameObject impactEffect = Instantiate(
                    config.impactEffectPrefab,
                    position,
                    Quaternion.LookRotation(normal) * offset
                );
                Destroy(impactEffect, 12f);
            }
        }

        private IEnumerator ReturnTracerToPool(LineRenderer tracer, float delay)
        {
            yield return new WaitForSeconds(delay);
            tracer.gameObject.SetActive(false);
            tracerPool.Enqueue(tracer);
        }

        private IEnumerator ReturnMuzzleFlashToPool(ParticleSystem flash, float delay)
        {
            yield return new WaitForSeconds(delay);
            flash.gameObject.SetActive(false);
            muzzleFlashPool.Enqueue(flash);
        }

        public static string GetShooterName(Transform shooter)
        {
            if (shooter == null) return "Unknown";
            if (shooter.root == GorillaTagger.Instance.transform.root)
            {
                return LocalNickname();
            }
            else if (shooter.GetComponent<GNPC>() != null)
            {
                return shooter.GetComponent<GNPC>().GetType().Name;
            }
            else
            {
                return shooter.name;
            }
        }

        public BulletConfig GetBulletConfig(BulletType bulletType)
        {
            configLookup.TryGetValue(bulletType, out BulletConfig config);
            return config;
        }

        public BulletConfig GetBulletConfigFromString(string bulletType)
        {
            if (Enum.TryParse(bulletType, out BulletType parsedType))
            {
                return GetBulletConfig(parsedType);
            }
            return null;
        }

        public bool CanFire(BulletType bulletType, float lastShotTime)
        {
            if (configLookup.TryGetValue(bulletType, out BulletConfig config))
            {
                return Time.time - lastShotTime >= config.fireRate;
            }
            return true;
        }

        public bool FireForward(BulletType bulletType, Transform shooter,
            float damage = -1f, System.Action<bool> onComplete = null)
        {
            if (shooter == null) return false;
            Transform shootOrigin = FindShootOrigin(shooter);
            Vector3 targetPos = shootOrigin.position + shootOrigin.forward * 100f;
            float damageMultiplier = 1f;
            if (damage > 0f && configLookup.TryGetValue(bulletType, out BulletConfig config))
            {
                damageMultiplier = damage / config.damage;
            }
            bool hit = FireShot(bulletType, shootOrigin.position, targetPos, shooter,
                (hitTransform, hitDamage, hitPoint) =>
                {
                    if (hitTransform.root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(hitDamage, GTHealth.DamageType.Bullet, GetShooterName(shooter));
                    }
                    else if (hitTransform.TryGetComponent(out GNPC npc))
                    {
                        npc.TakeDamage(hitDamage, GetShooterName(shooter));
                    }
                    onComplete?.Invoke(true);
                }, damageMultiplier);
            if (!hit) onComplete?.Invoke(false);
            return hit;
        }

        public bool FireAtTarget(BulletType bulletType, Transform shooter, Transform target,
            float damage = -1f, System.Action<bool> onComplete = null)
        {
            if (shooter == null || target == null) return false;

            Transform shootOrigin = FindShootOrigin(shooter);
            Vector3 targetPos = target.position;

            float damageMultiplier = 1f;
            if (damage > 0f && configLookup.TryGetValue(bulletType, out BulletConfig config))
            {
                damageMultiplier = damage / config.damage;
            }

            bool hit = FireShot(bulletType, shootOrigin.position, targetPos, shooter,
                (hitTransform, hitDamage, hitPoint) =>
                {
                    if (hitTransform.root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(hitDamage, GTHealth.DamageType.Bullet, GetShooterName(shooter));
                    }
                    else if (hitTransform.TryGetComponent(out GNPC npc))
                    {
                        npc.TakeDamage(hitDamage, GetShooterName(shooter));
                    }

                    onComplete?.Invoke(true);
                }, damageMultiplier);

            if (!hit) onComplete?.Invoke(false);
            return hit;
        }

        public LaserController FireLaser(BulletType bulletType, Vector3 shootOrigin, Vector3 targetPosition,
    Transform shooterTransform, System.Action<Transform, float, Vector3> onHit = null,
    float damageMultiplier = 1f, List<Transform> ignoreTransforms = null)
        {
            if (!configLookup.TryGetValue(bulletType, out BulletConfig config))
            {
                Debug.LogError($"No configuration found for bullet type: {bulletType}");
                return null;
            }

            if (config.shotType != ShotType.Laser)
            {
                Debug.LogError("Tried to fire a laser with a non-laser bullet config.");
                return null;
            }

            var laserGO = config.laserPrefab != null
                ? Instantiate(config.laserPrefab, Vector3.zero, Quaternion.identity)
                : new GameObject("LaserBeam");

            LaserController controller = laserGO.GetComponent<LaserController>();
            if (controller == null)
                controller = laserGO.AddComponent<LaserController>();

            controller.Initialize(config, shootOrigin, targetPosition, shooterTransform, onHit, damageMultiplier, ignoreTransforms);

            return controller;
        }

        private Transform FindShootOrigin(Transform shooter)
        {
            string[] originNames = { "ShootOrigin", "GunPoint", "MuzzlePoint", "FirePoint", "pewpewpart" };

            foreach (string name in originNames)
            {
                Transform origin = FindBoneInHierarchy(shooter, name);
                if (origin != null) return origin;
            }

            return shooter;     
        }

        private Transform FindBoneInHierarchy(Transform parent, string name)
        {
            var stack = new System.Collections.Generic.Stack<Transform>();
            stack.Push(parent);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name.ToLower().Contains(name.ToLower()))
                    return current;

                for (int i = 0; i < current.childCount; i++)
                {
                    stack.Push(current.GetChild(i));
                }
            }
            return null;
        }
    }

    public class ShootLibraryProjectile : MonoBehaviour
    {
        private BulletConfig config;
        private Transform shooterTransform;
        private Vector3 launchDirection;
        private System.Action<Transform, float, Vector3> onHit;
        private float damageMultiplier = 1f;
        private float lifetime = 10f;
        private bool hasExploded = false;
        public List<Transform> ignoredTransforms = new List<Transform>();
        public static List<ShootLibraryProjectile> ActiveProjectiles = new List<ShootLibraryProjectile>();  
        public bool playedWooshSound = false;
        private Collider thisCollider;
        private float triggerTimer = 0f;
        private const float triggerTimeout = 1.5f;
        private bool isNearNPC = false;
        public bool weAlreadyKnowWereGonnaHitTheNPC = false;
        public Vector3[] cachedVelocitiesPreHit;
        public static Rigidbody[] bodiesWeNeedToTrack;
        public float lastVelocityCheckTime = 0f;
        public float velocityCheckInterval = 0.05f;

        public void Update()
        {
            if(shooterTransform == null)
            {
                if (GTPlayer.Instance.headCollider.transform.position.isCloseTo(transform.position, 2.6f))
                {
                    HandleWoosh();
                }
                return; // how the fuck
            }

            // only shoot off rockets if the shooter is a gunship or missile defense.
            if (shooterTransform.gameObject.GetComponent<GunShip>() != null || shooterTransform.gameObject.GetComponent<MissileDefense>())
            {
                // check for Rockets, and if we are atleast 6 units away from it then handle a collison and set its isAuger boolean to true
                Rocket.activeRockets.ForEach(rocket =>
                {
                    if (rocket == null || rocket.transform == null || rocket.isAuger) return;
                    if (Vector3.Distance(transform.position, rocket.transform.position) <= 1.5f)
                    {
                        HandleCollision(rocket.transform, rocket.transform.position, Vector3.zero);
                        rocket.ShotDown();
                    }
                });
            }
            bool foundNPC = false;
            for(int i = 0; i < Plugin.SpawnedGNPCs_GNPCType.Count; i++)
            {
                GNPC npc = Plugin.SpawnedGNPCs_GNPCType[i];
                if (npc == null) continue;
                if (Vector3.Distance(transform.position, npc.transform.position) < 2.0f) 
                {
                    foundNPC = true;
                    break;
                }
            }

            if (!weAlreadyKnowWereGonnaHitTheNPC)
            {
                if (foundNPC)
                {
                    if (!thisCollider.isTrigger)
                    {
                        thisCollider.isTrigger = true;
                        triggerTimer = 0f;
                    }
                    else
                    {
                        triggerTimer = 0f;
                    }
                }
                else if (thisCollider.isTrigger)
                {
                    triggerTimer += Time.deltaTime;
                    if (triggerTimer > triggerTimeout)
                    {
                        thisCollider.isTrigger = false;
                        triggerTimer = 0f;
                    }
                }
            }
            if(shooterTransform.root == GorillaTagger.Instance.transform.root)
            {
                return;
            }

            if(!playedWooshSound)
            {
                if(GTPlayer.Instance.headCollider.transform.position.isCloseTo(transform.position, 2.6f))
                {
                    HandleWoosh();
                }
            }

            // last thing we do so if it fails it doesnt break the whole projectile system
            if (Time.time - lastVelocityCheckTime >= velocityCheckInterval)
            {
                try
                {
                    bodiesWeNeedToTrack = bodiesWeNeedToTrack.Where(rb => rb != null).ToArray();
                    cachedVelocitiesPreHit = bodiesWeNeedToTrack.Select(rb => rb.velocity).ToArray();
                    lastVelocityCheckTime = Time.time;
                }
                catch (Exception e)
                {
                    Debug.LogError($"ShootLibraryProjectile: Error updating cached velocities and positions: {e.Message}");
                }
            }
        }

        public void HandleWoosh()
        {
            // dot product
            float closenessToLeft = Vector3.Dot((transform.position - GTPlayer.Instance.headCollider.transform.position).normalized, -GTPlayer.Instance.headCollider.transform.right);
            float closenessToRight = Vector3.Dot((transform.position - GTPlayer.Instance.headCollider.transform.position).normalized, GTPlayer.Instance.headCollider.transform.right);
            float pan = Mathf.Clamp(closenessToRight - closenessToLeft, -1f, 1f);

            // if too close to centre, dont play
            if (Mathf.Abs(pan) < 0.3f)
            {
                return;
            }
            AudioClip clip = ImpactSoundManager.Instance.GetRandomWhoosh();
            // temp clip that gets added to this
            AudioSource temp = new GameObject("TempAudio").AddComponent<AudioSource>();
            temp.gameObject.transform.position = transform.position;
            temp.clip = clip;
            temp.spatialBlend = 1f;
            temp.maxDistance = 0.7f;
            // effect to make the position more obvious
            temp.panStereo = pan;
            temp.gameObject.AddComponent<AudioEffectPanControl>().PanAmount = pan;
            // volume to distance
            temp.volume = Mathf.Clamp01(1f - Vector3.Distance(GTPlayer.Instance.headCollider.transform.position, transform.position) / 2.6f);

            temp.Play();
            Destroy(temp.gameObject, clip.length + 0.2f);
            playedWooshSound = true;
            Debug.Log($"Played whoosh sound for projectile at {transform.position}");
        }

        public void Initialize(BulletConfig config, Transform shooter,
            System.Action<Transform, float, Vector3> onHit, float damageMultiplier, List<Transform> ignoredTransforms)
        {
            this.config = config;
            this.shooterTransform = shooter;
            launchDirection = transform.forward;
            this.onHit = onHit;
            this.damageMultiplier = damageMultiplier;
            this.ignoredTransforms = ignoredTransforms ?? new List<Transform>();
            ActiveProjectiles.Add(this);

            List<Rigidbody> bodies = new List<Rigidbody>();
            if (GTPlayer.Instance.playerRigidBody != null)
                bodies.Add(GTPlayer.Instance.playerRigidBody);

            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
            {
                if (npc != null)
                {
                    Rigidbody rb = npc.GetComponent<Rigidbody>();
                    if (rb != null)
                        bodies.Add(rb);
                }
            }

            bodiesWeNeedToTrack = bodies.ToArray();
            cachedVelocitiesPreHit = bodiesWeNeedToTrack.Select(rb => rb.velocity).ToArray();

            thisCollider = GetComponent<Collider>();
            if (thisCollider == null)
            {
                Debug.LogError("ShootLibraryProjectile: No Collider found on projectile GameObject.");
                return;
            }

            try
            {
                // Clean up nulls in ignoredTransforms
                for (int i = 0; i < this.ignoredTransforms.Count; i++)
                {
                    if (this.ignoredTransforms[i] == null)
                    {
                        this.ignoredTransforms.RemoveAt(i);
                        i--;
                        continue;
                    }
                    Collider otherCollider = this.ignoredTransforms[i].GetComponent<Collider>();
                    if (otherCollider != null)
                        Physics.IgnoreCollision(thisCollider, otherCollider);
                }

                if (shooterTransform != null)
                {
                    for (int i = 0; i < shooterTransform.childCount; i++)
                    {
                        Transform child = shooterTransform.GetChild(i);
                        Collider childCollider = child.GetComponent<Collider>();
                        if (childCollider != null)
                        {
                            Physics.IgnoreCollision(thisCollider, childCollider);
                        }
                    }
                    if (shooterTransform.root != null)
                    {
                        for (int i = 0; i < shooterTransform.root.childCount; i++)
                        {
                            Transform child = shooterTransform.root.GetChild(i);
                            Collider childCollider = child.GetComponent<Collider>();
                            if (childCollider != null)
                            {
                                Physics.IgnoreCollision(thisCollider, childCollider);
                            }
                        }
                    }
                }

                for (int i = 0; i < ActiveProjectiles.Count; i++)
                {
                    ShootLibraryProjectile otherProj = ActiveProjectiles[i];
                    if (otherProj == null)
                    {
                        ActiveProjectiles.RemoveAt(i);
                        i--;
                        continue;
                    }
                    if (otherProj != this)
                    {
                        Collider otherProjCollider = otherProj.GetComponent<Collider>();
                        if (otherProjCollider != null)
                        {
                            Physics.IgnoreCollision(thisCollider, otherProjCollider);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"ShootLibraryProjectile: Error setting up collision ignores: {e.Message}");
            }

            switch (config.bulletType)
            {
                case BulletType.Rocket:
                    lifetime = 12f;
                    break;
                default:
                    lifetime = 10f;
                    break;
            }

            if(GetComponent<Rigidbody>() != null)
            {
                GetComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }

            if (config.bulletType != BulletType.HunterFlechette && config.bulletType != BulletType.PlasmaGunshipFlechette)
            {
                Destroy(gameObject, lifetime);
            }
        }

        public void FlechetteBehaviourHit(Transform whatWeHit)
        {
            // if we dont hit any targets
            this.GetComponent<Rigidbody>().isKinematic = true;

            if (whatWeHit != null)
            {
                transform.SetParent(whatWeHit, true);
            }

            string clipNameBase = "flechette_impact_stick";
            int clips = 5;
            string chosenClip = $"{clipNameBase}{UnityEngine.Random.Range(1, clips + 1)}"; // would be stuff like "flechette_impact_stick3"
            this.EmitSound(chosenClip, 1f);

            this.DelayedAction(3f, () => {

                // me wanna go boom
                string clipNameBase = "hunter_flechette_preexplode";
                int clips = 3;
                string chosenClip = $"{clipNameBase}{UnityEngine.Random.Range(1, clips + 1)}"; // would be stuff like "hunter_flechette_preexplode2"
                float l = this.EmitSound_L(chosenClip, 1f);
                this.DelayedAction(l, () =>
                {
                    if (this == null) return;
                    ExplosionLibrary.Instance.Explode(config.bulletType == BulletType.HunterFlechette ? "Flechette" : "GFlech", this.transform);
                    Destroy(gameObject, 0.001f);
                });
            });
        }

        private void OnTriggerEnter(Collider other)
        {
            Vector3 hitPoint = other.ClosestPoint(transform.position);
            Vector3 normal = (transform.position - hitPoint).normalized;
            if (normal.sqrMagnitude < .0001f &&
                other.Raycast(new Ray(transform.position - transform.forward * .5f, transform.forward), out var hit, .55f))
            {
                hitPoint = hit.point;
                normal = hit.normal;
            }
            HandleCollision(other.transform, hitPoint, normal, other);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.contactCount == 0) return;
            var contact = collision.GetContact(0);
            HandleCollision(collision.transform, contact.point, contact.normal, contact.otherCollider);
        }

        private void HandleCollision(Transform hitTransform, Vector3 hitPoint, Vector3 hitNormal, Collider hitCollider = null)
        {
            if (hasExploded) return;

            Debug.Log($"Projectile of type {config.bulletType} hit {hitTransform.name} at {hitPoint}");

            if(didAlreadyHitFlechette)
            {
                return;
            }

            if (ignoredTransforms.Contains(hitTransform))
            {
                return;
            }
            for( int i = 0; i < ignoredTransforms.Count; i++)
            {
                Transform ignored = ignoredTransforms[i];
                if (ignored == null)
                {
                    continue;
                }
                if (hitTransform.IsChildOf(ignored))
                {
                    return;
                }
                if (ignored.IsChildOf(hitTransform))
                {
                    return;
                }
                if (hitTransform.root == ignored.root)
                {
                    return;
                }
            }
            if (shooterTransform != null && hitTransform.root == shooterTransform.root)
            {
                return;
            }
            if(hitTransform.GetComponent<ShootLibraryProjectile>() != null)
            {
                return;
            }
            if(hitTransform.gameObject.layer == LayerMask.NameToLayer("Gorilla Trigger"))
            {
                return;
            }

            if (hitCollider == null) hitCollider = hitTransform.GetComponent<Collider>();
            var surfaceType = BulletDecals.GetSurface(hitCollider);
            if (hitCollider != null)
                DecalSystem.CreateShotMarks(hitCollider, hitPoint, hitNormal, launchDirection, transform, surfaceType);
            var struckNpc = hitCollider != null ? hitCollider.GetComponentInParent<GNPC>() : hitTransform.GetComponentInParent<GNPC>();
            bool struckNpcBleeds = struckNpc != null && BulletDecals.CanBleed(struckNpc);
            if (struckNpc == null && BulletDecals.FindPlayer(hitCollider, out _) != null)
                BloodSystem.SplashBlood(hitPoint);

            float damage = config.damage * damageMultiplier;

            if (config.bulletType == BulletType.Rocket)
            {
                HandleExplosion(hitPoint, damage);
            }
            else
            {
                onHit?.Invoke(hitTransform, damage, hitPoint);
            }

            var sound = ImpactSoundManager.Instance.GetRandomSound(surfaceType, ImpactType.ImpactBullet);
            if (sound != null)
            {
                ComponentExtensions.PlayClipAtPoint(sound, hitPoint);
            }

            bool didDamageSomeone = false;

            /* 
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
            */

            if(hitTransform.TryGetComponent<Geneworm.GenewormEye>(out Geneworm.GenewormEye eye))
            {
                eye.TakeDamage(damage);
                didDamageSomeone = true;
            }
            if(hitTransform.TryGetComponent<Geneworm.GenewormOrb>(out Geneworm.GenewormOrb orbit))
            {
                orbit.TakeDamage(damage);
                didDamageSomeone = true;
            }

            if (config.bulletType == BulletType.HunterFlechette)
            {
                if (hitTransform.TryGetComponent<SomethingThatsAgainstStriders>(out SomethingThatsAgainstStriders hater))
                {
                    hater.OnHitByHunter();
                }
            }
            else
            {
                if (hitTransform.TryGetComponent<StriderBuster>(out StriderBuster buster))
                {
                    buster.OnDamaged(67, GTHealth.DamageType.Normal);
                }
            }

            StriderBuster[] busters = StriderBuster.AllStriderBusters.ToArray();
            for(int i = 0; i < busters.Length; i++)
            {
                StriderBuster buster = busters[i];
                if (buster == null) continue;
                if (buster.transform.IsChildOf(hitTransform) || hitTransform.IsChildOf(buster.transform) || buster.transform.position.isCloseTo(hitPoint, 2f))
                {
                    if (config.bulletType == BulletType.HunterFlechette)
                    {
                        buster.OnHitByHunter();
                    }
                    else
                    {
                        buster.OnDamaged(67, GTHealth.DamageType.Normal);
                    }
                }
            }

            if (hitTransform.TryGetComponent(out ExplosiveObject boom))
            {
                if (boom.catchOnFire)
                {
                    boom.CatchOnFire();
                }
                else
                {
                    boom.Explode();
                }
            }

            // really shitty way to make deathmatch work without guns fully being networked :3
            // yes, this is VERY shitty.
            /*if(shooterTransform.root == GorillaTagger.Instance.transform.root)
            {
                if (hitTransform.root.TryGetComponent<VRRig>(out VRRig r) != null)
                {
                    if (r.isMyPlayer) return;
                    AddonMain.SendNetwEvent("harmplayer", r.Creator.UserId, damage.ToString(), NetworkSystem.Instance.GetMyNickName());
                }
            }*/
            // actually, i will implement this a different way

            if (hitTransform.TryGetComponent<AGruntHornet>(out var alienHornet))
            {
                alienHornet.ShotDown();
                return;
            }

            var tentacle = hitTransform.GetComponentInParent<Tentacle>();
            if (tentacle != null)
            {
                if (config.bulletType != BulletType.Rocket)
                    tentacle.TakeDamage(damage, GTHealth.DamageType.Bullet, hitPoint, hitNormal, GetShooterName(shooterTransform));
                didDamageSomeone = true;
            }
            for (int i = 0; i < Plugin.SpawnedGNPCs_GNPCType.Count && tentacle == null; i++) {
                GNPC npc = Plugin.SpawnedGNPCs_GNPCType[i];
                if (npc != null)
                {
                    if(ignoredTransforms.Contains(npc.transform))
                    {
                        continue;
                    }
                    if(ignoredTransforms.Contains(npc.transform.root))
                    {
                        continue;
                    }
                    if(npc is Tentacle || npc.TryGetComponent<Geneworm>(out Geneworm geneworm))
                    {
                        continue;
                    }
                    if (npc is Gargantua gargantua)
                    {
                        if (hitTransform.IsChildOf(gargantua.transform))
                        {
                            gargantua.TakeDamage(damage, GTHealth.DamageType.Bullet, hitPoint, hitNormal, GetShooterName(shooterTransform));
                            didDamageSomeone = true;
                        }
                        continue;
                    }
                    if (npc is AGrunt grunt)
                    {
                        if (hitTransform.IsChildOf(grunt.transform))
                        {
                            grunt.TakeDamage(damage, GTHealth.DamageType.Bullet, hitPoint, hitNormal, GetShooterName(shooterTransform));
                            didDamageSomeone = true;
                        }
                        continue;
                    }
                    if (npc is Nihilanth || npc is NihilanthRecharger)
                    {
                        if (hitTransform.IsChildOf(npc.transform))
                        {
                            if (npc.CanTakeDamageOfType(GTHealth.DamageType.Bullet))
                                npc.TakeDamage(damage, GTHealth.DamageType.Bullet, hitPoint, hitNormal, GetShooterName(shooterTransform));
                            else
                                SpawnRic(hitPoint, Quaternion.LookRotation(-hitNormal));
                            didDamageSomeone = true;
                        }
                        continue;
                    }
                    if (Vector3.Distance(npc.transform.position, hitPoint) > 2.5f) continue;

                    if (npc.GetComponent<Rigidbody>() != null)
                    {
                        npc.GetComponent<Rigidbody>().linearVelocity = Vector3.zero; // stop them from flying away when hit by a rocket or something, it looks weird and makes it hard to hit them with multiple shots
                    }

                    if (!npc.fizzleWhenDead && config.bulletType == BulletType.HunterFlechette)
                    {
                        npc.fizzleWhenDead = true;
                        npc.fizzleVelocity = -GetComponent<Rigidbody>().velocity * 0.5f;
                    }
                    bool struck = npc == struckNpc;
                    if (!npc.DeflectProjectiles() || config.bulletType == BulletType.Airboat || hitTransform.name == "Bone03" || hitTransform.root.GetComponent<ManHack>() != null) // if we dont deflect or we're an airboat projectile
                    {
                        if (!IsVirtualImplemented(npc.GetType(), "TakeDamage",
    typeof(float),
    typeof(GTHealth.DamageType),
    typeof(Vector3),
    typeof(Vector3)))
                        {
                            npc.TakeDamage(damage, ShootLibrary.GetShooterName(shooterTransform));
                        }
                        else
                        {
                            npc.TakeDamage(damage, GTHealth.DamageType.Bullet, hitPoint, hitNormal, ShootLibrary.GetShooterName(shooterTransform));
                        }
                    }
                    if (struck && struckNpcBleeds)
                    {
                        npc.OnBleedEffect(hitPoint, 1f);
                    }
                    else if (struck)
                    {
                        SpawnRic(hitPoint, Quaternion.LookRotation(-hitNormal));
                    }

                    // to whatever we hit, check if it had a rigidbody and if it did, set its velocity to the cached velocity we had before we hit it.
                    Rigidbody hitRigidbody = hitTransform.GetComponent<Rigidbody>();
                    if (hitRigidbody != null)
                    {
                        int index = Array.IndexOf(bodiesWeNeedToTrack, hitRigidbody);
                        if (index >= 0 && index < cachedVelocitiesPreHit.Length)
                        {
                            hitRigidbody.velocity = cachedVelocitiesPreHit[index];
                        }
                    }

                    didDamageSomeone = true;
                }
            }
            if(Vector3.Distance(hitPoint, GorillaTagger.Instance.transform.position) <= 2.5f && shooterTransform != GorillaTagger.Instance.transform && hitTransform.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(damage, GTHealth.DamageType.Bullet, ShootLibrary.GetShooterName(shooterTransform));
                didDamageSomeone = true;
                // reset velocity
                Vector3 cachedVel = cachedVelocitiesPreHit[0];
                GTPlayer.Instance.SetVelocity(cachedVel);
            }
            // ric effect and stuff
            if(!didDamageSomeone)
            {
                Quaternion ricRotation = Quaternion.LookRotation(-hitNormal);
                if (surfaceType == SurfaceType.Metal)
                {
                    SpawnRic(hitPoint, ricRotation);
                }
                else
                {
                    ShootLibrary.Instance.PlayBulletImpactEffects(hitPoint, hitNormal, config, didDamageSomeone);
                }
            }
            if (config.bulletType != BulletType.HunterFlechette && config.bulletType != BulletType.PlasmaGunshipFlechette)
            {
                Destroy(gameObject, 0.01f);
            }
            else // // we ignore if its a flechette and we hit someone
            {
                if(didDamageSomeone)
                {
                    Destroy(gameObject, 0.01f);
                    string clipNameBase = "flechette_flesh_impact";
                    int clips = 4;
                    string chosenClip = $"{clipNameBase}{UnityEngine.Random.Range(1, clips + 1)}"; // would be stuff like "flechette_flesh_impact3"
                    EmitSound(transform.position, chosenClip, 1f);
                    return;
                }
                SpawnRic(hitPoint, Quaternion.LookRotation(-hitNormal));
                FlechetteBehaviourHit(hitTransform);
                didAlreadyHitFlechette = true;
            }
        }

        public bool didAlreadyHitFlechette = false;

        private void HandleExplosion(Vector3 explosionPoint, float damage)
        {
            float explosionRadius = config.bulletType == BulletType.Rocket ? 8f : 5f;

            Collider[] hits = Physics.OverlapSphere(explosionPoint, explosionRadius);
            var tentacleDamage = new Dictionary<Tentacle, float>();
            foreach (var hit in hits)
            {
                var tentacle = hit.GetComponentInParent<Tentacle>();
                if (tentacle != null)
                {
                    float boneDamage = damage * Mathf.Clamp01(1f - Vector3.Distance(explosionPoint, hit.ClosestPoint(explosionPoint)) / explosionRadius);
                    if (!tentacleDamage.TryGetValue(tentacle, out float previous) || boneDamage > previous)
                        tentacleDamage[tentacle] = boneDamage;
                    continue;
                }
                float distance = Vector3.Distance(explosionPoint, hit.transform.position);
                float damageFactor = 1f - (distance / explosionRadius);
                float finalDamage = damage * damageFactor;

                if (finalDamage > 0f)
                {
                    onHit?.Invoke(hit.transform, finalDamage, hit.transform.position);
                }
            }

            foreach (var hit in tentacleDamage)
            {
                if (hit.Value > 0f)
                    hit.Key.TakeDamage(hit.Value, GTHealth.DamageType.Blast, GetShooterName(shooterTransform));
            }
            if (config.muzzleEffect != null)
            {
                Instantiate(config.muzzleEffect, explosionPoint, Quaternion.identity);
            }
        }
    }
}
