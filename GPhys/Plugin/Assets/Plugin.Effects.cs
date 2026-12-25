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

using GPhys.Types;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GPhys
{
    public partial class Plugin
    {
        private void LoadAssetsFromBundle()
        {
            Run(() => LoadAudioClips(), "Failed to load audio clips");
            Run(() => LoadPrefabs(), "Failed to load prefabs");
            //LoadVideos();

            Run(() => GibSystem.Init(), "Failed to init gib system");
            Run(() => Types.Gore.GorillaGibber.Init(), "Failed to init gorilla gibber");
            GibSystem.RegisterGibTypes(
                "GorillaGib",
                new List<GameObject>(4)
                {
                    AssetBundle.LoadAsset<GameObject>("Gib1_P"),
                    AssetBundle.LoadAsset<GameObject>("Gib2_P"),
                    AssetBundle.LoadAsset<GameObject>("Gib3_P"),
                    AssetBundle.LoadAsset<GameObject>("Gib4_P"),
                }
            );
            GibSystem.RegisterGibTypes(
                "AlienGib",
                new List<GameObject>(4)
                {
                    AssetBundle.LoadAsset<GameObject>("AGib1_P"),
                    AssetBundle.LoadAsset<GameObject>("AGib2_P"),
                    AssetBundle.LoadAsset<GameObject>("AGib3_P"),
                    AssetBundle.LoadAsset<GameObject>("AGib4_P"),
                }
            );
            GibSystem.RegisterGibTypes(
                "PitDroneGibs",
                new List<GameObject>(7)
                {
                    AssetBundle.LoadAsset<GameObject>("pit_drone_gib_01"),
                    AssetBundle.LoadAsset<GameObject>("pit_drone_gib_02"),
                    AssetBundle.LoadAsset<GameObject>("pit_drone_gib_03"),
                    AssetBundle.LoadAsset<GameObject>("pit_drone_gib_04"),
                    AssetBundle.LoadAsset<GameObject>("pit_drone_gib_05"),
                    AssetBundle.LoadAsset<GameObject>("pit_drone_gib_06"),
                    AssetBundle.LoadAsset<GameObject>("pit_drone_gib_07"),
                }
            );
            GibSystem.RegisterGibTypes(
                "StrooperGibs",
                new List<GameObject>(7)
                {
                    AssetBundle.LoadAsset<GameObject>("strooper_gib_01"),
                    AssetBundle.LoadAsset<GameObject>("strooper_gib_02"),
                    AssetBundle.LoadAsset<GameObject>("strooper_gib_03"),
                    AssetBundle.LoadAsset<GameObject>("strooper_gib_04"),
                    AssetBundle.LoadAsset<GameObject>("strooper_gib_05"),
                    AssetBundle.LoadAsset<GameObject>("strooper_gib_06"),
                    AssetBundle.LoadAsset<GameObject>("strooper_gib_07"),
                }
            );

            GibSystem.RegisterGibTypes(
                "StrooperGibs",
                new List<GameObject>(7)
                {
                    AssetBundle.LoadAsset<GameObject>("strooper_gib_01"),
                    AssetBundle.LoadAsset<GameObject>("strooper_gib_02"),
                    AssetBundle.LoadAsset<GameObject>("strooper_gib_03"),
                    AssetBundle.LoadAsset<GameObject>("strooper_gib_04"),
                    AssetBundle.LoadAsset<GameObject>("strooper_gib_05"),
                    AssetBundle.LoadAsset<GameObject>("strooper_gib_06"),
                    AssetBundle.LoadAsset<GameObject>("strooper_gib_07"),
                }
            );

            Run(() => LoadSourceEffects(), "Failed to load the source particle effects");
            Run(() => FlameManager.Init(), "Failed to init flames");
            FlameManager.RegisterFlameType("Default", AssetBundle.LoadAsset<GameObject>("FirePrefab_P"));
            FlameManager.RegisterNPCFirePrefab(AssetBundle.LoadAsset<GameObject>("NPCFireEntity_P"));
            FlameManager.RegisterPlayerFirePrefab(AssetBundle.LoadAsset<GameObject>("NPCFireEntity_P"));
            Run(() => RicManager.Instance.ItsAliveee(), "Failed to init ricochets"); // yeah, this is to initialize the ricochet manager and load its assets
        }

        private void LoadSourceEffects()
        {
            var pack = AssetBundle.LoadAsset<TextAsset>(SourceEffects.PackName);
            if (!pack)
            {
                Log.Info("This bundle has no source particle pack, the old effects keep their jobs.");
                return;
            }
            SourceEffects.Install(pack.bytes, "striderbuster_trail", "striderbuster_attach", "striderbuster_attached_pulse",
                "striderbuster_explode_core", "striderbuster_break", "striderbuster_break_flechette",
                "hunter_muzzle_flash", "hunter_flechette_trail", "hunter_flechette_trail_striderbuster", "hunter_projectile_explosion_1",
                "blood_impact_synth_01", "blood_impact_synth_01_arc_parent", "blood_spurt_synth_01", "blood_drip_synth_01",
                "burning_character", "burning_vehicle", "env_fire_tiny", "env_fire_small", "env_fire_medium", "env_fire_large",
                "Weapon_Combine_Ion_Cannon", "Weapon_Combine_Ion_Cannon_Intake", "Weapon_Combine_Ion_Cannon_Explosion",
                "AntlionGib", "antlion_gib_02", "burning_engine_01",
                "gonarch_local", "gonarch_spit_explode", "mortar_acid_trail", "mortar_acid_all", "mortar_explosion_all", "gonarch_shockwave_all", "gonarch_footstep", "blood_trail_gib_gonarch",
                "Advisor_Psychic_Shield_Idle", "Advisor_Psychic_Beam", "Advisor_Psychic_Shove", "Advisor_Psychic_Blast");
        }

        public void SetupGlobalEffects()
        {
            ((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline).supportsCameraOpaqueTexture = true;
            ((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline).supportsCameraDepthTexture = true;

            GlobalEffects.ScreenEffects screenEffects = new GameObject("ScreenEffects").AddComponent<GlobalEffects.ScreenEffects>();
            GlobalEffects.AudioEffects audioEffects = new GameObject("AudioEffects").AddComponent<GlobalEffects.AudioEffects>();
            audioEffects.Init();

            EZBHaptic.Instance.Init();
            FizzleManager.Instance.fizzleMaterial = LoadAsset<Material>("dissolvemurderdiething");
            HL2FXLibrary.LoadMaterials(LoadAsset<GameObject>("HL2FX"),
                LoadAsset<Texture>("assets/bundledassets/gphys/icons/sprites/lgtning.png"));
            foreach (string sprite in new[] { "effects/splash1", "effects/splash2", "effects/splash3", "effects/splashwake1", "effects/slime1", "effects/bubble",
                "effects/fleck_glass1", "effects/fleck_glass2", "effects/fleck_wood1", "effects/fleck_wood2" })
                AddSprite(sprite, false);
            foreach (string sprite in new[] { "effects/strider_muzzle", "effects/tesla_glow", "effects/combinemuzzle2_dark",
                "sprites/light_glow02", "sprites/orangelight1", "sprites/orangecore2" })
                AddSprite(sprite, true);

            void AddSprite(string path, bool additive) => HL2FXLibrary.AddSprite(path.Substring(path.LastIndexOf('/') + 1),
                LoadAsset<Texture>("assets/bundledassets/gphys/icons/" + path + ".png"), additive);

            ExplosionLibrary.Instance.RegisterExplosionType("Default", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("explode3normal"),
                    LoadAsset<AudioClip>("explode4normal"),
                    LoadAsset<AudioClip>("explode5normal"),
                },
                ParticlePrefab = LoadAsset<GameObject>("ExplosionEffect"),
                DamagePlayer = true,
                DamageAmount = 90f,
            });

            ExplosionLibrary.Instance.RegisterExplosionType("GunshipBelly_Explode", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("explode00"),
                    LoadAsset<AudioClip>("explode01"),
                    LoadAsset<AudioClip>("explode02"),
                    LoadAsset<AudioClip>("explode03"),
                    LoadAsset<AudioClip>("explode04"),
                    LoadAsset<AudioClip>("explode05"),
                    LoadAsset<AudioClip>("explode06")
                },
                ParticlePrefab = LoadAsset<GameObject>("GunshipBelly_Explode"),
                HL2Effect = ExplosionLibrary.HL2Visual.AR2Explosion,
                DamagePlayer = true,
                DamageAmount = 300f,
                AudioDistanceMultiplier = 17f,
                ExplosionRadius = 20f,
                ExplosionForce = 29942f,
                earRing = false,
            });
            var striderCannon = ExplosionLibrary.Instance.GetExplosionData("GunshipBelly_Explode").WithDamage(300f);
            striderCannon.SourceEffect = "Weapon_Combine_Ion_Cannon_Explosion";
            ExplosionLibrary.Instance.RegisterExplosionType("StriderCannon_Explode", striderCannon);
            ExplosionLibrary.Instance.RegisterExplosionType("PlasmaBelly_Supersplode", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("land_flavor"),
                },
                ParticlePrefab = LoadAsset<GameObject>("PlasmaBelly_Supersplode"),
                DamagePlayer = true,
                DamageAmount = 9999f,
                AudioDistanceMultiplier = 527f,
                ExplosionRadius = 1200f,
                ExplosionForce = 29942f,
                earRing = false,
            });
            ExplosionLibrary.Instance.RegisterExplosionType("PlasmaBelly_Explode", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("explode00"),
                    LoadAsset<AudioClip>("explode01"),
                    LoadAsset<AudioClip>("explode02"),
                    LoadAsset<AudioClip>("explode03"),
                    LoadAsset<AudioClip>("explode04"),
                    LoadAsset<AudioClip>("explode05"),
                    LoadAsset<AudioClip>("explode06")
                },
                ParticlePrefab = LoadAsset<GameObject>("PlasmaBelly_Explode"),
                DamagePlayer = true,
                DamageAmount = 300f,
                AudioDistanceMultiplier = 17f,
                ExplosionRadius = 20f,
                ExplosionForce = 29942f,
                earRing = false,
            });

            ExplosionLibrary.Instance.RegisterExplosionType("VisualDefault", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("explode3normal"),
                    LoadAsset<AudioClip>("explode4normal"),
                    LoadAsset<AudioClip>("explode5normal"),
                },
                ParticlePrefab = LoadAsset<GameObject>("ExplosionEffect"),
                DamagePlayer = false,
                DamageAmount = 0f,
                doWeDamageAtAllOrAreWeVisible = false,
            });
            ExplosionLibrary.Instance.RegisterExplosionType("VisualMegaBomb", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("explode3normal"),
                    LoadAsset<AudioClip>("explode4normal"),
                    LoadAsset<AudioClip>("explode5normal"),
                },
                ParticlePrefab = LoadAsset<GameObject>("ExplosionEffect"),
                HL2Effect = ExplosionLibrary.HL2Visual.MegaBomb,
                DamagePlayer = false,
                DamageAmount = 0f,
                doWeDamageAtAllOrAreWeVisible = false,
            });
            ExplosionLibrary.Instance.RegisterExplosionType("VisualGunship", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                   // LoadAsset<AudioClip>("gunship_explode2"),
                    LoadAsset<AudioClip>("explode3normal"),
                    LoadAsset<AudioClip>("explode4normal"),
                    LoadAsset<AudioClip>("explode5normal"),
                },
                ParticlePrefab = LoadAsset<GameObject>("ExplosionEffect"),
                DamagePlayer = false,
                DamageAmount = 0f,
                doWeDamageAtAllOrAreWeVisible = false,
                EffectScale = 1f,
                AudioDistanceMultiplier = 88f,
                AudioVolume = 0.8f,
                RolloffMode = AudioRolloffMode.Linear,
            });
            ExplosionLibrary.Instance.RegisterExplosionType("VisualGunshipDeath", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("gunship_explode2"),
                },
                ParticlePrefab = LoadAsset<GameObject>("ExplosionEffect"),
                DamagePlayer = false,
                DamageAmount = 0f,
                doWeDamageAtAllOrAreWeVisible = false,
                EffectScale = 1.4f,
                AudioDistanceMultiplier = 88f,
                AudioVolume = 1.2f,
                RolloffMode = AudioRolloffMode.Linear,
            });
            // CPropCombineBall::DoExplosion is all show, the ball itself does the killing.
            ExplosionLibrary.Instance.RegisterExplosionType("combineball", new ExplosionLibrary.ExplosionData()
            {
                Scorch = false,
                earRing = false,
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("energy_sing_explosion2"),
                },
                ParticlePrefab = LoadAsset<GameObject>("CombineBallExplosion_P"),
                HL2Effect = ExplosionLibrary.HL2Visual.CombineBall,
                DamagePlayer = false,
                DamageAmount = 0f,
                doWeDamageAtAllOrAreWeVisible = false,
                AudioVolume = 0.4f,
                EffectScale = 6.5f,
                AudioDistanceMultiplier = 0.4f,
                ExplosionForce = 0f,
            });
            ExplosionLibrary.Instance.RegisterExplosionType("mortarball", new ExplosionLibrary.ExplosionData()
            {
                Scorch = false,
                earRing = false,
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("energy_sing_explosion2"),
                },
                ParticlePrefab = LoadAsset<GameObject>("CombineBallExplosion_P"),
                DamagePlayer = true,
                AudioVolume = 0.4f,
                EffectScale = 6.5f,
                AudioDistanceMultiplier = 0.4f,
                DamageAmount = 120f,
                ExplosionRadius = 12f,
                ExplosionForce = 8000f,
            });

            ExplosionLibrary.Instance.RegisterExplosionType("Flechette", new ExplosionLibrary.ExplosionData()
            {
                Scorch = false,
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("flechette_explode1"),
                    LoadAsset<AudioClip>("flechette_explode2"),
                    LoadAsset<AudioClip>("flechette_explode3"),
                },
                ParticlePrefab = LoadAsset<GameObject>("Flechsplosion"),
                SourceEffect = "hunter_projectile_explosion_1",
                DamagePlayer = true,
                DamageAmount = 12f,
                IsLethal = false,
                earRing = false,
                ExplosionForce = 0,
            });
            ExplosionLibrary.Instance.RegisterExplosionType("GFlech", new ExplosionLibrary.ExplosionData()
            {
                Scorch = false,
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("flechette_explode1"),
                    LoadAsset<AudioClip>("flechette_explode2"),
                    LoadAsset<AudioClip>("flechette_explode3"),
                },
                ParticlePrefab = LoadAsset<GameObject>("GFlechSplosion"),
                DamagePlayer = true,
                DamageAmount = 120f,
                IsLethal = false,
                earRing = false,
                ExplosionForce = 8000f,
            });
        }
    }
}
