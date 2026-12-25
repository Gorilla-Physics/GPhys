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
using GPhys.Types;
using GPhys.Types.Objects;
using GPhys.Types.Objects.Healers;
using TMPro;
using UnityEngine;

namespace GPhys
{
    public partial class Plugin
    {
        public GameObject SpawnDisplacerCannon(Transform parent = null)
        {
            GameObject obj = GameObject.Instantiate(displacerCannonObject);

            DisplacerCannon cann = obj.AddComponent<DisplacerCannon>();
            cann.holdable = obj.AddComponent<GPhysHoldable>();
            cann.shootSound = displacerCannonAudioClips["displacer_self"];
            cann.chargeSound = displacerCannonAudioClips["displacer_spin"];
            cann.audioSource = obj.AddEmitter();
            cann.animator = obj.GetComponentInChildren<Animator>();
            cann.shoot = DisplacerCannon.FindBone("Launch", obj.transform).GetComponent<ParticleSystem>();
            cann.charge = DisplacerCannon.FindBone("Charge", obj.transform).GetComponent<ParticleSystem>();
            cann.displacerCannonProjectilePrefab = displacerCannonProjectilePrefab;
            cann.gameObject.layer = 18;
            DisplacerCannon.displacerCannonBoomPrefab = displacerCannonBoomPrefab;
            cann.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = cann.transform.FindBone("HoldPoint")
                }
            }, parent);
            cann.Init();

            return obj;
        }
        public GameObject SpawnGravGun(Transform parent = null)
        {
            GameObject physGun = Instantiate(GravGunPrefab);
            if (physGun == null)
            {
                Log.Error("Failed to instantiate Phys Gun.");
                return null;
            }
            physGun.AddComponent<GravGun>();
            physGun.AddComponent<GPhysHoldable>();
            physGun.GetComponent<GravGun>().sfxSource = physGun.GetComponent<AudioSource>();
            Log.Info("Spawned Grav Gun");
            physGun.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = physGun.transform.FindBone("HoldPointHEV")
                }
            }, parent);
            return physGun;
        }

        public GameObject SpawnPhysGun(Transform parent = null)
        {
            GameObject physGun = Instantiate(PhysGunPrefab);
            if (physGun == null)
            {
                Log.Error("Failed to instantiate Phys Gun.");
                return null;
            }
            physGun.AddComponent<PhysGun>();
            physGun.GetComponent<PhysGun>().gunPoint = physGun.transform.GetChild(1);
            physGun.GetComponent<PhysGun>().lineRenderer =
                physGun.GetComponentInChildren<LineRenderer>();
            physGun.AddComponent<GPhysHoldable>();
            physGun.GetComponent<PhysGun>().sfxSource = physGun.GetComponent<AudioSource>();
            AudioSource source = physGun.GetComponent<PhysGun>().loopsfxSource =
                physGun.AddEmitter();
            source.clip = PhysGunSFX[8];
            source.loop = true;
            physGun.GetComponent<PhysGun>().launchParticles = physGun
                .transform.GetChild(1)
                .GetChild(0)
                .GetChild(0)
                .gameObject.GetComponent<ParticleSystem>();
            physGun.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = physGun.transform.FindBone("HoldPoint")
                }
            }, parent);
            return physGun;
        }

        public GameObject SpawnStasisCannon(Transform parent = null)
        {
            GameObject stasisCann = Instantiate(StasisCannonPrefab);
            if (stasisCann == null)
            {
                Log.Error("Failed to instantiate Stasis Cannon Gun Thingy.");
                return null;
            }
            stasisCann.AddComponent<StasisCannon>();
            stasisCann.GetComponent<StasisCannon>().gunPoint = stasisCann.transform.GetChild(1);
            stasisCann.GetComponent<StasisCannon>().lineRenderer =
                stasisCann.GetComponentInChildren<LineRenderer>();
            stasisCann.AddComponent<GPhysHoldable>();
            stasisCann.GetComponent<StasisCannon>().sfxSource =
                stasisCann.GetComponent<AudioSource>();
            stasisCann.GetComponent<StasisCannon>().freezeParticles = stasisCann
                .transform.GetChild(1)
                .GetChild(0)
                .GetChild(0)
                .gameObject.GetComponent<ParticleSystem>();
            stasisCann.GetComponent<StasisCannon>().unfreezeParticles = stasisCann
                .transform.GetChild(1)
                .GetChild(0)
                .GetChild(0)
                .gameObject.GetComponent<ParticleSystem>();

            stasisCann.GetComponent<StasisCannon>().freeze = Stasis_Freeze;
            stasisCann.GetComponent<StasisCannon>().unfreeze = Stasis_Unfreeze;
            stasisCann.GetComponent<StasisCannon>().grab = Stasis_Grab;

            stasisCann.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = stasisCann.transform.FindBone("HoldPoint")
                }
            }, parent);

            return stasisCann;
        }

        public GameObject SpawnBugbait(Transform parent = null)
        {
            GameObject bugbait = Instantiate(PrecacheAsset<GameObject>("Bugbait_P"));
            if (bugbait == null)
            {
                Log.Error("Failed to instantiate");
                return null;
            }
            bugbait.AddComponent<GPhysHoldable>();
            bugbait.AddComponent<Bugbait>();
            bugbait.GetComponent<Bugbait>().devHoldable = bugbait.GetComponent<GPhysHoldable>();
            bugbait.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = bugbait.transform.FindBone("HoldPoint")
                }
            }, parent);

            return bugbait;
        }

        public GameObject getRocketLauncherPrefab(RocketType type)
        {
            switch (type)
            {
                case RocketType.Normal:
                    return RocketLauncherPrefab;

                case RocketType.Mortar:
                    return CumLauncherPrefab;
            }
            return RocketLauncherPrefab;
        }

        public GameObject SpawnRocketLauncher(Transform parent = null)
        {
            if (RocketLauncherPrefab == null)
            {
                Log.Error("Rocket Launcher prefab is null. Cannot spawn Rocket Launcher.");
                return null;
            }
            GameObject rocketLauncher = Instantiate(RocketLauncherPrefab);
            if (rocketLauncher == null)
            {
                Log.Error("Failed to instantiate Rocket Launcher.");
                return null;
            }
            var comp = rocketLauncher.AddComponent<RocketLauncher>();
            comp.shootPoint = rocketLauncher.transform.FindBone("muzzle");
            if (comp.shootPoint == null) comp.shootPoint = rocketLauncher.transform;
            comp.launchPoint = comp.shootPoint;
            comp.rocketType = RocketType.Normal;
            comp.rocketPrefab = RocketProjectilePrefab;
            comp.audioSource = rocketLauncher.GetComponent<AudioSource>();
            if (comp.audioSource == null) comp.audioSource = rocketLauncher.AddComponent<AudioSource>();
            comp.sfxSource = comp.audioSource;
            comp.launchParticles = null;
            comp.launchFireClip = RocketLauncherSounds != null && RocketLauncherSounds.Length > 0 ? RocketLauncherSounds[0] : null;
            comp.rocketExplode = RocketLauncherSounds != null && RocketLauncherSounds.Length > 1 ? RocketLauncherSounds[1] : null;
            rocketLauncher.AddComponent<GPhysHoldable>();
            rocketLauncher.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = rocketLauncher.transform.FindBone("HoldPoint")
                }
            }, parent);
            Log.Info("Spawned Rocket Launcher");
            return rocketLauncher;
        }

        public GameObject SpawnShotgun(Transform parent = null)
        {
            GameObject obj = Instantiate(ShotgunPrefab);
            if (obj == null) { Log.Error("Failed to instantiate Shotgun."); return null; }
            var comp = obj.AddComponent<Shotgun>();
            comp.shootPoint = obj.transform.FindBone("muzzle");
            if (comp.shootPoint == null) comp.shootPoint = obj.transform;
            comp.audioSource = obj.GetComponent<AudioSource>();
            if (comp.audioSource == null) comp.audioSource = obj.AddComponent<AudioSource>();
            comp.bulletHolePrefab = BulletHolePrefab;
            comp.bulletHoleBloodPrefab = BulletHoleBloodPrefab;
            obj.AddComponent<GPhysHoldable>();
            obj.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() { point = obj.transform.FindBone("HoldPoint") }
            }, parent);
            Log.Info("Spawned Shotgun");
            return obj;
        }

        public GameObject SpawnRevolver(Transform parent = null)
        {
            GameObject obj = Instantiate(RevolverPrefab);
            if (obj == null) { Log.Error("Failed to instantiate Revolver."); return null; }
            var comp = obj.AddComponent<Revolver>();
            comp.shootPoint = obj.transform.FindBone("muzzle");
            if (comp.shootPoint == null) comp.shootPoint = obj.transform;
            comp.audioSource = obj.GetComponent<AudioSource>();
            if (comp.audioSource == null) comp.audioSource = obj.AddComponent<AudioSource>();
            comp.bulletHolePrefab = BulletHolePrefab;
            comp.bulletHoleBloodPrefab = BulletHoleBloodPrefab;
            obj.AddComponent<GPhysHoldable>();
            obj.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() { point = obj.transform.FindBone("HoldPoint") }
            }, parent);
            Log.Info("Spawned 357");
            return obj;
        }

        public GameObject SpawnSniperRifle(Transform parent = null)
        {
            if (!SniperRiflePrefab) { Log.Error("no sniper rifle in the bundle, it needs a newer one."); return null; }
            GameObject obj = Instantiate(SniperRiflePrefab);
            var comp = obj.AddComponent<SniperRifle>();
            comp.shootPoint = obj.transform.FindBone("muzzle");
            comp.audioSource = obj.AddEmitter();
            comp.bulletHolePrefab = BulletHolePrefab;
            comp.bulletHoleBloodPrefab = BulletHoleBloodPrefab;
            obj.AddComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() { point = obj.transform.FindBone("HoldPoint") }
            }, parent);
            Log.Info("Spawned Sniper Rifle");
            return obj;
        }

        public GameObject SpawnCrossbow(Transform parent = null)
        {
            GameObject obj = Instantiate(CrossbowPrefab);
            if (obj == null) { Log.Error("Failed to instantiate Crossbow."); return null; }
            var comp = obj.AddComponent<GPhys.Types.Objects.Crossbow>();
            comp.shootPoint = obj.transform.FindBone("muzzle");
            if (comp.shootPoint == null) comp.shootPoint = obj.transform;
            comp.audioSource = obj.GetComponent<AudioSource>();
            if (comp.audioSource == null) comp.audioSource = obj.AddComponent<AudioSource>();
            comp.bulletHolePrefab = BulletHolePrefab;
            comp.bulletHoleBloodPrefab = BulletHoleBloodPrefab;
            obj.AddComponent<GPhysHoldable>();
            obj.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() { point = obj.transform.FindBone("HoldPoint") }
            }, parent);
            Log.Info("Spawned Crossbow");
            return obj;
        }

        public ToolGun SpawnToolGun(Transform parent = null)
        {
            GameObject toolGun = Instantiate(ToolGunPrefab);
            if (toolGun == null)
            {
                Log.Error("Failed to instantiate Tool Gun.");
                return null;
            }
            toolGun.AddComponent<ToolGun>();
            toolGun.GetComponent<ToolGun>().gunPoint = toolGun.transform.GetChild(1);
            toolGun.GetComponent<ToolGun>().lineRenderer =
                toolGun.GetComponentInChildren<LineRenderer>();
            toolGun.AddComponent<GPhysHoldable>();
            toolGun.GetComponent<ToolGun>().sfxSource = toolGun.GetComponent<AudioSource>();
            toolGun.GetComponent<ToolGun>().spawnParticle = toolGun
                .transform.GetChild(1)
                .GetChild(0)
                .GetChild(0)
                .gameObject.GetComponent<ParticleSystem>();
            toolGun.GetComponent<ToolGun>().objectTypeText =
                toolGun.GetComponentInChildren<TextMeshProUGUI>();
            Log.Info("Spawned Tool Gun");

            toolGun.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = toolGun.transform.FindBone("HoldPoint")
                }
            }, parent);

            return toolGun.GetComponent<ToolGun>();
        }

        public CombineBall SpawnCombineBall(Vector3 positon, Quaternion rotation, Vector3 velocity) =>
            SpawnCombineBall(positon, rotation, velocity, tracked: true);

        internal CombineBall SpawnCombineBall(Vector3 positon, Quaternion rotation, Vector3 velocity, bool tracked, bool cosmetic = false)
        {
            if (CombineBallPrefab == null)
            {
                Log.Error("Combine Ball prefab is null. Cannot spawn Combine Ball.");
                return null;
            }
            GameObject ballObj = Instantiate(CombineBallPrefab, positon, rotation);
            if (ballObj == null)
            {
                Log.Error("Failed to instantiate Combine Ball.");
                return null;
            }
            CombineBall ball = ballObj.AddComponent<CombineBall>();
            ball.rb = ballObj.GetComponent<Rigidbody>();
            if (cosmetic) ball.StartCosmetic(velocity);
            else if (velocity != Vector3.zero)
            {
                ball.lifetime = 2f; // sk_weapon_ar2_alt_fire_duration
                ball.Launch(velocity, velocity.magnitude);
            }
            else
            {
                Vector3 randomDir = new Vector3(
                    UnityEngine.Random.Range(-1f, 1f),
                    UnityEngine.Random.Range(-1f, 1f),
                    UnityEngine.Random.Range(-1f, 1f)
                ).normalized;
                ball.Launch(randomDir, 4f);
            }
            ball.slip = CombineBall.cbslip;
            ball.kill = CombineBall.cbkill;
            ball.hit = CombineBall.cbhit;
            if (tracked) createdObjects.Add(ballObj);
            return ball;
        }

        public NPCPistol SpawnNPCPistol(Transform parent, GNPC owner)
        {
            if (NPCPistolPrefab == null)
            {
                Log.Error("NPC Pistol prefab is null. Cannot spawn NPC Pistol.");
                return null;
            }
            GameObject pistolObj = Instantiate(NPCPistolPrefab, parent);
            pistolObj.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (pistolObj == null)
            {
                Log.Error("Failed to instantiate NPC Pistol.");
                return null;
            }
            NPCPistol pistol = pistolObj.AddComponent<NPCPistol>();
            pistol.shootPoint = pistolObj.transform.FindBone("ShootPoint");
            pistol.audioSource = pistolObj.GetComponent<AudioSource>();
            pistol.muzzleFlash = pistolObj.transform.FindBone("ShootPoint").GetComponentInChildren<ParticleSystem>(); ;
            pistol.owner = owner;
            pistol.shootSounds = (AudioClip[])PistolshootSounds.Clone();
            pistol.emptyClickSounds = (AudioClip[])PistolreloadSounds.Clone();
            return pistol;
        }

        public SomethingThatsAgainstStriders SpawnStriderBuster(Vector3 position, Quaternion rotation)
        {
            if (StriderBusterPrefab == null)
            {
                Log.Error("Strider Buster prefab is null. Cannot spawn Strider Buster.");
                return null;
            }
            GameObject obj = Instantiate(StriderBusterPrefab, position, rotation);
            if (obj == null)
            {
                Log.Error("Failed to instantiate Strider Buster.");
                return null;
            }
            StriderBuster striderBuster = obj.AddComponent<StriderBuster>();
            createdObjects.Add(obj);
            return (SomethingThatsAgainstStriders)striderBuster;
        }
        public GameObject SpawnAR2(Transform parent = null)
        {
            GameObject ar2 = Instantiate(AR2Prefab);
            if (ar2 == null)
            {
                Log.Error("Failed to instantiate AR2.");
                return null;
            }
            var comp = ar2.AddComponent<AR2>();
            comp.shootPoint = ar2.transform.FindBone("muzzle");
            if (comp.shootPoint == null) comp.shootPoint = ar2.transform;
            comp.audioSource = ar2.GetComponent<AudioSource>();
            if (comp.audioSource == null) comp.audioSource = ar2.AddComponent<AudioSource>();
            comp.ar2AltFireSound = AR2.AltFireSound;
            comp.ar2Charge = AR2.Charge;
            comp.bulletHolePrefab = BulletHolePrefab;
            comp.bulletHoleBloodPrefab = BulletHoleBloodPrefab;
            ar2.AddComponent<GPhysHoldable>();
            ar2.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = ar2.transform.FindBone("HoldPoint")
                }
            }, parent);
            Log.Info("Spawned AR2");
            return ar2;
        }

        public GameObject SpawnSMG(Transform parent = null)
        {
            GameObject smg = Instantiate(SMGPrefab);
            if (smg == null)
            {
                Log.Error("Failed to instantiate SMG.");
                return null;
            }
            var comp = smg.AddComponent<SMG>();
            comp.shootPoint = smg.transform.FindBone("muzzle");
            if (comp.shootPoint == null) comp.shootPoint = smg.transform;
            comp.grenPoint = smg.transform.FindBone("muzzle2");
            if (comp.grenPoint == null) comp.grenPoint = comp.shootPoint;
            comp.audioSource = smg.GetComponent<AudioSource>();
            if (comp.audioSource == null) comp.audioSource = smg.AddComponent<AudioSource>();
            comp.smgGrenadeShotSound = SMG.GrenadeShotSound;
            comp.bulletHolePrefab = BulletHolePrefab;
            comp.bulletHoleBloodPrefab = BulletHoleBloodPrefab;
            smg.AddComponent<GPhysHoldable>();
            smg.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = smg.transform.FindBone("HoldPoint")
                }
            }, parent);
            Log.Info("Spawned SMG");
            return smg;
        }

        public GameObject SpawnPistol(Transform parent = null)
        {
            GameObject pistol = Instantiate(PistolPrefab);
            if (pistol == null)
            {
                Log.Error("Failed to instantiate Pistol.");
                return null;
            }
            var comp = pistol.AddComponent<Pistol>();
            comp.shootPoint = pistol.transform.FindBone("muzzle");
            if (comp.shootPoint == null) comp.shootPoint = pistol.transform;
            comp.audioSource = pistol.GetComponent<AudioSource>();
            if (comp.audioSource == null) comp.audioSource = pistol.AddComponent<AudioSource>();
            comp.shootSounds = (AudioClip[])PistolshootSounds.Clone();
            comp.reloadSounds = (AudioClip[])PistolreloadSounds.Clone();
            comp.emptyClickSounds = (AudioClip[])Pistol.EmptyClickSounds.Clone();
            comp.bulletHolePrefab = BulletHolePrefab;
            comp.bulletHoleBloodPrefab = BulletHoleBloodPrefab;
            pistol.AddComponent<GPhysHoldable>();
            pistol.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = pistol.transform.FindBone("HoldPoint")
                }
            }, parent);
            Log.Info("Spawned Pistol");
            return pistol;
        }

        public GameObject SpawnBattery(Vector3 positon, Quaternion rotation)
        {
            var item = SpawnHL2Item<Battery>(HL2Props.Battery, "Battery_P(Clone)", positon, rotation);
            if (item)
            {
                foreach (var collider in item.GetComponentsInChildren<Collider>()) collider.includeLayers = ~0;
                return item;
            }
            if (BatteryPrefab == null)
            {
                Log.Error("Battery prefab is null. Cannot spawn Battery.");
                return null;
            }
            GameObject battery = Instantiate(BatteryPrefab, positon, rotation);
            battery.AddComponent<Battery>();
            battery.AddComponent<Rigidbody>();
            createdObjects.Add(battery);
            return battery;
        }

        public GameObject SpawnHealthKit(Vector3 position, Quaternion rotation) =>
            SpawnHL2Item<HealthKit>(HL2Props.HealthKit, "HealthKit_P(Clone)", position, rotation);

        public GameObject SpawnAmmo(string prefabName, Vector3 position, Quaternion rotation)
        {
            var prefab = Prefabs.Get(prefabName);
            if (!prefab || !AmmoPickup.Items.TryGetValue(prefabName, out var info)) return null;
            var item = Instantiate(prefab, position, rotation);
            var prop = item.AddComponent<PhysicObject>();
            prop.rb = item.GetComponent<Rigidbody>();
            prop.surfaceType = info.Kind is HLVRAmmoKind.AR2 or HLVRAmmoKind.AR2AltFire or HLVRAmmoKind.Rocket or HLVRAmmoKind.Grenade
                ? ImpactSoundManager.SurfaceType.Metal : ImpactSoundManager.SurfaceType.Cardboard;
            var pickup = item.AddComponent<AmmoPickup>();
            pickup.kind = info.Kind;
            pickup.rounds = info.Rounds;
            createdObjects.Add(item);
            return item;
        }

        private GameObject SpawnHL2Item<T>(string model, string name, Vector3 position, Quaternion rotation) where T : Battery
        {
            var item = HL2Props.Spawn(model, position, rotation, 2f, name);
            if (!item) return null;
            var bounds = new Bounds(item.transform.position, Vector3.zero);
            foreach (var r in item.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
            var trigger = item.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = item.transform.InverseTransformPoint(bounds.center);
            trigger.size = item.transform.InverseTransformVector(bounds.size) + Vector3.one * 0.1f;
            item.AddComponent<T>();
            createdObjects.Add(item);
            return item;
        }

        public GameObject SpawnTauCannon(Transform parent = null)
        {
            if (TauCannonPrefab == null)
            {
                Log.Error("tau cannon is null 3:");
            }
            GameObject tauCann = Instantiate(TauCannonPrefab);
            TauCannon cannon = tauCann.AddComponent<TauCannon>();
            cannon.chargeSounds = (AudioClip[])TauCannonchargeSounds.Clone();
            cannon.fireSounds = (AudioClip[])TauCannonfireSounds.Clone();
            cannon.aftershockSounds = (AudioClip[])TauCannonaftershockSounds.Clone();
            cannon.overchargeSound = TauCannonoverchargeSound;
            cannon.spinUpSound = TauCannonspinUpSound;

            tauCann.AddComponent<GPhysHoldable>();
            tauCann.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = tauCann.transform.FindBone("HoldPoint")
                }
            }, parent);

            return tauCann;
        }

        public GameObject SpawnHelicopterBomb(Vector3 position, Quaternion rotation)
        {
            GameObject bomb = Instantiate(ChopperBomb, position, rotation);
            if (bomb == null)
            {
                Log.Error("Failed to instantiate Helicopter Bomb.");
                return null;
            }
            var bombController = bomb.AddComponent<ExplosiveObject>();
            bombController.explosionDelay = 3f + 5.5f;
            bombController.manualDetonation = false;
            bombController.destructOnTouch = false;
            var cbase = bomb.AddComponent<AttackChopper.CBaseHeliBomb>();
            createdObjects.Add(bomb);
            return bomb;
        }

        public GameObject SpawnBomb(Vector3 position, Quaternion rotation)
        {
            GameObject bomb = Instantiate(BombPrefab, position, rotation);
            if (bomb == null)
            {
                Log.Error("Failed to instantiate Bomb.");
                return null;
            }
            bomb.AddComponent<ExplosiveObject>();
            bomb.GetComponent<ExplosiveObject>().source = bomb
                .transform.GetChild(0)
                .gameObject.GetComponent<AudioSource>();
            bomb.GetComponent<ExplosiveObject>().effect = bomb
                .transform.GetChild(0)
                .gameObject.GetComponent<ParticleSystem>();
            bomb.AddComponent<PhysicObject>();
            bomb.GetComponent<PhysicObject>().source = bomb.AddEmitter();
            bomb.GetComponent<PhysicObject>().rb = bomb.GetComponent<Rigidbody>();
            IgnoreObject(bomb.GetComponents<Collider>()[0]);
            IgnoreObject(bomb.GetComponents<Collider>()[1]);
            Log.Info($"Spawned Bomb: {bomb.name} at {position}");

            createdObjects.Add(bomb);
            return bomb;
        }

        public GameObject SpawnHEVLongJumpModule(Vector3 position, Quaternion rotation)
        {
            if (LongJumpModel == null)
            {
                Log.Error("Long Jump Module prefab is null. Cannot spawn Long Jump Module.");
                return null;
            }
            GameObject longJumpModule = Instantiate(LongJumpModel, position, rotation);
            if (longJumpModule == null)
            {
                Log.Error("Failed to instantiate Long Jump Module.");
                return null;
            }
            longJumpModule.AddComponent<LJModuleObject>();
            Log.Info($"Spawned Long Jump Module: {longJumpModule.name} at {position}");
            createdObjects.Add(longJumpModule);
            return longJumpModule;
        }

        public GameObject SpawnCrowbar(Vector3 position, Quaternion rotation)
        {
            if (CrowbarPrefab == null)
            {
                Log.Error("Crowbar prefab is null. Cannot spawn Crowbar.");
                return null;
            }
            GameObject crowbar = Instantiate(CrowbarPrefab, position, rotation);
            if (crowbar == null)
            {
                Log.Error("Failed to instantiate Crowbar.");
                return null;
            }
            var comp = crowbar.AddComponent<Crowbar>();
            comp.audioSource = crowbar.GetComponent<AudioSource>();
            if (comp.audioSource == null) comp.audioSource = crowbar.AddComponent<AudioSource>();
            crowbar.AddComponent<GPhysHoldable>();
            if (!crowbar.GetComponent<Rigidbody>()) crowbar.AddComponent<Rigidbody>();
            crowbar.layer = 18;
            foreach (var col in crowbar.GetComponentsInChildren<Collider>(true)) IgnoreObject(col);
            Log.Info("Spawned Crowbar");
            createdObjects.Add(crowbar);
            return crowbar;
        }

        public GameObject SpawnCrowbarEquipped(Transform parent = null)
        {
            if (CrowbarPrefab == null) return null;
            GameObject crowbar = Instantiate(CrowbarPrefab);
            if (crowbar == null) return null;
            var comp = crowbar.AddComponent<Crowbar>();
            comp.audioSource = crowbar.GetComponent<AudioSource>();
            if (comp.audioSource == null) comp.audioSource = crowbar.AddComponent<AudioSource>();
            crowbar.layer = 18;
            var holdable = crowbar.AddComponent<GPhysHoldable>();
            holdable.Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() { point = crowbar.transform.FindBone("HoldPoint") }
            }, parent);
            Log.Info("Spawned Crowbar");
            return crowbar;
        }

        public GameObject SpawnFists(Transform parent = null)
        {
            var fists = new GameObject("Fists");
            var grip = new GameObject("HoldPoint").transform;
            grip.SetParent(fists.transform, false);
            var holdable = fists.AddComponent<GPhysHoldable>();
            fists.AddComponent<Fists>();
            holdable.Setup(new[] { new GPhysHoldable.HoldPoint { point = grip } }, parent);
            return fists;
        }

    }
}