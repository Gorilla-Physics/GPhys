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

using GPhys.Types.Maps.Source;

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
        Defense,
        Mortar,
        ShotgunDouble
    }

    public enum ShotType
    {
        Hitscan,
        Projectile,
        Laser,
        ImpactExplosion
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
                    shotType = ShotType.Projectile,
                    projectilePrefab = Plugin.Instance.DefaultProjectile,
                    damage = 8f,
                    range = 15f,
                    fireRate = 0.8f,
                    usesTracer = false,
                    spread = 8f,
                    pelletsPerShot = 7
                },
                new BulletConfig
                {
                    bulletType = BulletType.ShotgunDouble,
                    shotType = ShotType.Projectile,
                    projectilePrefab = Plugin.Instance.DefaultProjectile,
                    damage = 8f,
                    range = 15f,
                    fireRate = 0.8f,
                    usesTracer = false,
                    spread = 10f,
                    pelletsPerShot = 12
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
                    projectilePrefab = Plugin.Instance.RocketProjectilePrefab,
                    usesTracer = false
                },
                new BulletConfig
                {
                    bulletType = BulletType.Mortar,
                    shotType = ShotType.ImpactExplosion,
                    damage = 200f,
                    range = 100f,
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
    damage = 4f,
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
                    damage = 3f,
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
                    damage = 8f,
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
            float damageMultiplier = 1f, List<Transform> ignoreTransforms = null, bool networkShot = false,
            float spreadDegrees = -1f)
        {
            var shooterNpc = shooterTransform ? shooterTransform.GetComponentInParent<GNPC>() : null;
            if (shooterNpc && shooterNpc.IsNetworkReplica) return false;
            if (!configLookup.TryGetValue(bulletType, out BulletConfig config))
            {
                Log.Error($"No configuration found for bullet type: {bulletType}");
                return false;
            }

            if (GNPC.IsFriendlyAlliance(shooterNpc))
            {
                var skip = ignoreTransforms == null ? new List<Transform>() : new List<Transform>(ignoreTransforms);
                foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
                    if (npc && npc != shooterNpc && GNPC.AreFriendlyAllies(shooterNpc, npc) && !skip.Contains(npc.transform))
                        skip.Add(npc.transform);
                ignoreTransforms = skip;
            }

            float targetDistance = Vector3.Distance(shootOrigin, targetPosition);
            Vector3 shootDirection = (targetPosition - shootOrigin).normalized;

            float spreadDegreesToUse = spreadDegrees >= 0f ? spreadDegrees : config.spread;
            if (spreadDegreesToUse > 0f)
            {
                Vector3 spread = UnityEngine.Random.insideUnitSphere * spreadDegreesToUse * Mathf.Deg2Rad;
                shootDirection = (shootDirection + spread).normalized;
            }

            if (shooterNpc)
                PhysNetworking.PublishPossessionShot(shooterNpc, bulletType, shootOrigin, shootDirection, damageMultiplier);
            if (networkShot)
                PhysNetworking.SendWeaponShot(bulletType, shootOrigin, shootDirection, damageMultiplier);
            return FireInDirection(config, shootOrigin, shootDirection, shooterTransform, onHit, damageMultiplier, ignoreTransforms,
                projectileTracerEnd: shootOrigin + shootDirection * targetDistance);
        }

        internal float ShotDamageMultiplier(BulletType type, float damage) =>
            damage > 0f && configLookup.TryGetValue(type, out var config) && config.damage > 0f ? damage / config.damage : 1f;

        internal void ReplayNetworkShot(BulletType bulletType, Vector3 origin, Vector3 direction,
            Transform shooter, float damageMultiplier)
        {
            if (configLookup.TryGetValue(bulletType, out var config))
                FireInDirection(config, origin, direction, shooter, null, damageMultiplier, null, affectsMap: false);
        }

        internal void ReplayPossessionShot(BulletType type, Vector3 origin, Vector3 direction, Transform shooter, float damageMultiplier = 1f)
        {
            ReplayNetworkShot(type, origin, direction, shooter, damageMultiplier);
        }

        private bool FireInDirection(BulletConfig config, Vector3 origin, Vector3 direction, Transform shooter,
            System.Action<Transform, float, Vector3> onHit, float damageMultiplier, List<Transform> ignoreTransforms,
            bool affectsMap = true, Vector3? projectileTracerEnd = null)
        {
            if (affectsMap)
            {
                Maps.GoldSrc.GameBindings.RecordCombat(origin);
                Maps.Source.SourceEntityIO.WeaponNoise(origin, shooter, false);
            }
            PlayMuzzleEffects(config, origin, direction);
            if (config.shotType == ShotType.Laser)
            {
                float range = config.laserMaxDistance > 0f ? config.laserMaxDistance : 100f;
                var beam = CreateLaser(config, origin, origin + direction * range, shooter, onHit,
                    damageMultiplier, ignoreTransforms, affectsMap);
                if (beam) Destroy(beam.gameObject, .1f);
                return beam != null;
            }
            if (config.shotType == ShotType.ImpactExplosion)
            {
                if (!CastIgnoring(origin, direction, config.range, null, out var impact, QueryTriggerInteraction.Ignore)) return false;
                if (!affectsMap)
                {
                    PlayBulletImpactEffects(impact.point, impact.normal, config, false);
                    return true;
                }
                var explosions = ExplosionLibrary.Instance;
                var data = explosions?.GetExplosionData("Default");
                if (data == null) return false;
                explosions.Explode(data.WithDamage(config.damage * damageMultiplier), impact.point + impact.normal * .03f,
                    shooter ? shooter.GetComponentInParent<GNPC>() : null);
                return true;
            }
            if (config.shotType == ShotType.Hitscan)
                return FireHitscan(config, origin, direction, shooter, onHit, damageMultiplier, affectsMap, ignoreTransforms);

            if (config.bulletType is BulletType.Shotgun or BulletType.ShotgunDouble)
            {
                bool fired = false;
                for (int i = 0; i < config.pelletsPerShot; i++)
                {
                    Vector3 spread = UnityEngine.Random.insideUnitSphere * (config.spread * 0.5f) * Mathf.Deg2Rad;
                    fired |= FireProjectile(config, origin, (direction + spread).normalized, shooter, onHit, damageMultiplier, ignoreTransforms, affectsMap);
                }
                return fired;
            }
            return FireProjectile(config, origin, direction, shooter, onHit, damageMultiplier, ignoreTransforms, affectsMap, projectileTracerEnd);
        }

        private bool FireHitscan(BulletConfig config, Vector3 origin, Vector3 direction, Transform shooter,
            System.Action<Transform, float, Vector3> onHit, float damageMultiplier, bool affectsMap, List<Transform> ignored)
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
                    // hitscan guns with a projectile prefab get a fake bullet to look at
                    GameObject projectile = Instantiate(config.projectilePrefab, origin, Quaternion.LookRotation(pelletDirection));
                    UseHL2Tracer(config, projectile);
                    Rigidbody rb = projectile.GetComponent<Rigidbody>();
                    if (rb != null)
                    {
                        float speed = GetProjectileSpeed(config.bulletType);
                        rb.velocity = pelletDirection * speed;
                    }
                }

                RaycastHit hit;
                Vector3 endPosition = origin + pelletDirection * config.range;

                var controlledActor = shooter ? shooter.GetComponentInParent<GNPC>() : null;
                bool controlled = controlledActor && controlledActor.isBeingMindControlled;
                bool struckSurface = controlled
                    ? TracePossessedShot(origin, pelletDirection, config.range, controlledActor.transform, ignored, out hit)
                    : CastIgnoring(origin, pelletDirection, config.range, ignored, out hit);
                WaterEffects.Bullet(origin, struckSurface ? hit.point : endPosition);
                var rigInFront = affectsMap
                    ? PhysNetworking.FindPossessionPlayer(origin, pelletDirection, struckSurface ? hit.distance : config.range, .06f)
                    : null;
                if (rigInFront && !PhysNetworking.ResolvePossessionTarget(rigInFront) &&
                    PhysNetworking.DamagePlayerFromShot(controlledActor, shooter, rigInFront, config.damage * damageMultiplier))
                {
                    endPosition = rigInFront.headMesh.transform.position;
                    PlayShotBlood(null, endPosition);
                    hitSomething = true;
                }
                else if (struckSurface)
                {
                    endPosition = hit.point;
                    if (affectsMap)
                    {
                        Maps.Source.SourceEntityIO.WeaponNoise(hit.point, shooter, true);
                        Maps.Source.SourceEntityIO.WeaponHit(hit.collider, config.damage * damageMultiplier, hit.point, shooter);
                    }

                    DecalSystem.CreateBulletHole(hit, pelletDirection);
                    var surface = BulletDecals.GetSurface(hit.collider);
                    bool hitCreature = hit.collider.GetComponentInParent<GNPC>() || BulletDecals.FindPlayer(hit.collider, out _) != null;
                    bool hitMetal = surface == SurfaceType.Metal && !hitCreature;
                    if (hitMetal) SpawnRic(hit.point, Quaternion.LookRotation(-hit.normal));
                    if (!hitMetal || IsEnergyShot(config.bulletType))
                        PlayBulletImpactEffects(hit.point, hit.normal, config, false, hitCreature ? null : surface);

                    float damage = config.damage * damageMultiplier;
                    Transform hitTransform = hit.transform;
                    var hitRig = hit.collider.GetComponentInParent<VRRig>();
                    var npc = hit.collider.GetComponentInParent<GNPC>() ?? PhysNetworking.ResolvePossessionTarget(hitRig);
                    damage = Headshots.Scale(npc, damage, hit.point, pelletDirection);
                    bool remoteHit = affectsMap && !npc && PhysNetworking.DamagePlayerFromShot(controlledActor, shooter, hitRig, damage);

                    if (affectsMap && Maps.GoldSrc.GoldSrcActor.ApplyHit(hit.collider, damage, shooter ? shooter.gameObject : null))
                    {
                        hitSomething = true;
                    }
                    else if (npc != null || BulletDecals.FindPlayer(hit.collider, out _) != null)
                    {
                        if (affectsMap && npc && !GNPC.AreFriendlyAllies(controlledActor, npc) &&
                            (npc is RetroApache || PhysNetworking.IsOwnedNpcReplica(npc)))
                        {
                            npc.TakeDamage(damage, GTHealth.DamageType.Bullet, hit.point, hit.normal, GetShooterName(shooter));
                            if (npc is RetroApache) SpawnRic(hit.point, Quaternion.LookRotation(-hit.normal));
                            else PlayShotBlood(npc, hit.point);
                        }
                        else
                        {
                            if (npc && !BulletDecals.CanBleed(npc)) SpawnRic(hit.point, Quaternion.LookRotation(-hit.normal));
                            else PlayShotBlood(npc, hit.point);
                            if (remoteHit) { }
                            else if (onHit != null) onHit(hitTransform, damage, hit.point);
                            else if (affectsMap && npc && !GNPC.AreFriendlyAllies(controlledActor, npc))
                                npc.TakeDamage(damage, GTHealth.DamageType.Bullet, hit.point, hit.normal, GetShooterName(shooter));
                        }
                        hit.PlayImpactSound(ImpactSoundManager.ImpactType.ImpactBullet);
                        hitSomething = true;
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

        private readonly RaycastHit[] possessionShotHits = new RaycastHit[48];
        private static readonly RaycastHit[] shotHits = new RaycastHit[48];

        static bool CastIgnoring(Vector3 origin, Vector3 direction, float range, List<Transform> ignored, out RaycastHit nearest,
            QueryTriggerInteraction triggers = QueryTriggerInteraction.UseGlobal)
        {
            nearest = default;
            bool source = SourceCollision.Active;
            if (!source && (ignored == null || ignored.Count == 0))
                return Physics.Raycast(origin, direction, out nearest, range, Physics.DefaultRaycastLayers, triggers);
            int layers = source ? Physics.AllLayers : Physics.DefaultRaycastLayers;
            int count = Physics.RaycastNonAlloc(origin, direction, shotHits, range, layers, triggers);
            var hits = count < shotHits.Length ? shotHits : Physics.RaycastAll(origin, direction, range, layers, triggers);
            if (hits != shotHits) count = hits.Length;
            bool found = false;
            float best = range;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= best || source && !SourceCollision.Shot(hit.collider)) continue;
                bool skip = false;
                for (int j = 0; ignored != null && j < ignored.Count; j++)
                {
                    var root = ignored[j];
                    if (root && (hit.collider.transform.IsChildOf(root) || hit.collider.transform.root == root)) { skip = true; break; }
                }
                if (skip) continue;
                best = hit.distance;
                nearest = hit;
                found = true;
            }
            return found;
        }

        private bool TracePossessedShot(Vector3 origin, Vector3 direction, float distance, Transform actor,
            List<Transform> ignored, out RaycastHit nearest)
        {
            nearest = default;
            int count = Physics.RaycastNonAlloc(origin, direction, possessionShotHits, distance,
                SourceCollision.Active ? Physics.AllLayers : Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var hit = possessionShotHits[i];
                if (hit.distance >= distance || !SourceCollision.Shot(hit.collider) || !RetroPlayerTargets.IsAttackCollider(hit.collider) || hit.collider.transform.IsChildOf(actor) ||
                    ignored != null && ignored.Exists(root => root && hit.collider.transform.IsChildOf(root))) continue;
                nearest = hit;
                distance = hit.distance;
            }
            return nearest.collider;
        }

        // everyone's rig sits under the same root as you, so comparing roots says other players are you.
        internal static bool IsRemotePlayer(Transform target)
        {
            var rig = target ? target.GetComponentInParent<VRRig>() : null;
            return rig && !rig.isLocal;
        }

        internal static bool IsLocalPlayer(Transform target)
        {
            var tagger = GorillaTagger.Instance;
            return target && tagger && target.root == tagger.transform.root && !IsRemotePlayer(target);
        }

        private static void PlayShotBlood(GNPC npc, Vector3 point)
        {
            if (npc == null)
                BloodSystem.SplashBlood(point);
            else if (BulletDecals.CanBleed(npc))
                npc.OnBleedEffect(point);
        }

        private bool FireProjectile(BulletConfig config, Vector3 origin, Vector3 direction,
            Transform shooterTransform, System.Action<Transform, float, Vector3> onHit, float damageMultiplier,
            List<Transform> ignoredTransforms, bool affectsMap, Vector3? projectileTracerEnd = null)
        {
            if (config.projectilePrefab == null)
            {
                Log.Error($"No projectile prefab configured for {config.bulletType}");
                return false;
            }

            GameObject projectile = Instantiate(config.projectilePrefab, origin, Quaternion.LookRotation(direction));
            UseHL2Tracer(config, projectile);
            if (config.bulletType == BulletType.Tau && HL2FXLibrary.Ready && projectile != null)
            {
                HideProjectileVisuals(projectile);
                Vector3 tracerEnd = projectileTracerEnd ?? TauTracerEnd(origin, direction);
                HL2FXLibrary.Instance.GaussTracer(origin, tracerEnd, 6500f);
            }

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
            projComponent.AffectsMap = affectsMap;
            projComponent.Initialize(config, shooterTransform, onHit, damageMultiplier, ignoredTransforms);

            Rigidbody rb = projectile.GetComponent<Rigidbody>();
            if (rb != null)
            {
                float speed = GetProjectileSpeed(config.bulletType);
                rb.velocity = direction * speed;
            }

            return true;
        }

        private static HL2FXLibrary.TracerType? HL2TracerFor(BulletConfig config)
        {
            switch (config.bulletType)
            {
                case BulletType.GunshipMachine: return HL2FXLibrary.TracerType.Gunship;
                case BulletType.HunterChopper:
                case BulletType.Chopper: return HL2FXLibrary.TracerType.Helicopter;
                case BulletType.Airboat: return HL2FXLibrary.TracerType.Airboat;
                case BulletType.AR2:
                case BulletType.Turret: return HL2FXLibrary.TracerType.AR2;
            }
            if (config.projectilePrefab != null && config.projectilePrefab == Plugin.Instance.GunshipMachineProjectile)
                return HL2FXLibrary.TracerType.AR2;
            return null;
        }

        private static Vector3 TauTracerEnd(Vector3 origin, Vector3 direction)
        {
            const float maxDist = 8192f * HL2FXLibrary.HU;
            if (CastIgnoring(origin, direction, maxDist, null, out var hit, QueryTriggerInteraction.Ignore))
                return hit.point;
            return origin + direction * maxDist;
        }

        private static void HideProjectileVisuals(GameObject projectile)
        {
            foreach (var ps in projectile.GetComponentsInChildren<ParticleSystem>(true))
            {
                var emission = ps.emission;
                emission.enabled = false;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            foreach (var r in projectile.GetComponentsInChildren<Renderer>(true))
                r.enabled = false;
            foreach (var l in projectile.GetComponentsInChildren<Light>(true))
                l.enabled = false;
        }

        private static void UseHL2Tracer(BulletConfig config, GameObject projectile)
        {
            if (!HL2FXLibrary.Ready || projectile == null) return;
            var type = HL2TracerFor(config);
            if (type == null) return;
            HideProjectileVisuals(projectile);
            HL2FXLibrary.Instance.FollowTracer(projectile.transform, type.Value);
        }

        public float GetProjectileSpeed(BulletType bulletType)
        {
            switch (bulletType)
            {
                case BulletType.Pistol: return 195f;
                case BulletType.Shotgun:
                case BulletType.ShotgunDouble: return 195f;
                case BulletType.Defense: return 195f;
                case BulletType.Rocket: return 25f;
                case BulletType.ChainGun: return 60f;
                case BulletType.StriderCannon: return 180f;
                case BulletType.HunterFlechette: return 25f;
                case BulletType.PlasmaGunshipFlechette: return 45f;
                case BulletType.AR2:
                case BulletType.Turret: return 135f;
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

        internal static bool IsEnergyShot(BulletType type) => type is BulletType.AR2 or BulletType.Airboat or BulletType.HunterChopper;

        // only what valve gives a surface of its own. rubber and cardboard just get the hole.
        internal static void PlaySurfaceImpact(Vector3 position, Vector3 normal, SurfaceType surface, int scale = 1)
        {
            if (!HL2FXLibrary.Ready) return;
            HL2FXLibrary.Surface? kind = surface switch
            {
                SurfaceType.Wood => HL2FXLibrary.Surface.Wood,
                SurfaceType.Glass => HL2FXLibrary.Surface.Glass,
                SurfaceType.Metal => HL2FXLibrary.Surface.Metal,
                SurfaceType.Concrete or SurfaceType.Plaster or SurfaceType.Body => HL2FXLibrary.Surface.Concrete,
                _ => null
            };
            if (kind != null) HL2FXLibrary.Instance.BulletImpact(position, normal, kind.Value, scale);
        }

        internal void PlayBulletImpactEffects(Vector3 position, Vector3 normal, BulletConfig config, bool didHitTarget, SurfaceType? surface = null)
        {
            if (HL2FXLibrary.Ready && config != null)
            {
                bool metal = surface == SurfaceType.Metal;
                if (surface != null && !metal && config.shotType != ShotType.Laser && config.bulletType is not
                    (BulletType.Rocket or BulletType.HunterFlechette or BulletType.PlasmaGunshipFlechette or BulletType.StriderCannon or BulletType.Tau))
                    PlaySurfaceImpact(position, normal, surface.Value);
                if (IsEnergyShot(config.bulletType) && !didHitTarget)
                {
                    if (config.bulletType == BulletType.AR2) HL2FXLibrary.Instance.AR2Impact(position, normal);
                    else HL2FXLibrary.Instance.AirboatGunImpact(position, normal, metal || config.bulletType == BulletType.Airboat);
                    return;
                }
            }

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
                if (HL2FXLibrary.Ready && config.impactEffectPrefab == Plugin.Instance.GunshipMachineProjectile_Hit)
                {
                    // offset the position from its normal
                    Vector3 offsetPosition = position + (normal.normalized * 0.01f);

                    HL2FXLibrary.Instance.EnergySplash(offsetPosition, normal);
                    return;
                }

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
            if (shooter.TryGetComponent<VRRig>(out var rig)) return rig.playerNameVisible;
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
                Log.Error($"No configuration found for bullet type: {bulletType}");
                return null;
            }

            if (config.shotType != ShotType.Laser)
            {
                Log.Error("Tried to fire a laser with a non-laser bullet config.");
                return null;
            }

            if (shooterTransform)
                PhysNetworking.PublishPossessionShot(shooterTransform.GetComponentInParent<GNPC>(), bulletType, shootOrigin,
                    (targetPosition - shootOrigin).normalized, damageMultiplier);
            return CreateLaser(config, shootOrigin, targetPosition, shooterTransform, onHit, damageMultiplier, ignoreTransforms, true);
        }

        private LaserController CreateLaser(BulletConfig config, Vector3 shootOrigin, Vector3 targetPosition, Transform shooterTransform,
            System.Action<Transform, float, Vector3> onHit, float damageMultiplier, List<Transform> ignoreTransforms, bool affectsMap)
        {
            var laserGO = config.laserPrefab != null
                ? Instantiate(config.laserPrefab, Vector3.zero, Quaternion.identity)
                : new GameObject("LaserBeam");

            LaserController controller = laserGO.GetComponent<LaserController>();
            if (controller == null)
                controller = laserGO.AddComponent<LaserController>();

            controller.AffectsMap = affectsMap;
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
        internal bool AffectsMap = true;
        private BulletConfig config;
        private Transform shooterTransform;
        private GNPC shooterNpc;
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
        public Rigidbody[] bodiesWeNeedToTrack;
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
                // the shooter must not turn its own bullet into a trigger, those skip through targets at this speed
                if (npc == null || npc == shooterNpc) continue;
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
                    Log.Error($"ShootLibraryProjectile: Error updating cached velocities and positions: {e.Message}");
                }
            }
        }

        private static readonly RaycastHit[] sweepHits = new RaycastHit[64];

        // bullets cover metres per step and other players are triggers, so look ahead instead of waiting for physics to notice.
        private void FixedUpdate()
        {
            if (config == null || hasExploded || didAlreadyHitFlechette || !TryGetComponent<Rigidbody>(out var body) || body.isKinematic) return;
            Vector3 velocity = body.linearVelocity, from = body.position;
            float distance = velocity.magnitude * Time.fixedDeltaTime;
            if (distance < .0001f) return;
            Vector3 direction = velocity.normalized;

            bool source = SourceCollision.Active;
            int layers = source ? Physics.AllLayers : Physics.DefaultRaycastLayers;
            int count = Physics.RaycastNonAlloc(from, direction, sweepHits, distance, layers, QueryTriggerInteraction.Collide);
            var hits = count < sweepHits.Length ? sweepHits : Physics.RaycastAll(from, direction, distance, layers, QueryTriggerInteraction.Collide);
            if (hits != sweepHits) count = hits.Length;
            RaycastHit nearest = default;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= distance || !CanStrike(hit.collider, source)) continue;
                nearest = hit;
                distance = hit.distance;
            }

            WaterEffects.Bullet(from, from + direction * distance, config.bulletType is BulletType.Shotgun or BulletType.ShotgunDouble ? 3f : 4f,
                config.bulletType is BulletType.Shotgun or BulletType.ShotgunDouble ? 6f : 8f);

            var rig = AffectsMap ? PhysNetworking.FindPossessionPlayer(from, direction, distance, 0f) : null;
            if (rig && !PassesThrough(rig.headMesh.transform))
            {
                float along = Vector3.Dot(rig.headMesh.transform.position - from, direction);
                HandleCollision(rig.headMesh.transform, from + direction * Mathf.Clamp(along, 0f, distance), -direction);
                return;
            }
            if (!nearest.collider) return;

            var pushed = nearest.rigidbody;
            if (pushed && !pushed.isKinematic && !nearest.collider.GetComponentInParent<GNPC>() &&
                BulletDecals.FindPlayer(nearest.collider, out _) == null)
                pushed.AddForceAtPosition(velocity * body.mass, nearest.point, ForceMode.Impulse);
            transform.position = nearest.point;
            HandleCollision(nearest.collider.GetComponentInParent<GNPC>() ? nearest.collider.transform : nearest.transform,
                nearest.point, nearest.normal, nearest.collider);
        }

        private bool CanStrike(Collider other, bool source)
        {
            if (!other || other == thisCollider || !RetroPlayerTargets.IsAttackCollider(other) || source && !SourceCollision.Shot(other) ||
                thisCollider && Physics.GetIgnoreCollision(thisCollider, other) || PassesThrough(other.transform)) return false;
            var npc = other.GetComponentInParent<GNPC>();
            if (npc) return !GNPC.AreFriendlyAllies(shooterNpc, npc);
            return ShootLibrary.IsRemotePlayer(other.transform) || !Physics.GetIgnoreLayerCollision(gameObject.layer, other.gameObject.layer);
        }

        private bool PassesThrough(Transform target)
        {
            bool remote = ShootLibrary.IsRemotePlayer(target);
            for (int i = 0; i < ignoredTransforms.Count; i++)
            {
                Transform ignored = ignoredTransforms[i];
                if (ignored && (target.IsChildOf(ignored) || !remote && (ignored.IsChildOf(target) || target.root == ignored.root))) return true;
            }
            if (shooterTransform && (target.IsChildOf(shooterTransform) || !remote &&
                !shooterTransform.TryGetComponent<VRRig>(out _) && target.root == shooterTransform.root)) return true;
            return target.GetComponent<ShootLibraryProjectile>() || !remote && target.gameObject.layer == LayerMask.NameToLayer("Gorilla Trigger");
        }

        // Destroy waits for the end of the frame, and until then a live collider still shoves whatever it hit.
        private void Spend()
        {
            hasExploded = true;
            if (thisCollider) thisCollider.enabled = false;
            if (TryGetComponent<Rigidbody>(out var body)) body.isKinematic = true;
        }

        private void IgnoreHierarchy(Transform root)
        {
            using (UnityEngine.Pool.ListPool<Collider>.Get(out var colliders))
            {
                root.GetComponentsInChildren(colliders);
                foreach (var other in colliders)
                    if (other != thisCollider) Physics.IgnoreCollision(thisCollider, other);
            }
        }

        public void HandleWoosh()
        {
            // dot product
            float closenessToLeft = Vector3.Dot((transform.position - GTPlayer.Instance.headCollider.transform.position).normalized, -GTPlayer.Instance.headCollider.transform.right);
            float closenessToRight = Vector3.Dot((transform.position - GTPlayer.Instance.headCollider.transform.position).normalized, GTPlayer.Instance.headCollider.transform.right);
            float pan = Mathf.Clamp(closenessToRight - closenessToLeft, -1f, 1f);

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
            Log.Info($"Played whoosh sound for projectile at {transform.position}");
        }

        public void Initialize(BulletConfig config, Transform shooter,
            System.Action<Transform, float, Vector3> onHit, float damageMultiplier, List<Transform> ignoredTransforms)
        {
            this.config = config;
            this.shooterTransform = shooter;
            shooterNpc = shooter ? shooter.GetComponentInParent<GNPC>() : null;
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
                Log.Error("ShootLibraryProjectile: No Collider found on projectile GameObject.");
                return;
            }

            try
            {
                // sweep the nulls out of ignoredTransforms
                for (int i = 0; i < this.ignoredTransforms.Count; i++)
                {
                    if (this.ignoredTransforms[i] == null)
                    {
                        this.ignoredTransforms.RemoveAt(i);
                        i--;
                        continue;
                    }
                    IgnoreHierarchy(this.ignoredTransforms[i]);
                }

                if (shooterTransform != null && shooterTransform.TryGetComponent<VRRig>(out var firingRig))
                {
                    using (UnityEngine.Pool.ListPool<Collider>.Get(out var shooterColliders))
                    {
                        firingRig.GetComponentsInChildren(shooterColliders);
                        foreach (var shooterCollider in shooterColliders)
                            Physics.IgnoreCollision(thisCollider, shooterCollider);
                    }
                }
                else if (shooterTransform != null)
                {
                    // hitboxes sit deep in the skeleton, and any one left solid deflects the bullet at the muzzle
                    IgnoreHierarchy(shooterNpc ? shooterNpc.transform : shooterTransform);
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
                Log.Error($"ShootLibraryProjectile: Error setting up collision ignores: {e.Message}");
            }

            if (config.bulletType == BulletType.HunterFlechette) StartFlechetteTrail();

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

        private Maps.Source.SourceParticleEffect flechetteTrail;

        // CHunterFlechette::CreateSprites. the bright one is for shots at a strider buster.
        private void StartFlechetteTrail()
        {
            bool bright = false;
            foreach (var buster in StriderBuster.AllStriderBusters)
                if (buster && Vector3.Angle(transform.forward, buster.transform.position - transform.position) < 5f) bright = true;
            flechetteTrail = SourceEffects.Attach(bright ? "hunter_flechette_trail_striderbuster" : "hunter_flechette_trail", transform);
            if (flechetteTrail == null) return;
            SourceEffects.Mute(gameObject);
            foreach (var line in GetComponentsInChildren<TrailRenderer>()) line.enabled = false;
        }

        public void FlechetteBehaviourHit(Transform whatWeHit)
        {
            // hit nobody, tragic
            this.GetComponent<Rigidbody>().isKinematic = true;
            if (whatWeHit && whatWeHit.GetComponentInParent<GNPC>()) flechetteTrail?.Stop();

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
                    var explosions = ExplosionLibrary.Instance;
                    var blast = explosions.GetExplosionData(config.bulletType == BulletType.HunterFlechette ? "Flechette" : "GFlech");
                    explosions.Explode(blast, transform.position, shooterTransform ? shooterTransform.GetComponentInParent<GNPC>() : null);
                    Destroy(gameObject, 0.001f);
                });
            });
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!RetroPlayerTargets.IsAttackCollider(other)) return;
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

        // 316 lines of what happens when a bullet touches something. every line was a separate bug report. scared of it, bark bark bark
        private void HandleCollision(Transform hitTransform, Vector3 hitPoint, Vector3 hitNormal, Collider hitCollider = null)
        {
            if (hasExploded) return;

            Log.Info($"Projectile of type {config.bulletType} hit {hitTransform.name} at {hitPoint}");

            if(didAlreadyHitFlechette)
            {
                return;
            }

            if (PassesThrough(hitTransform)) return;

            if (hitCollider == null) hitCollider = hitTransform.GetComponent<Collider>();
            var surfaceType = BulletDecals.GetSurface(hitCollider);
            if (hitCollider != null)
                DecalSystem.CreateShotMarks(hitCollider, hitPoint, hitNormal, launchDirection, transform, surfaceType);
            var struckNpc = hitCollider != null ? hitCollider.GetComponentInParent<GNPC>() : hitTransform.GetComponentInParent<GNPC>();
            if (GNPC.AreFriendlyAllies(shooterNpc, struckNpc)) return;
            bool struckNpcBleeds = struckNpc != null && BulletDecals.CanBleed(struckNpc);
            var hitRig = hitTransform.GetComponentInParent<VRRig>();
            if (struckNpc == null && (hitRig || BulletDecals.FindPlayer(hitCollider, out _) != null))
                BloodSystem.SplashBlood(hitPoint);

            if (!AffectsMap)
            {
                Spend();
                if (ShootLibrary.IsLocalPlayer(hitTransform) && cachedVelocitiesPreHit is { Length: > 0 })
                    GTPlayer.Instance.SetVelocity(cachedVelocitiesPreHit[0]);
                Destroy(gameObject);
                return;
            }
            Maps.Source.SourceEntityIO.WeaponNoise(hitPoint, shooterTransform, true);
            float damage = config.damage * damageMultiplier;
            if (config.bulletType != BulletType.Rocket) damage = Headshots.Scale(struckNpc, damage, hitPoint, launchDirection);
            Maps.Source.SourceEntityIO.WeaponHit(hitCollider, damage, hitPoint, shooterTransform);
            if (!struckNpc && (PhysNetworking.ResolvePossessionTarget(hitRig) is GNPC possessed &&
                PhysNetworking.RouteDamageToPossession(possessed, damage, GTHealth.DamageType.Bullet) ||
                PhysNetworking.DamagePlayerFromShot(shooterNpc, shooterTransform, hitRig, damage)))
            {
                Spend();
                Destroy(gameObject);
                return;
            }

            if (config.bulletType == BulletType.Rocket)
            {
                HandleExplosion(hitPoint, damage);
            }
            else
            {
                if (AffectsMap) Maps.GoldSrc.GoldSrcActor.ApplyHit(hitCollider, damage, shooterTransform ? shooterTransform.gameObject : null);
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
                Log.Info($"Hit Geneworm Eye for {damage} damage");
                CreateBulletHole(hit, true);
                return;
            }
            if (hitObject.TryGetComponent<Geneworm.GenewormOrb>(out Geneworm.GenewormOrb orbit))
            {
                orbit.TakeDamage(damage);
                Log.Info($"Hit Geneworm Orbit for {damage} damage");
                CreateBulletHole(hit, true);
                return;
            }
            if (hitObject.TryGetComponent<Geneworm>(out Geneworm geneworm))
            {
                return;
            }
            */

            bool sticks = config.bulletType is BulletType.HunterFlechette or BulletType.PlasmaGunshipFlechette;
            Vector3 flightVelocity = TryGetComponent<Rigidbody>(out var flight) ? flight.linearVelocity : Vector3.zero;
            if (!sticks) Spend();

            if(hitTransform.TryGetComponent<ClassicGeneworm.GenewormEye>(out ClassicGeneworm.GenewormEye eye))
            {
                eye.TakeDamage(damage);
                didDamageSomeone = true;
            }
            if(hitTransform.TryGetComponent<ClassicGeneworm.GenewormOrb>(out ClassicGeneworm.GenewormOrb orbit))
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

            Transform struckPart = hitCollider ? hitCollider.transform : hitTransform;
            StriderBuster[] busters = StriderBuster.AllStriderBusters.ToArray();
            for(int i = 0; i < busters.Length; i++)
            {
                StriderBuster buster = busters[i];
                if (buster == null) continue;
                if (struckPart.IsChildOf(buster.transform))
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
                Destroy(gameObject);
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
                // rockets splash, everything else only hurts what it touched.
                if (npc != null && (npc == struckNpc || config.bulletType == BulletType.Rocket))
                {
                    if (GNPC.AreFriendlyAllies(shooterNpc, npc))
                    {
                        continue;
                    }
                    if(ignoredTransforms.Contains(npc.transform))
                    {
                        continue;
                    }
                    if(ignoredTransforms.Contains(npc.transform.root))
                    {
                        continue;
                    }
                    if(npc is Tentacle || npc.TryGetComponent<ClassicGeneworm>(out ClassicGeneworm geneworm))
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
                    if (npc is RetroApache apache)
                    {
                        if (npc == struckNpc && config.bulletType != BulletType.Rocket)
                        {
                            apache.TakeDamage(damage, GTHealth.DamageType.Bullet, hitPoint, hitNormal, GetShooterName(shooterTransform));
                            SpawnRic(hitPoint, Quaternion.LookRotation(-hitNormal));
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
                    if (npc != struckNpc && Vector3.Distance(npc.transform.position, hitPoint) > 2.5f) continue;

                    if (npc.GetComponent<Rigidbody>() != null)
                    {
                        npc.GetComponent<Rigidbody>().linearVelocity = Vector3.zero; // hold them still when a rocket lands or they fly off and you never hit them again
                    }

                    if (!npc.fizzleWhenDead && config.bulletType == BulletType.HunterFlechette)
                    {
                        npc.fizzleWhenDead = true;
                        npc.fizzleVelocity = -flightVelocity * 0.5f;
                    }
                    bool struck = npc == struckNpc;
                    if (!npc.DeflectProjectiles() || config.bulletType == BulletType.Airboat || hitTransform.name == "Bone03" || hitTransform.root.GetComponent<ManHack>() != null)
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
            if (ShootLibrary.IsLocalPlayer(hitTransform) && !ShootLibrary.IsLocalPlayer(shooterTransform))
            {
                GTHealth.Instance.DamageFromShot(damage, ShootLibrary.GetShooterName(shooterTransform));
                didDamageSomeone = true;
                Vector3 cachedVel = cachedVelocitiesPreHit[0];
                GTPlayer.Instance.SetVelocity(cachedVel);
            }
            // ric effect and stuff
            if(!didDamageSomeone)
            {
                Quaternion ricRotation = Quaternion.LookRotation(-hitNormal);
                bool hitCreature = struckNpc || hitRig || BulletDecals.FindPlayer(hitCollider, out _) != null;
                if (surfaceType == SurfaceType.Metal)
                {
                    SpawnRic(hitPoint, ricRotation);
                }
                if (surfaceType != SurfaceType.Metal || ShootLibrary.IsEnergyShot(config.bulletType))
                {
                    ShootLibrary.Instance.PlayBulletImpactEffects(hitPoint, hitNormal, config, didDamageSomeone, hitCreature ? null : surfaceType);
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
            var shooter = shooterTransform ? shooterTransform.GetComponentInParent<GNPC>() : null;
            if (shooter && shooter.isBeingMindControlled)
            {
                foreach (var head in RetroPlayerTargets.RemoteHeads())
                {
                    float amount = damage * Mathf.Clamp01(1f - Vector3.Distance(explosionPoint, head.position) / explosionRadius);
                    if (amount > 0f && (!ExplosionLibrary.Instance ||
                        ExplosionLibrary.Instance.CanExplosionAffectTarget(explosionPoint, head.position, new[] { head })))
                        RetroPlayerTargets.DamageRemote(head, amount, shooter.name, shooter, GTHealth.DamageType.Blast);
                }
            }

            Collider[] hits = Physics.OverlapSphere(explosionPoint, explosionRadius);
            var tentacleDamage = new Dictionary<Tentacle, float>();
            foreach (var hit in hits)
            {
                if (AffectsMap)
                {
                    float distanceToSurface = Vector3.Distance(explosionPoint, hit.ClosestPoint(explosionPoint));
                    float mapDamage = damage * Mathf.Clamp01(1f - distanceToSurface / explosionRadius);
                    Maps.GoldSrc.GoldSrcActor.ApplyHit(hit, mapDamage, shooterTransform ? shooterTransform.gameObject : null);
                }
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
