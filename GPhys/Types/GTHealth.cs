// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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
using GPhys.Types.Achievements;
using Photon.Voice;
using System;
using System.Collections;
using UnityEngine;

namespace GPhys.Types
{
    public class GTHealth : Singleton<GTHealth>
    {
        public static class HEVLines
        {
            public const string MinorLacerations = "minor_lacerations";
            public const string MajorLacerations = "major_lacerations";
            public const string InternalBleeding = "internal_bleeding";
            public const string BloodToxins = "blood_toxins";
            public const string MinorFracture = "minor_fracture";
            public const string MajorFracture = "major_fracture";
            public const string BloodLoss = "blood_loss";
            public const string SeekMedic = "seek_medic";
            public const string NearDeath = "near_death";
            public const string HealthCritical = "health_critical";
            public const string HealthDropping = "health_dropping";
            public const string ChemicalDetected = "chemical_detected";
            public const string BiohazardDetected = "biohazard_detected";
            public const string RadiationDetected = "radiation_detected";
            public const string HeatDamage = "heat_damage";
            public const string ShockDamage = "shock_damage";
            public const string OxygenLow = "oxygen_low";
            public const string PowerLow = "power_low";
            public const string PowerRestored = "power_restored";
        }

        public enum DamageType
        {
            Normal,
            Bullet,
            Slash,
            Crush,
            Blast,
            Burn,
            Shock,
            Fall,
            Drown,
            Acid,
            Sonic,
            NerveGas,
            Radiation,
            Poison,
            Freeze,
            Vehicle,
            EnergyBeam,
            SelfInflicted // only with handheld weapons, you know what ones.
        }

        public float maxHealth = 100f;
        public float currentHealth = 100f;

        // hev power / shield
        public float maxShield = 100f;

        public float currentShield = 100f;

        public AudioSource soundPlayer;

        public AudioClip[] weakDamage;
        public AudioClip[] mediumDamage;
        public AudioClip[] strongDamage;
        public AudioClip deathSound;

        private float lastDamageTime = -999f;
        private float damageCooldown = 0.01f; // so you don't get instakilled by multiple damage sources in one frame

        private float hevVoiceCooldown = 4f;
        private float lastHEVVoiceTime = -999f;

        public static float LastPlayerSpawnTime = -100f;
        public static float PlayerSpawnProtectionDuration = 2f;

        public static GConsole.ConVar godMode = new GConsole.ConVar("god", "0", "Enables invincibility");

        private bool autoMedEnabled = false;
        private float lastMorphineTime = -999f;
        private float morphineCooldown = 60f; // seconds between morphine shots

        private bool morphineActive = false;
        private float morphineDuration = 10f;
        private float morphineEndTime = 0f;

        public string lastAttacker = "";

        public void DoLaunch(Vector3 launchVelocity)
        {
            if (ModdingLockedMeasures.isInModdedLobby)
            {
                GTPlayer.Instance.DoLaunch(launchVelocity);
            }
            else
            {
                // if the velocity flings the player or moves them in a way that could be considered cheating, ignore it.
                // example: if the velocity is like 0.01f in all axis, its ok, but if its like 2+f in any axis, ignore it.
                if (launchVelocity.magnitude > 1f)
                {
                    Debug.Log("GTHealth: Launch velocity too high, ignoring launch to prevent cheating.");
                    return;
                }
                GTPlayer.Instance.DoLaunch(launchVelocity);
            }
        }

        public void Knockback(Vector3 basePos, float strength, float radius = -999, bool useY = true) // if radius is -999, then we dont care about the radius and the force is always the same
        {
            Vector3 playerPos = GorillaTagger.Instance.transform.position;
            Vector3 direction = playerPos - basePos;
            if (!useY)
                direction.y = 0f;
            float distance = direction.magnitude;
            if (radius > 0f && distance > radius)
                return;
            Vector3 force = direction.normalized * strength;
            DoLaunch(force);
        }

        public float GetHealthPercentage(float min, float max)
        {
            if (max == min)
                return 0f;

            float normalized = (currentHealth - 0f) / (maxHealth - 0f);
            return Mathf.Lerp(min, max, Mathf.Clamp01(normalized));
        }

        public void Suicide()
        {
            Damage(maxHealth * 2f, DamageType.SelfInflicted, LocalNickname());
        }

        public void StartBleedout()
        {
            StartCoroutine(Bleedout());
        }

        private IEnumerator Bleedout()
        {
            while (!DeathMGR.alreadyDed)
            {
                Damage(1, DamageType.SelfInflicted, LocalNickname());
                yield return new WaitForSeconds(0.05f);
            }
        }

        public void SetHealth(float amount)
        {
            if (amount < 0f || amount > maxHealth)
            {
                Debug.LogError("GTHealth: Attempted to set health to an invalid value: " + amount);
                return;
            }

            currentHealth = amount;
            VRGUI.Instance.UpdateHealth(currentHealth);
            Debug.Log($"GTHealth: Health set to {currentHealth}");
        }

        public void Damage(float amount)
        {
            Damage(amount, DamageType.Normal, "");
        }

        public void Damage(float amount, string damager = "")
        {
            Damage(amount, DamageType.Normal, damager);
        }

        public void Damage(float amount, DamageType type = DamageType.Normal, string damager = "")
        {
            if (godMode.GetBool())
                return;

            lastAttacker = damager;

            Debug.Log($"GTHealth: Current health before damage: {currentHealth}");

            if (Time.time - lastDamageTime < damageCooldown)
                return;

            VibrationManager.DamageVibration(amount);

            // Add haptic feedback for damage
            EZBHaptic.GPhysHaptics.PlayDamageHaptic(type, amount);

            lastDamageTime = Time.time;

            float shieldAbsorb = 0f;

            if (currentShield > 0f)
            {
                float absorbAttempt = amount * 0.6f;
                shieldAbsorb = Mathf.Min(currentShield, absorbAttempt);
                currentShield -= shieldAbsorb;
            }

            float healthDamage = amount - shieldAbsorb;

            if (!HEVSuit.Instance.hevEquiped)
                healthDamage += healthDamage * 2f;

            currentHealth -= healthDamage;
            if (currentHealth < 0f)
                currentHealth = 0f;

            Debug.Log("GTHealth: Current health after damage: " + currentHealth);

            AudioClip clip = GetDamageSound(amount, type);
            if (clip != null)
                soundPlayer.PlayOneShot(clip);

            if (currentHealth <= 0f)
            {
                DeathMGR.KillPlayer();

                if (type == DamageType.Slash)
                {
                    AchievementsManager.Instance.UnlockAchievement("ach_bit_the_curb");
                }
            }

            if (HEVSuit.Instance.hevEquiped)
            {
                string hevSound = GetHEVDamageName(amount, type);
                float hevSoundLength = HEVSuit.Instance.soundEffects.ContainsKey(hevSound) ? HEVSuit.Instance.soundEffects[hevSound].length : 0f;

                VRGUI.Instance.ShowDamageType(type);

                if (!string.IsNullOrEmpty(hevSound) && Time.time - lastHEVVoiceTime >= hevVoiceCooldown)
                {
                    HEVSuit.Instance.PlaySequenceScheduled(
                        new HEVSuit.HEVSuitSequence()
                            .AddStep("impr_boop", 0.5f, 1.5f)
                            .AddStep("impr_boop", 0.5f, 1.5f)
                            .AddStep("impr_boop", 0.5f, 1.5f)
                            .AddStep("_period", 0.2f)
                            .AddStep(hevSound, hevSoundLength + 0.03f),
                        false
                    );

                    lastHEVVoiceTime = Time.time;
                }

                this.DelayedAction(0.1f, () =>
                {

                    if (!autoMedEnabled && currentHealth <= 75f)
                    {
                        autoMedEnabled = true;
                        HEVSuit.Instance.PlaySequenceScheduled(
                            new HEVSuit.HEVSuitSequence()
                                .AddStep("impr_boop", 0.5f, 1.3f)
                                .AddStep("impr_boop", 0.5f, 1.3f)
                                .AddStep("impr_boop", 0.5f, 1.3f)
                                .AddStep("_period", 0.2f)
                                .AddStep("automedic_on", 0.5f),
                            false
                        );
                    }

                    this.DelayedAction(0.1f, () =>
                    {
                        // Morphine shot trigger
                        if (autoMedEnabled && !morphineActive && Time.time - lastMorphineTime >= morphineCooldown)
                        {
                            if (currentHealth <= 30f)
                            {
                                StartMorphineShot();
                            }
                        }
                    });
                }); // so we dont throw a pissy fit and play in the wrong order
            }
            else
            {
                GlobalEffects.ScreenEffects.Instance.FlashScreen(0.3f, Color.red);
            }

            VRGUI.Instance.UpdateHealth(currentHealth);
            VRGUI.Instance.UpdateShield(currentShield);
        }

        private void StartMorphineShot()
        {
            morphineActive = true;
            morphineEndTime = Time.time + morphineDuration;
            lastMorphineTime = Time.time;

            EZBHaptic.Play("hev_powerup");

            HEVSuit.Instance.PlaySequenceScheduled(
                new HEVSuit.HEVSuitSequence()
                    .AddStep("impr_boop", 0.5f, 1.4f)
                    .AddStep("impr_boop", 0.5f, 1.4f)
                    .AddStep("impr_boop", 0.5f, 1.4f)
                    .AddStep("_period", 0.2f)
                    .AddStep("morphine_shot", 0.8f),
                false
            );

            Debug.Log("HEV: Morphine shot administered");

            StartCoroutine(MorphineEffect());
        }

        private System.Collections.IEnumerator MorphineEffect()
        {
            float start = Time.time;
            while (Time.time < morphineEndTime)
            {
                yield return null;
            }

            morphineActive = false;
            Debug.Log("HEV: Morphine effect expired");
        }

        public void Heal(float amount)
        {
            currentHealth += amount;
            if (currentHealth > maxHealth)
                currentHealth = maxHealth;

            EZBHaptic.Play("hev_powerup");

            VRGUI.Instance.UpdateHealth(currentHealth);
        }

        public void PowerUpShield(float amount)
        {
            HEVSuit.Instance.Heal(currentHealth + amount, currentHealth);

            currentShield += amount;

            if (currentShield > maxShield)
                currentShield = maxShield;

            EZBHaptic.Play("hev_powerup");

            VRGUI.Instance.UpdateShield(currentShield);
        }

        private AudioClip GetDamageSound(float amount, DamageType type)
        {
            AudioClip[] pool;

            if (type == DamageType.Acid || type == DamageType.Shock || type == DamageType.Burn)
                pool = strongDamage;
            else if (amount < 10f)
                pool = weakDamage;
            else if (amount < 30f)
                pool = mediumDamage;
            else
                pool = strongDamage;

            if (pool == null || pool.Length == 0)
                return null;

            return pool[UnityEngine.Random.Range(0, pool.Length)];
        }

        public string GetHEVDamageName(float amt, DamageType type)
        {
            float projectedHealth = currentHealth - amt;

            if (currentHealth <= 0f)
                return "";

            // Damage-type specific logic
            switch (type)
            {
                case DamageType.Acid:
                case DamageType.Poison:
                case DamageType.NerveGas:
                    return HEVLines.ChemicalDetected;

                case DamageType.Radiation:
                    return HEVLines.RadiationDetected;

                case DamageType.Burn:
                    return HEVLines.HeatDamage;

                case DamageType.Shock:
                    return HEVLines.ShockDamage;

                case DamageType.Sonic:
                    return HEVLines.InternalBleeding;

                case DamageType.Freeze:
                    return HEVLines.HealthCritical;

                case DamageType.Drown:
                    return HEVLines.OxygenLow;

                case DamageType.Fall:
                    if (amt >= 60f)
                        return HEVLines.MajorFracture;
                    if (amt >= 30f)
                        return HEVLines.MinorFracture;
                    break;

                case DamageType.Crush:
                case DamageType.Vehicle:
                    if (amt >= 50f)
                        return HEVLines.MajorFracture;
                    else
                        return HEVLines.MinorFracture;
            }

            // Health threshold warnings
            if (currentHealth <= 15f || projectedHealth <= 15f)
                return HEVLines.NearDeath;

            if (currentHealth <= 30f)
                return HEVLines.HealthCritical;

            if (currentHealth <= 50f)
                return HEVLines.SeekMedic;

            // Randomized general damage reactions
            if (amt >= 40f)
                return UnityEngine.Random.value > 0.5f ? HEVLines.MajorLacerations : HEVLines.MajorFracture;

            if (amt >= 25f)
                return UnityEngine.Random.value > 0.5f ? HEVLines.MinorLacerations : HEVLines.MinorFracture;

            if (amt < 10f && UnityEngine.Random.value > 0.8f)
                return HEVLines.HealthDropping;

            if (type == DamageType.Poison || type == DamageType.NerveGas)
            {
                HEVSuit.Instance.PlaySequenceScheduled(
                    new HEVSuit.HEVSuitSequence()
                        .AddStep("impr_boop", 0.5f)
                        .AddStep("impr_boop", 0.5f)
                        .AddStep("_period", 0.2f)
                        .AddStep("antitoxin_shot", 0.8f),
                    false
                );
            }

            return "";
        }
    }
}
