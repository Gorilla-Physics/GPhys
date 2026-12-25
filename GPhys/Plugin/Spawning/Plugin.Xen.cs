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
using GPhys.Types.Objects;
using GPhys.Types.Objects.BossNPCs;
using GPhys.Types.Objects.FishNPCs;
using GPhys.Types.Objects.FlyingNPCs;
using GPhys.Types.Objects.Insect;
using UnityEngine;

namespace GPhys
{
    public partial class Plugin
    {
        public GNPC SpawnHair(Vector3 position, Quaternion rotation)
        {
            if (HairPrefab == null)
            {
                Log.Error("Hair prefab is null. Cannot spawn Hair.");
                return null;
            }
            GameObject hairObj = Instantiate(HairPrefab, position, rotation);
            if (hairObj == null)
            {
                Log.Error("Failed to instantiate Hair.");
                return null;
            }
            var hair = hairObj.AddComponent<XenHair>();
            Log.Info($"Spawned Hair at {position}");
            createdObjects.Add(hairObj);
            return hair;
        }

        public GNPC SpawnBug(Vector3 position, Quaternion rotation)
        {
            if (BugPrefab == null)
            {
                Log.Error("Bug prefab is null. Cannot spawn Bug.");
                return null;
            }
            GameObject bugObj = Instantiate(BugPrefab, position, rotation);
            if (bugObj == null)
            {
                Log.Error("Failed to instantiate Bug.");
                return null;
            }
            var bug = bugObj.AddComponent<Bug>();
            Log.Info($"Spawned Bug at {position}");
            createdObjects.Add(bugObj);
            return bug;
        }

        public GNPC SpawnXenPlantLight(Vector3 position, Quaternion rotation)
        {
            if (XenPlantLightPrefab == null)
            {
                Log.Error("Xen Plant Light prefab is null. Cannot spawn Xen Plant Light.");
                return null;
            }
            GameObject xenPlantLight = Instantiate(XenPlantLightPrefab, position, rotation);
            if (xenPlantLight == null)
            {
                Log.Error("Failed to instantiate Xen Plant Light.");
                return null;
            }
            XenPlantLight xenPlantLightAI = xenPlantLight.AddComponent<XenPlantLight>();
            xenPlantLightAI.activationSounds =
                XenPlantLight.ActivationSounds != null
                    ? (AudioClip[])XenPlantLight.ActivationSounds.Clone()
                    : new AudioClip[0];
            xenPlantLightAI.ambientSounds =
                XenPlantLight.AmbientSounds != null
                    ? (AudioClip[])XenPlantLight.AmbientSounds.Clone()
                    : new AudioClip[0];
            IgnoreAllPlayerColliders(xenPlantLight, null);
            IgnoreObject(xenPlantLight.GetComponents<Collider>()[0]);
            xenPlantLight.gameObject.layer = 18;

            createdObjects.Add(xenPlantLight);
            return xenPlantLightAI;
        }

        public GNPC TrySpawnXenPlantLight(Vector3 position)
        {
            Vector3 spawnPosition = position + Vector3.up * 0.5f;
            Quaternion spawnRotation = Quaternion.identity;
            RaycastHit hit;
            if (Physics.Raycast(spawnPosition, Vector3.down, out hit, 20f))
            {
                spawnPosition = hit.point;
                spawnRotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
            }
            else
            {
                Log.Warn(
                    "No suitable ground found for Xen Plant Light. Spawning at default height."
                );
            }
            return SpawnXenPlantLight(spawnPosition, spawnRotation);
        }

        public GNPC TrySpawnHair(Vector3 position)
        {
            Vector3 spawnPosition = position + Vector3.up * 0.5f;
            Quaternion spawnRotation = Quaternion.identity;
            RaycastHit hit;
            if (Physics.Raycast(spawnPosition, Vector3.down, out hit, 20f))
            {
                spawnPosition = hit.point;
                spawnRotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
            }
            else
            {
                Log.Warn(
                    "No suitable ground found for Xen Plant Light. Spawning at default height."
                );
            }
            return SpawnHair(spawnPosition, spawnRotation);
        }

        public GNPC SpawnRoach(Vector3 position, Quaternion rotation)
        {
            if (RoachPrefab == null)
            {
                Log.Error("Roach prefab is null. Cannot spawn Roach.");
                return null;
            }
            GameObject roach = Instantiate(RoachPrefab, position, rotation);
            if (roach == null)
            {
                Log.Error("Failed to instantiate Roach.");
                return null;
            }
            Roach roachAI = roach.AddComponent<Roach>();
            roachAI.walkSounds =
                Roach.WalkSounds != null
                ? (AudioClip[])Roach.WalkSounds.Clone()
                : new AudioClip[0];
            roachAI.deathSounds =
                Roach.DeathSounds != null
                ? (AudioClip[])Roach.DeathSounds.Clone()
                : new AudioClip[0];
            roachAI.smashSounds =
                Roach.SmashSounds != null
                ? (AudioClip[])Roach.SmashSounds.Clone()
                : new AudioClip[0];
            createdObjects.Add(roach);
            return roachAI;
        }

        public RetroBoid SpawnRetroBoid(Vector3 position, Quaternion rotation) =>
            SpawnRetroFlyer<RetroBoid>(retroBoidPrefab, position, rotation);

        public RetroAFlock SpawnRetroAFlock(Vector3 position, Quaternion rotation) =>
            SpawnRetroFlyer<RetroAFlock>(retroAFlockPrefab, position, rotation);

        public GNPC SpawnBoid(Vector3 position, Quaternion rotation, bool isBaby = false)
        {
            if (BoidPrefab == null)
            {
                Log.Error("Boid prefab is null. Cannot spawn Boid.");
                return null;
            }
            GameObject boid = Instantiate(BoidPrefab, position, rotation);
            if (boid == null)
            {
                Log.Error("Failed to instantiate Boid.");
                return null;
            }
            Boid boidAI = boid.AddComponent<Boid>();
            // boid has no sounds

            if (isBaby)
            {
                boid.transform.localScale = BoidPrefab.transform.localScale * 0.7f;
            }

            createdObjects.Add(boid);
            return boidAI;
        }

        public GNPC[] SpawnBoids(
            Vector3 positon,
            Quaternion rotation,
            int count,
            bool isBaby = false
        )
        {
            GNPC[] boids = new GNPC[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = new Vector3(
                    UnityEngine.Random.Range(-2f, 2f),
                    UnityEngine.Random.Range(-1f, 1f),
                    UnityEngine.Random.Range(-2f, 2f)
                );
                boids[i] = SpawnBoid(positon + offset, rotation, isBaby);
            }
            return boids;
        }

        public RetroISlave SpawnRetroISlave(Vector3 position, Quaternion rotation)
        {
            var prefab = LoadAsset<GameObject>("RetroASlave_P");
            if (!prefab) return null;
            var obj = Instantiate(prefab, position, rotation);
            createdObjects.Add(obj);
            return obj.AddComponent<RetroISlave>();
        }

        private GameObject vortigauntTemplate;

        public GameObject VortigauntTemplate
        {
            get
            {
                if (vortigauntTemplate == null)
                {
                    vortigauntTemplate = new GameObject("Vortigaunt");
                    vortigauntTemplate.SetActive(false);
                    vortigauntTemplate.AddComponent<Vortigaunt>();
                    DontDestroyOnLoad(vortigauntTemplate);
                }
                return vortigauntTemplate;
            }
        }

        public GNPC SpawnVortigaunt(Vector3 position, Quaternion rotation)
        {
            var vortigaunt = new GameObject("Vortigaunt");
            vortigaunt.transform.SetPositionAndRotation(position, rotation);
            var vortigauntAI = vortigaunt.AddComponent<Vortigaunt>();
            createdObjects.Add(vortigaunt);
            return vortigauntAI;
        }

        public GameObject getXenSporePrefab(XenSpore.SporeSize size)
        {
            if (XenSporePrefab == null)
            {
                Log.Error("Xen Spore prefab is null. Cannot get Xen Spore prefab.");
                return null;
            }
            switch (size)
            {
                case XenSpore.SporeSize.Small:
                    return XenSporeSmallPrefab;

                case XenSpore.SporeSize.Medium:
                    return XenSporeMediumPrefab;

                case XenSpore.SporeSize.Large:
                    return XenSporePrefab;

                default:
                    return XenSporePrefab;
            }
        }

        public GNPC SpawnProtozoan(Vector3 positon, Quaternion rotation)
        {
            if (ProtozoanPrefab == null)
            {
                Log.Error("Protozoan prefab is null. Cannot spawn Protozoan.");
                return null;
            }
            GameObject protozoan = Instantiate(ProtozoanPrefab, positon, rotation);
            if (protozoan == null)
            {
                Log.Error("Failed to instantiate Protozoan.");
                return null;
            }
            Protozoan protozoanAI = protozoan.AddComponent<Protozoan>();
            createdObjects.Add(protozoan);
            return protozoanAI;
        }

        public GNPC SpawnXenSpore(Vector3 position, Quaternion rotation, XenSpore.SporeSize size)
        {
            GameObject prefab = getXenSporePrefab(size);
            if (prefab == null)
            {
                Log.Error("Xen Spore prefab is null. Cannot spawn Xen Spore.");
                return null;
            }
            GameObject xenSpore = Instantiate(prefab, position, rotation);
            if (xenSpore == null)
            {
                Log.Error("Failed to instantiate Xen Spore.");
                return null;
            }
            XenSpore xenSporeAI = xenSpore.AddComponent<XenSpore>();
            xenSporeAI.sporeSize = size;
            xenSporeAI.releaseSounds =
                XenSpore.ReleaseSounds != null
                    ? (AudioClip[])XenSpore.ReleaseSounds.Clone()
                    : new AudioClip[0];
            xenSporeAI.damageSounds =
                XenSpore.DamageSounds != null
                    ? (AudioClip[])XenSpore.DamageSounds.Clone()
                    : new AudioClip[0];
            xenSporeAI.ambientSounds =
                XenSpore.AmbientSounds != null
                    ? (AudioClip[])XenSpore.AmbientSounds.Clone()
                    : new AudioClip[0];
            IgnoreAllPlayerColliders(xenSpore, null);
            xenSpore.gameObject.layer = 18;
            createdObjects.Add(xenSpore);
            return xenSporeAI;
        }

        public void TrySpawnXenSpore(Vector3 basePos, XenSpore.SporeSize size)
        {
            float maxDistance = 100f;
            int mask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

            RaycastHit hitUp,
                hitDown;
            bool hasUp = Physics.Raycast(basePos, Vector3.up, out hitUp, maxDistance, mask);
            bool hasDown = Physics.Raycast(basePos, Vector3.down, out hitDown, maxDistance, mask);

            if (!hasUp && !hasDown)
                return;

            RaycastHit chosen =
                hasUp && hasDown
                    ? (
                        Vector3.SqrMagnitude(basePos - hitUp.point)
                        < Vector3.SqrMagnitude(basePos - hitDown.point)
                            ? hitUp
                            : hitDown
                    )
                    : (hasUp ? hitUp : hitDown);

            Vector3 forward = Vector3.ProjectOnPlane(Vector3.forward, chosen.normal).normalized;
            if (forward == Vector3.zero)
                forward = Vector3.ProjectOnPlane(Vector3.right, chosen.normal).normalized;

            Quaternion rot = Quaternion.LookRotation(forward, chosen.normal);
            SpawnXenSpore(chosen.point, rot, size);
        }

        public GNPC SpawnManta(
            Vector3 position,
            Quaternion rotation,
            bool isPassive = false,
            Transform circleTransform = null,
            float circleRadius = 15f,
            float circleHeight = 8f,
            float circleSpeed = 1f
        )
        {
            if (MantaPrefab == null)
            {
                Log.Error("Manta prefab is null. Cannot spawn Manta.");
                return null;
            }
            GameObject manta = Instantiate(MantaPrefab, position, rotation);
            if (manta == null)
            {
                Log.Error("Failed to instantiate Manta.");
                return null;
            }
            Manta mantaAI = manta.AddComponent<Manta>();
            mantaAI.idleSounds =
                Manta.IdleSounds != null ? (AudioClip[])Manta.IdleSounds.Clone() : new AudioClip[0];
            mantaAI.attackSounds =
                MantaAttackSounds != null
                    ? (AudioClip[])MantaAttackSounds.Clone()
                    : new AudioClip[0];
            mantaAI.deathSounds =
                MantaDeathSounds != null ? (AudioClip[])MantaDeathSounds.Clone() : new AudioClip[0];

            mantaAI.passive = isPassive;
            mantaAI.circleTarget = circleTransform;
            mantaAI.circleRadius = circleRadius;
            mantaAI.circleHeight = circleHeight;
            mantaAI.circleSpeed = circleSpeed;
            createdObjects.Add(manta);
            return mantaAI;
        }

        public GNPC SpawnXenTree(Vector3 positon, Quaternion rotaiton)
        {
            if (XenTreePrefab == null)
            {
                Log.Error("Xen Tree prefab is null. Cannot spawn Xen Tree.");
                return null;
            }
            GameObject xenTree = Instantiate(XenTreePrefab, positon, rotaiton);
            if (xenTree == null)
            {
                Log.Error("Failed to instantiate Xen Tree.");
                return null;
            }
            XenTree xenTreeAI = xenTree.AddComponent<XenTree>();
            createdObjects.Add(xenTree);
            return xenTreeAI;
        }

        public GNPC SpawnIchthyosaur(Vector3 position, Quaternion rotation)
        {
            if (IchthyosaurPrefab == null)
            {
                Log.Error("Ichthyosaur prefab is null. Cannot spawn Ichthyosaur.");
                return null;
            }
            GameObject ichthyosaur = Instantiate(IchthyosaurPrefab, position, rotation);
            if (ichthyosaur == null)
            {
                Log.Error("Failed to instantiate Ichthyosaur.");
                return null;
            }
            Ichthyosaur ichthyosaurAI = ichthyosaur.AddComponent<Ichthyosaur>();
            ichthyosaurAI.idleSounds =
                Ichthyosaur.IdleSounds != null
                    ? (AudioClip[])Ichthyosaur.IdleSounds.Clone()
                    : new AudioClip[0];

            ichthyosaurAI.alertSounds =
                Ichthyosaur.AlertSounds != null
                    ? (AudioClip[])Ichthyosaur.AlertSounds.Clone()
                    : new AudioClip[0];

            ichthyosaurAI.attackSounds =
                Ichthyosaur.AttackSounds != null
                    ? (AudioClip[])Ichthyosaur.AttackSounds.Clone()
                    : new AudioClip[0];

            ichthyosaurAI.biteSounds =
                Ichthyosaur.BiteSounds != null
                    ? (AudioClip[])Ichthyosaur.BiteSounds.Clone()
                    : new AudioClip[0];

            ichthyosaurAI.painSounds =
                Ichthyosaur.PainSounds != null
                    ? (AudioClip[])Ichthyosaur.PainSounds.Clone()
                    : new AudioClip[0];

            ichthyosaurAI.deathSounds =
                Ichthyosaur.DeathSounds != null
                    ? (AudioClip[])Ichthyosaur.DeathSounds.Clone()
                    : new AudioClip[0];
            createdObjects.Add(ichthyosaur);
            return ichthyosaurAI;
        }

        public GNPC SpawnLeech(Vector3 positon, Quaternion rotation)
        {
            if (LeechPrefab == null)
            {
                Log.Error("Leech prefab is null. Cannot spawn Leech.");
                return null;
            }
            GameObject leech = Instantiate(LeechPrefab, positon, rotation);
            if (leech == null)
            {
                Log.Error("Failed to instantiate Leech.");
                return null;
            }
            Leech leechAI = leech.AddComponent<Leech>();
            leechAI.alertSounds =
                Leech.AlertSounds != null ? (AudioClip[])Leech.AlertSounds.Clone() : new AudioClip[0];
            leechAI.attackSounds =
                Leech.AttackSounds != null
                    ? (AudioClip[])Leech.AttackSounds.Clone()
                    : new AudioClip[0];
            createdObjects.Add(leech);
            return leechAI;
        }

        public GNPC SpawnChumtoad(Vector3 positon, Quaternion rotation)
        {
            if (ChumtoadPrefab == null)
            {
                Log.Error("Chumtoad prefab is null. Cannot spawn Chumtoad.");
                return null;
            }
            GameObject chumtoad = Instantiate(ChumtoadPrefab, positon, rotation);
            if (chumtoad == null)
            {
                Log.Error("Failed to instantiate Chumtoad.");
                return null;
            }
            Chumtoad chumtoadAI = chumtoad.AddComponent<Chumtoad>();
            chumtoadAI.idleSounds =
                Chumtoad.IdleSounds != null
                    ? (AudioClip[])Chumtoad.IdleSounds.Clone()
                    : new AudioClip[0];
            chumtoadAI.alertSounds =
                Chumtoad.AlertSounds != null
                    ? (AudioClip[])Chumtoad.AlertSounds.Clone()
                    : new AudioClip[0];
            chumtoadAI.deathSounds =
                Chumtoad.DeathSounds != null
                    ? (AudioClip[])Chumtoad.DeathSounds.Clone()
                    : new AudioClip[0];
            createdObjects.Add(chumtoad);
            return chumtoadAI;
        }

        public GNPC SpawnArcher(Vector3 position, Quaternion rotation)
        {
            if (ArcherPrefab == null)
            {
                Log.Error("Archer prefab is null. Cannot spawn Archer.");
                return null;
            }

            GameObject archer = Instantiate(ArcherPrefab, position, rotation);
            if (archer == null)
            {
                Log.Error("Failed to instantiate Archer.");
                return null;
            }

            Archer archerAI = archer.AddComponent<Archer>();

            archerAI.idleSounds =
                Archer.IdleSounds != null
                ? (AudioClip[])Archer.IdleSounds.Clone()
                : new AudioClip[0];

            archerAI.alertSounds =
                Archer.AlertSounds != null
                ? (AudioClip[])Archer.AlertSounds.Clone()
                : new AudioClip[0];

            archerAI.attackSounds =
                Archer.AttackSounds != null
                ? (AudioClip[])Archer.AttackSounds.Clone()
                : new AudioClip[0];

            archerAI.biteSounds =
                Archer.BiteSounds != null
                ? (AudioClip[])Archer.BiteSounds.Clone()
                : new AudioClip[0];

            archerAI.painSounds =
                Archer.PainSounds != null
                ? (AudioClip[])Archer.PainSounds.Clone()
                : new AudioClip[0];

            archerAI.deathSounds =
                Archer.DeathSounds != null
                ? (AudioClip[])Archer.DeathSounds.Clone()
                : new AudioClip[0];

            archerAI.spitSound = Archer.SpitSound;

            createdObjects.Add(archer);
            return archerAI;
        }

        public GNPC SpawnAlienController(Vector3 position, Quaternion rotation)
        {
            if (controllerPrefab == null)
                return SpawnClassicAlienController(position, rotation);
            var instance = Instantiate(controllerPrefab, position, rotation);
            var controller = instance.AddComponent<Controller>();
            createdObjects.Add(instance);
            return controller;
        }

        internal GNPC SpawnClassicAlienController(Vector3 position, Quaternion rotation)
        {
            if (AlienControllerprefab == null)
            {
                Log.Error("Alien Controller prefab is null. Cannot spawn Alien Controller.");
                return null;
            }
            GameObject alienController = Instantiate(AlienControllerprefab, position, rotation);
            if (alienController == null)
            {
                Log.Error("Failed to instantiate Alien Controller.");
                return null;
            }
            AlienController ai = alienController.AddComponent<AlienController>();
            ai.idleSounds =
                AlienController.IdleSounds != null
                    ? (AudioClip[])AlienController.IdleSounds.Clone()
                    : new AudioClip[0];
            ai.alertSounds =
                AlienController.AlertSounds != null
                    ? (AudioClip[])AlienController.AlertSounds.Clone()
                    : new AudioClip[0];
            ai.attackSounds =
                AlienController.AttackSounds != null
                    ? (AudioClip[])AlienController.AttackSounds.Clone()
                    : new AudioClip[0];
            ai.painSounds =
                AlienController.PainSounds != null
                    ? (AudioClip[])AlienController.PainSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                AlienController.DeathSounds != null
                    ? (AudioClip[])AlienController.DeathSounds.Clone()
                    : new AudioClip[0];
            ai.headBallPrefab = ACheadBallPrefab;
            ai.energyBallPrefab = ACenergyBallPrefab;
            createdObjects.Add(alienController);
            return ai;
        }

        public GNPC SpawnHornet(Vector3 position, Quaternion rotation)
        {
            if (HornetPrefab == null)
            {
                Log.Error("Hornet prefab is null. Cannot spawn Hornet.");
                return null;
            }
            GameObject hornet = Instantiate(HornetPrefab, position, rotation);
            if (hornet == null)
            {
                Log.Error("Failed to instantiate Hornet.");
                return null;
            }
            Hornet ai = hornet.AddComponent<Hornet>();
            createdObjects.Add(hornet);
            return ai;
        }

        public GNPC SpawnNihilanth(Vector3 position, Quaternion rotation)
        {
            if (NihilanthPrefab == null)
            {
                Log.Error("Nihilanth prefab is null. Cannot spawn Nihilanth.");
                return null;
            }
            GameObject nihilanth = Instantiate(NihilanthPrefab, position, rotation);
            if (nihilanth == null)
            {
                Log.Error("Failed to instantiate Nihilanth.");
                return null;
            }
            var animator = nihilanth.GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null &&
                animator.runtimeAnimatorController.name == "Nihilanth")
            {
                var boss = nihilanth.AddComponent<Nihilanth>();
                createdObjects.Add(nihilanth);
                return boss;
            }
            ClassicNihilanth ai = nihilanth.AddComponent<ClassicNihilanth>();
            ai.deathSounds =
                ClassicNihilanth.NihilanthdeathSounds != null
                    ? (AudioClip[])ClassicNihilanth.NihilanthdeathSounds.Clone()
                    : new AudioClip[0];
            ai.attackSounds =
                ClassicNihilanth.NihilanthattackSounds != null
                    ? (AudioClip[])ClassicNihilanth.NihilanthattackSounds.Clone()
                    : new AudioClip[0];
            ai.ballSounds =
                ClassicNihilanth.NihilanthballSounds != null
                    ? (AudioClip[])ClassicNihilanth.NihilanthballSounds.Clone()
                    : new AudioClip[0];
            ai.zapSounds =
                ClassicNihilanth.NihilanthzapSounds != null
                    ? (AudioClip[])ClassicNihilanth.NihilanthzapSounds.Clone()
                    : new AudioClip[0];
            ai.laughSounds =
                ClassicNihilanth.NihilanthlaughSounds != null
                    ? (AudioClip[])ClassicNihilanth.NihilanthlaughSounds.Clone()
                    : new AudioClip[0];
            ai.painSounds =
                ClassicNihilanth.NihilanthpainSounds != null
                    ? (AudioClip[])ClassicNihilanth.NihilanthpainSounds.Clone()
                    : new AudioClip[0];
            ai.rechargeSounds =
                ClassicNihilanth.NihilanthrechargeSounds != null
                    ? (AudioClip[])ClassicNihilanth.NihilanthrechargeSounds.Clone()
                    : new AudioClip[0];
            ai.energyBallPrefab = energyBallPrefab;

            createdObjects.Add(nihilanth);
            return ai;
        }

        public void TrySpawnXenTree(Vector3 basePos)
        {
            float maxDistance = 100f;
            int mask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

            RaycastHit hitUp,
                hitDown;
            bool hasUp = Physics.Raycast(basePos, Vector3.up, out hitUp, maxDistance, mask);
            bool hasDown = Physics.Raycast(basePos, Vector3.down, out hitDown, maxDistance, mask);

            if (!hasUp && !hasDown)
                return;

            RaycastHit chosen =
                hasUp && hasDown
                    ? (
                        Vector3.SqrMagnitude(basePos - hitUp.point)
                        < Vector3.SqrMagnitude(basePos - hitDown.point)
                            ? hitUp
                            : hitDown
                    )
                    : (hasUp ? hitUp : hitDown);

            Vector3 forward = Vector3.ProjectOnPlane(Vector3.forward, chosen.normal).normalized;
            if (forward == Vector3.zero)
                forward = Vector3.ProjectOnPlane(Vector3.right, chosen.normal).normalized;

            Quaternion rot = Quaternion.LookRotation(forward, chosen.normal);
            SpawnXenTree(chosen.point, rot);
        }
    }
}