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
using GPhys.Types;
using GPhys.Types.Objects;
using GPhys.Types.Objects.BossNPCs;
using System;
using UnityEngine;

namespace GPhys
{
    public partial class Plugin
    {
        public Zombie SpawnZombie(Vector3 position, Quaternion rotation, bool torso = false) =>
            SpawnZombieActor<Zombie>("Zombie", position, rotation, torso);

        public PoisonZombie SpawnPoisonZombie(Vector3 position, Quaternion rotation) =>
            SpawnZombieActor<PoisonZombie>("PoisonZombie", position, rotation, false);

        public Zombine SpawnZombine(Vector3 position, Quaternion rotation) =>
            SpawnZombieActor<Zombine>("Zombine", position, rotation, false);

        public FastZombie SpawnFastZombie(Vector3 position, Quaternion rotation, bool torso = false) =>
            SpawnZombieActor<FastZombie>("FastZombie", position, rotation, torso);

        private T SpawnZombieActor<T>(string name, Vector3 position, Quaternion rotation, bool torso) where T : BaseZombie
        {
            var obj = new GameObject(name + (torso ? "Torso_P(Clone)" : "_P(Clone)"));
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<T>();
            ai.m_fIsTorso = torso;
            createdObjects.Add(obj);
            return ai;
        }

        public GNPC SpawnBigMama(Vector3 position, Quaternion rotation)
        {
            if (BigMamaPrefab == null)
            {
                Log.Error("Big Mama prefab is null. Cannot spawn Big Mama.");
                return null;
            }
            GameObject bigMamaObj = Instantiate(BigMamaPrefab, position, rotation);
            if (bigMamaObj == null)
            {
                Log.Error("Failed to instantiate Big Mama.");
                return null;
            }
            var bigMama = bigMamaObj.AddComponent<BigMama>();
            createdObjects.Add(bigMamaObj);
            return bigMama;
        }

        public GNPC SpawnGargauntua(Vector3 position, Quaternion rotation)
        {
            if (GargauntuaPrefab == null)
            {
                Log.Error("Gargauntua prefab is null. Cannot spawn Gargauntua.");
                return null;
            }
            GameObject gargauntua = Instantiate(GargauntuaPrefab, position, rotation);
            if (gargauntua == null)
            {
                Log.Error("Failed to instantiate Gargauntua.");
                return null;
            }
            Gargantua gargauntuaAI = gargauntua.AddComponent<Gargantua>();
            gargauntuaAI.idleSounds =
                Gargantua.GargauntuaidleSounds != null
                    ? (AudioClip[])Gargantua.GargauntuaidleSounds.Clone()
                    : new AudioClip[0];
            gargauntuaAI.alertSounds =
                Gargantua.GargauntuaalertSounds != null
                    ? (AudioClip[])Gargantua.GargauntuaalertSounds.Clone()
                    : new AudioClip[0];
            gargauntuaAI.attackSounds =
                Gargantua.GargauntuaattackSounds != null
                    ? (AudioClip[])Gargantua.GargauntuaattackSounds.Clone()
                    : new AudioClip[0];
            gargauntuaAI.painSounds =
                Gargantua.GargauntuapainSounds != null
                    ? (AudioClip[])Gargantua.GargauntuapainSounds.Clone()
                    : new AudioClip[0];
            gargauntuaAI.footstepSounds =
                Gargantua.GargauntuafootstepSounds != null
                    ? (AudioClip[])Gargantua.GargauntuafootstepSounds.Clone()
                    : new AudioClip[0];
            gargauntuaAI.flameSounds =
                Gargantua.GargauntuaflameSounds != null
                    ? (AudioClip[])Gargantua.GargauntuaflameSounds.Clone()
                    : new AudioClip[0];
            gargauntuaAI.stompSounds =
                Gargantua.GargauntuastompSounds != null
                    ? (AudioClip[])Gargantua.GargauntuastompSounds.Clone()
                    : new AudioClip[0];
            gargauntuaAI.deathSounds =
                Gargantua.GargauntuadeathSounds != null
                    ? (AudioClip[])Gargantua.GargauntuadeathSounds.Clone()
                    : new AudioClip[0];
            createdObjects.Add(gargauntua);
            return gargauntuaAI;
        }

        public RetroZombie SpawnRetroZombie(Vector3 position, Quaternion rotation)
        {
            if (!retroZombiePrefab) return null;
            var instance = Instantiate(retroZombiePrefab, position, rotation);
            var zombie = instance.AddComponent<RetroZombie>();
            createdObjects.Add(instance);
            return zombie;
        }

        private ref GameObject GetHeadcrabPrefab(HeadcrabType type)
        {
            switch (type)
            {
                case HeadcrabType.Fast:
                    return ref HeadcrabPrefab;

                case HeadcrabType.Normal:
                    return ref HeadcrabSlowPrefab;

                case HeadcrabType.Poison:
                    return ref HeadcrabPoisionPrefab;

                case HeadcrabType.Baby:
                    return ref HeadcrabBabyPrefab;

                default:
                    throw new NotImplementedException();
            }
        }

        public GNPC SpawnTentacle(Vector3 position, Quaternion rotation)
        {
            if (TentaclePrefab == null)
            {
                Log.Error("Tentacle prefab is null. Cannot spawn Tentacle.");
                return null;
            }
            GameObject tentacle = Instantiate(TentaclePrefab, position, rotation);
            if (tentacle == null)
            {
                Log.Error("Failed to instantiate Tentacle.");
                return null;
            }
            var tentacleAI = tentacle.AddComponent<Tentacle>();
            createdObjects.Add(tentacle);
            return tentacleAI;
        }

        public RetroHeadcrab SpawnRetroHeadcrab(Vector3 position, Quaternion rotation)
        {
            if (!retroHeadcrabPrefab) return null;
            var instance = Instantiate(retroHeadcrabPrefab, position, rotation);
            var crab = instance.AddComponent<RetroHeadcrab>();
            createdObjects.Add(instance);
            return crab;
        }

        public GNPC SpawnHeadcrab(
            Vector3 position,
            Quaternion rotation,
            HeadcrabType type = HeadcrabType.Fast, bool CanOfBeanCrab = false
        )
        {
            ref GameObject HCPref = ref GetHeadcrabPrefab(type);

            if (HCPref == null)
            {
                Log.Error("Headcrab prefab is null. Cannot spawn headcrab.");
                return null;
            }

            GameObject headcrab = Instantiate(HCPref, position, rotation);
            if (headcrab == null)
            {
                Log.Error("Failed to instantiate Headcrab.");
                return null;
            }

            Headcrab ai = headcrab.AddComponent<Headcrab>();
            ai.WillCrawlFromCanisterWhenSpawned = CanOfBeanCrab;

            switch (type)
            {
                case HeadcrabType.Normal:
                    ai.HeadcrabattackSounds = new[] { GSounds.Get("attack1"), GSounds.Get("attack2"), GSounds.Get("attack3") };
                    ai.HeadcrabdeathSounds = new[] { GSounds.Get("assets/bundledassets/gphys/audio/headcrab/die1.wav"), GSounds.Get("die2") };
                    ai.HeadcrabidleSounds = new[] { GSounds.Get("idle1"), GSounds.Get("idle2"), GSounds.Get("idle3") };
                    break;

                case HeadcrabType.Baby:
                    ai.HeadcrabattackSounds =
                        Headcrab.SlowattackSounds != null
                            ? (AudioClip[])Headcrab.SlowattackSounds.Clone()
                            : new AudioClip[0];
                    ai.HeadcrabdeathSounds =
                        Headcrab.SlowdeathSounds != null
                            ? (AudioClip[])Headcrab.SlowdeathSounds.Clone()
                            : new AudioClip[0];
                    ai.HeadcrabidleSounds =
                        Headcrab.SlowidleSounds != null
                            ? (AudioClip[])Headcrab.SlowidleSounds.Clone()
                            : new AudioClip[0];
                    break;

                case HeadcrabType.Fast:
                    ai.HeadcrabattackSounds =
                        Headcrab.AttackSounds != null
                            ? (AudioClip[])Headcrab.AttackSounds.Clone()
                            : new AudioClip[0];
                    ai.HeadcrabdeathSounds =
                        Headcrab.DeathSounds != null
                            ? (AudioClip[])Headcrab.DeathSounds.Clone()
                            : new AudioClip[0];
                    ai.HeadcrabidleSounds =
                        Headcrab.IdleSounds != null
                            ? (AudioClip[])Headcrab.IdleSounds.Clone()
                            : new AudioClip[0];
                    break;

                case HeadcrabType.Poison:
                    ai.HeadcrabattackSounds =
                        Headcrab.PoisonattackSounds != null
                            ? (AudioClip[])Headcrab.PoisonattackSounds.Clone()
                            : new AudioClip[0];
                    ai.HeadcrabdeathSounds =
                        Headcrab.PoisondeathSounds != null
                            ? (AudioClip[])Headcrab.PoisondeathSounds.Clone()
                            : new AudioClip[0];
                    ai.HeadcrabidleSounds =
                        Headcrab.PoisonidleSounds != null
                            ? (AudioClip[])Headcrab.PoisonidleSounds.Clone()
                            : new AudioClip[0];
                    ai.PoisionScreams =
                        PoisionScreams != null
                            ? (AudioClip[])PoisionScreams.Clone()
                            : new AudioClip[0];
                    ai.poisionJunmps =
                        poisionJunmps != null
                            ? (AudioClip[])poisionJunmps.Clone()
                            : new AudioClip[0];
                    break;
            }

            ai.player = GorillaTagger.Instance.bodyCollider.transform;

            ScentManager.CreateScent(
                ScentManager.ScentType.Position,
                ScentManager.Scents.Headcrab,
                position,
                3f,
                int.MaxValue,
                false,
                headcrab.transform
            );

            ai.rb = headcrab.GetComponent<Rigidbody>();
            ai.bodyCollider = headcrab.GetComponent<Collider>();
            ai.animator = headcrab.GetComponentInChildren<Animator>();

            ai.audioSource = headcrab.GetComponent<AudioSource>();
            if (ai.audioSource == null)
                ai.audioSource = headcrab.AddComponent<AudioSource>();

            ai.groundCheckPoint = headcrab.transform;

            if (ai.jumpCurve == null || ai.jumpCurve.length == 0)
                ai.jumpCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

            ai.headcrabType = type;
            ai.ApplyHeadcrab();

            Log.Info($"Spawned Headcrab: {headcrab.name} at {position}");

            createdObjects.Add(headcrab);

            return ai;
        }

        public GNPC SpawnHoundeye(
            Vector3 position,
            Quaternion rotation,
            HoundeyeType type = HoundeyeType.Normal
        )
        {
            GameObject prefab = type switch
            {
                HoundeyeType.Normal => HoundeyePrefab,
                HoundeyeType.Starved => StarvedHoundeyePrefab,
                HoundeyeType.Suicidal => HotDogHoundeyePrefab,
                HoundeyeType.Knockback => KnockbackHoundeyePrefab,
                _ => throw new NotImplementedException($"Houndeye type {type} not implemented"),
            };

            if (prefab == null)
            {
                Log.Error("Houndeye prefab is null. Cannot spawn Houndeye.");
                return null;
            }

            GameObject houndeye = Instantiate(prefab, position, rotation);
            if (houndeye == null)
            {
                Log.Error("Failed to instantiate Houndeye.");
                return null;
            }

            Houndeye ai = houndeye.AddComponent<Houndeye>();
            ai.houndeyeType = type;

            if (ai.player == null && GorillaTagger.Instance != null)
                ai.player = GorillaTagger.Instance.bodyCollider.transform;

            ai.sonicChargeEffect = ai.GetComponentInChildren<ParticleSystem>();

            ai.animator = houndeye.transform.GetChild(0).GetComponent<Animator>();

            if (ai.rb == null)
                ai.rb = GetComponent<Rigidbody>();
            if (ai.bodyCollider == null)
                ai.bodyCollider = GetComponent<Collider>();
            if (ai.audioSource == null)
                ai.audioSource = GetComponent<AudioSource>();
            if (ai.audioSource == null)
                ai.audioSource = gameObject.AddComponent<AudioSource>();
            if (ai.groundCheckPoint == null)
                ai.groundCheckPoint = transform;

            if (ai.sonicChargeEffect != null)
                ai.sonicChargeEffect.Stop();
            if (ai.sonicChargeLight != null)
                ai.sonicChargeLight.enabled = false;

            if (ai.sonicChargeCurve == null || ai.sonicChargeCurve.length == 0)
                ai.sonicChargeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

            createdObjects.Add(houndeye);

            return ai;
        }

        public RetroBarnacle SpawnRetroBarnacle(Vector3 position, Quaternion rotation)
        {
            if (!retroBarnaclePrefab) return null;
            var instance = Instantiate(retroBarnaclePrefab, position, rotation);
            createdObjects.Add(instance);
            return instance.AddComponent<RetroBarnacle>();
        }

        public GNPC SpawnBarnacle(Vector3 position, Quaternion rotation)
        {
            if (BarnaclePrefab == null) { Log.Error("Barnacle_P isn't in the bundle, no barnacle for you."); return null; }
            GameObject barnacle = Instantiate(BarnaclePrefab, position, rotation);
            var barnacleAI = barnacle.AddComponent<Barnacle>();
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Barnacle, position, 3f, int.MaxValue, false, barnacle.transform);
            createdObjects.Add(barnacle);
            return barnacleAI;
        }

        public GNPC SpawnAntlionGrub(Vector3 position, Quaternion rotation)
        {
            if (AntlionGrubPrefab == null) { Log.Error("AntlionGrub_P isn't in the bundle, no grubs today."); return null; }
            GameObject grub = Instantiate(AntlionGrubPrefab, position + Vector3.up * (16f * HL2Props.HU), rotation);
            var grubAI = grub.AddComponent<AntlionGrub>();
            createdObjects.Add(grub);
            return grubAI;
        }

        public GNPC SpawnGonarch(Vector3 position, Quaternion rotation)
        {
            if (GonarchPrefab == null)
            {
                Log.Error("Gonarch prefab is null. Cannot spawn Gonarch.");
                return null;
            }
            GameObject gonarch = Instantiate(GonarchPrefab, position, rotation);
            if (gonarch == null)
            {
                Log.Error("Failed to instantiate Gonarch.");
                return null;
            }
            Gonarch ai = gonarch.AddComponent<Gonarch>();
            ai.footstepSounds =
                Gonarch.FootstepSounds != null
                    ? (AudioClip[])Gonarch.FootstepSounds.Clone()
                    : new AudioClip[0];
            ai.sackSounds =
                Gonarch.SackSounds != null
                    ? (AudioClip[])Gonarch.SackSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                Gonarch.DeathSounds != null
                    ? (AudioClip[])Gonarch.DeathSounds.Clone()
                    : new AudioClip[0];
            ai.attackSounds =
                Gonarch.AttackSounds != null
                    ? (AudioClip[])Gonarch.AttackSounds.Clone()
                    : new AudioClip[0];
            ai.attackHitSounds =
                Gonarch.AttackHitSounds != null
                    ? (AudioClip[])Gonarch.AttackHitSounds.Clone()
                    : new AudioClip[0];
            ai.birthSounds =
                Gonarch.BirthSounds != null
                    ? (AudioClip[])Gonarch.BirthSounds.Clone()
                    : new AudioClip[0];
            ai.alertSounds =
                Gonarch.AlertSounds != null
                    ? (AudioClip[])Gonarch.AlertSounds.Clone()
                    : new AudioClip[0];
            ai.painSounds =
                Gonarch.PainSounds != null
                    ? (AudioClip[])Gonarch.PainSounds.Clone()
                    : new AudioClip[0];
            Log.Info($"Spawned Gonarch: {gonarch.name} at {position}");
            createdObjects.Add(gonarch);
            return ai;
        }

        public GNPC SpawnAntlion(Vector3 position, Quaternion rotation, bool startBurrowed = false)
        {
            if (AntlionPrefab == null)
            {
                Log.Error("Antlion prefab is null. Cannot spawn Antlion.");
                return null;
            }
            GameObject antlion = Instantiate(AntlionPrefab, position, rotation);
            if (antlion == null)
            {
                Log.Error("Failed to instantiate Antlion.");
                return null;
            }
            Antlion ai = antlion.AddComponent<Antlion>();
            ai.unBorrowWhenSpawned = startBurrowed;
            createdObjects.Add(antlion);
            return ai;
        }

        public GNPC SpawnAntlionWorker(Vector3 position, Quaternion rotation, bool startBurrowed = false)
        {
            if (AntlionWorkerPrefab == null)
            {
                Log.Error("Antlion prefab is null. Cannot spawn Antlion.");
                return null;
            }
            GameObject antlion = Instantiate(AntlionWorkerPrefab, position, rotation);
            if (antlion == null)
            {
                Log.Error("Failed to instantiate Antlion.");
                return null;
            }
            Antlion ai = antlion.AddComponent<Antlion>();
            ai.unBorrowWhenSpawned = startBurrowed;
            ai.isWorker = true;
            createdObjects.Add(antlion);
            return ai;
        }

        public GNPC SpawnClassicAntlion(Vector3 position, Quaternion rotation)
        {
            if (AntlionPrefab == null)
            {
                Log.Error("Antlion prefab is null. Cannot spawn Antlion.");
                return null;
            }
            GameObject antlion = Instantiate(AntlionPrefab, position, rotation);
            if (antlion == null)
            {
                Log.Error("Failed to instantiate Antlion.");
                return null;
            }
            ClassicAntlion ai = antlion.AddComponent<ClassicAntlion>();
            ai.idleSounds =
                ClassicAntlion.AntlionidleSounds != null
                    ? (AudioClip[])ClassicAntlion.AntlionidleSounds.Clone()
                    : new AudioClip[0];
            ai.attackSounds =
                ClassicAntlion.AntlionattackSounds != null
                    ? (AudioClip[])ClassicAntlion.AntlionattackSounds.Clone()
                    : new AudioClip[0];
            ai.chargeSounds =
                ClassicAntlion.AntlionchargeSounds != null
                    ? (AudioClip[])ClassicAntlion.AntlionchargeSounds.Clone()
                    : new AudioClip[0];
            ai.emergeSounds =
                ClassicAntlion.AntlionemergeSounds != null
                    ? (AudioClip[])ClassicAntlion.AntlionemergeSounds.Clone()
                    : new AudioClip[0];
            ai.burrowSounds =
                ClassicAntlion.AntlionburrowSounds != null
                    ? (AudioClip[])ClassicAntlion.AntlionburrowSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                ClassicAntlion.AntliondeathSounds != null
                    ? (AudioClip[])ClassicAntlion.AntliondeathSounds.Clone()
                    : new AudioClip[0];
            ai.footstepSounds =
                ClassicAntlion.AntlionfootstepSounds != null
                    ? (AudioClip[])ClassicAntlion.AntlionfootstepSounds.Clone()
                    : new AudioClip[0];
            createdObjects.Add(antlion);
            return ai;
        }

        public GNPC SpawnClassicAntlionGuard(Vector3 position, Quaternion rotation)
        {
            if (AntlionGuardPrefab == null)
            {
                Log.Error("Antlion Guard prefab is null. Cannot spawn Antlion Guard.");
                return null;
            }
            GameObject antlionGuard = Instantiate(AntlionGuardPrefab, position, rotation);
            if (antlionGuard == null)
            {
                Log.Error("Failed to instantiate Antlion Guard.");
                return null;
            }
            ClassicAntlionGuard ai = antlionGuard.AddComponent<ClassicAntlionGuard>();
            ai.idleSounds =
                ClassicAntlionGuard.AntlionGuardidleSounds != null
                    ? (AudioClip[])ClassicAntlionGuard.AntlionGuardidleSounds.Clone()
                    : new AudioClip[0];
            ai.roarSounds =
                ClassicAntlionGuard.AntlionGuardroarSounds != null
                    ? (AudioClip[])ClassicAntlionGuard.AntlionGuardroarSounds.Clone()
                    : new AudioClip[0];
            ai.chargeSounds =
                ClassicAntlionGuard.AntlionGuardchargeSounds != null
                    ? (AudioClip[])ClassicAntlionGuard.AntlionGuardchargeSounds.Clone()
                    : new AudioClip[0];
            ai.slamSounds =
                ClassicAntlionGuard.AntlionGuardslamSounds != null
                    ? (AudioClip[])ClassicAntlionGuard.AntlionGuardslamSounds.Clone()
                    : new AudioClip[0];
            ai.footstepSounds =
                ClassicAntlionGuard.AntlionGuardfootstepSounds != null
                    ? (AudioClip[])ClassicAntlionGuard.AntlionGuardfootstepSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                ClassicAntlionGuard.AntlionGuarddeathSounds != null
                    ? (AudioClip[])ClassicAntlionGuard.AntlionGuarddeathSounds.Clone()
                    : new AudioClip[0];

            createdObjects.Add(antlionGuard);
            return ai;
        }

        public GNPC SpawnAntlionGuard(Vector3 position, Quaternion rotation)
        {
            if (AntlionGuardPrefab == null)
            {
                Log.Error("Antlion Guard prefab is null. Cannot spawn Antlion Guard.");
                return null;
            }
            GameObject antlionGuard = Instantiate(AntlionGuardPrefab, position, rotation);
            if (antlionGuard == null)
            {
                Log.Error("Failed to instantiate Antlion Guard.");
                return null;
            }
            AntlionGuard ai = antlionGuard.AddComponent<AntlionGuard>();
            createdObjects.Add(antlionGuard);
            return ai;
        }

        public GNPC SpawnAntlionGuardian(Vector3 position, Quaternion rotation, bool inCavern = true)
        {
            if (AntlionGuardianPrefab == null) { Log.Error("AntlionGuardian_P isn't in the bundle, the caves are quiet today."); return null; }
            GameObject guardian = Instantiate(AntlionGuardianPrefab, position, rotation);
            AntlionGuard ai = guardian.AddComponent<AntlionGuard>();
            ai.m_bCavernBreed = true;
            ai.m_bInCavern = inCavern;
            createdObjects.Add(guardian);
            return ai;
        }

        public GNPC SpawnSnark(Vector3 position, Quaternion rotation, Transform owner)
        {
            if (SnarkPrefab == null)
            {
                Log.Error("Snark prefab is null. Cannot spawn Snark.");
                return null;
            }
            GameObject snark = Instantiate(SnarkPrefab, position, rotation);
            if (snark == null)
            {
                Log.Error("Failed to instantiate Snark.");
                return null;
            }
            Snark ai = snark.AddComponent<Snark>();
            ai.huntSounds =
                Snark.HuntSounds != null ? (AudioClip[])Snark.HuntSounds.Clone() : new AudioClip[0];
            ai.bounceSounds =
                Snark.BounceSounds != null
                    ? (AudioClip[])Snark.BounceSounds.Clone()
                    : new AudioClip[0];
            ai.deploySound = Snark.DeploySound;
            ai.deathSound = Snark.DeathSound;
            ai.explosionSound = Snark.ExplosionSound;
            ai.SetOwner(owner);
            createdObjects.Add(snark);
            return ai;
        }

        public GNPC SpawnSnarkNest(Vector3 position, Quaternion rotation)
        {
            if (SnarkNestPrefab == null)
            {
                Log.Error("Snark Nest prefab is null. Cannot spawn Snark Nest.");
                return null;
            }
            GameObject snarkNest = Instantiate(SnarkNestPrefab, position, rotation);
            if (snarkNest == null)
            {
                Log.Error("Failed to instantiate Snark Nest.");
                return null;
            }
            SnarkNest ai = snarkNest.AddComponent<SnarkNest>();
            ai.idleSounds =
                SnarkNest.SNidleSounds != null ? (AudioClip[])SnarkNest.SNidleSounds.Clone() : new AudioClip[0];
            ai.deathSound =
                SnarkNest.SNdeathSound != null ? (AudioClip[])SnarkNest.SNdeathSound.Clone() : new AudioClip[0];

            createdObjects.Add(snarkNest);
            return ai;
        }

        public RetroHoundeye SpawnRetroHoundeye(Vector3 position, Quaternion rotation)
        {
            if (!retroHoundeyePrefab) return null;
            var instance = Instantiate(retroHoundeyePrefab, position, rotation);
            var houndeye = instance.AddComponent<RetroHoundeye>();
            createdObjects.Add(instance);
            return houndeye;
        }

        public RetroBullsquid SpawnRetroBullsquid(Vector3 position, Quaternion rotation)
        {
            if (!retroBullsquidPrefab) return null;
            var instance = Instantiate(retroBullsquidPrefab, position, rotation);
            var squid = instance.AddComponent<RetroBullsquid>();
            createdObjects.Add(instance);
            return squid;
        }

        public GNPC SpawnBullSquid(Vector3 position, Quaternion rotation)
        {
            if (BullsquidPrefab == null)
            {
                Log.Error("Bullsquid prefab is null. Cannot spawn BullSquid.");
                return null;
            }

            GameObject bullSquid = Instantiate(BullsquidPrefab, position, rotation);
            if (bullSquid == null)
            {
                Log.Error("Failed to instantiate BullSquid.");
                return null;
            }
            Bullchicken ai = bullSquid.AddComponent<Bullchicken>();
            createdObjects.Add(bullSquid);
            return ai;
        }

        public GNPC SpawnClassicBullSquid(Vector3 position, Quaternion rotation)
        {
            if (BullsquidPrefab == null)
            {
                Log.Error("Bullsquid prefab is null. Cannot spawn BullSquid.");
                return null;
            }

            GameObject bullSquid = Instantiate(BullsquidPrefab, position, rotation);
            if (bullSquid == null)
            {
                Log.Error("Failed to instantiate BullSquid.");
                return null;
            }

            ClassicBullSquid ai = bullSquid.AddComponent<ClassicBullSquid>();

            if (ai.GetComponent<Rigidbody>() != null)
                ai.rb = ai.GetComponent<Rigidbody>();
            else
                ai.rb = bullSquid.AddComponent<Rigidbody>();

            ai.biteSound = ClassicBullSquid.BullSquidbiteSound;
            ai.spitSound = ClassicBullSquid.BullSquidspitSound;
            ai.movementSounds =
                ClassicBullSquid.BullSquidmovementSounds != null
                    ? (AudioClip[])ClassicBullSquid.BullSquidmovementSounds.Clone()
                    : new AudioClip[0];
            ai.alertSounds =
                ClassicBullSquid.BullSquidgrowlSounds != null
                    ? (AudioClip[])ClassicBullSquid.BullSquidgrowlSounds.Clone()
                    : new AudioClip[0];
            ai.attackSounds =
                ClassicBullSquid.BullSquidroarSounds != null
                    ? (AudioClip[])ClassicBullSquid.BullSquidroarSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                ClassicBullSquid.BullSquidDeathsounds != null
                    ? (AudioClip[])ClassicBullSquid.BullSquidDeathsounds.Clone()
                    : new AudioClip[0];
            ai.painSounds =
                ClassicBullSquid.BullSquidPainSounds != null
                    ? (AudioClip[])ClassicBullSquid.BullSquidPainSounds.Clone()
                    : new AudioClip[0];
            Transform spitOrigin = bullSquid.transform;
            spitOrigin = spitOrigin.GetChild(0);
            spitOrigin = spitOrigin.GetChild(1);
            spitOrigin = spitOrigin.GetChild(0);
            spitOrigin = spitOrigin.GetChild(0);
            spitOrigin = spitOrigin.GetChild(0);
            spitOrigin = spitOrigin.GetChild(0);
            ai.spitOrigin = spitOrigin;

            Log.Info($"Spawned BullSquid: {bullSquid.name} at {position}");

            createdObjects.Add(bullSquid);
            return ai;
        }

        private void TrySpawnBarnacle(Vector3 basePos)
        {
            Vector3 origin = basePos + new Vector3(0, 0, 2);
            if (
                Physics.Raycast(
                    origin,
                    Vector3.up,
                    out RaycastHit hit,
                    100f,
                    LayerMask.GetMask("Gorilla Object", "Default", "NoMirror")
                )
            )
                SpawnBarnacle(hit.point, Quaternion.identity);
            else
                Log.Warn("No valid surface found above player to spawn Barnacle.");
        }
    }
}