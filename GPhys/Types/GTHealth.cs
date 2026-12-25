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
            if (NpcPossession.Active) return;
            if (ModdingLockedMeasures.isInModdedLobby)
            {
                GTPlayer.Instance.DoLaunch(launchVelocity);
            }
            else
            {
                // a shove big enough to look like cheating gets ignored
                // example: if the velocity is like 0.01f in all axis, its ok, but if its like 2+f in any axis, ignore it.
                if (launchVelocity.magnitude > 1f)
                {
                    Log.Info("GTHealth: Launch velocity too high, ignoring launch to prevent cheating.");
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
            while (!DeathMGR.alreadyDed && GameModes.BeTheMonster.Active?.LocalWaiting != true)
            {
                Damage(1, DamageType.SelfInflicted, LocalNickname());
                yield return new WaitForSeconds(0.05f);
            }
        }

        public void SetHealth(float amount)
        {
            if (amount < 0f || amount > maxHealth)
            {
                Log.Error("GTHealth: Attempted to set health to an invalid value: " + amount);
                return;
            }

            currentHealth = amount;
            VRGUI.Instance.UpdateHealth(currentHealth);
            Log.Info($"GTHealth: Health set to {currentHealth}");
        }

        public void Damage(float amount)
        {
            Damage(amount, DamageType.Normal, "");
        }

        public void Damage(float amount, string damager = "")
        {
            Damage(amount, DamageType.Normal, damager);
        }

        public void Damage(float amount, DamageType type = DamageType.Normal, string damager = "") =>
            Damage(amount, type, damager, null);

        private float queuedShots;
        private string queuedShooter;

        // a shotgun lands all its pellets in one frame, and the cooldown would only let the first one count.
        internal void DamageFromShot(float amount, string shooter)
        {
            queuedShots += amount;
            queuedShooter = shooter;
        }

        private bool lastHitKilled;
        private int m_nPoisonDmg, m_nPoisonRestored, m_nPoisonTicks;
        private float m_tbdPrev;
        private bool m_bPoisoned;

        // HL2: TakeDamage(m_iHealth - floor, DMG_POISON) if the hit before it left you alive and above the floor.
        internal void PoisonDown(float floor, string damager)
        {
            if (lastHitKilled || currentHealth <= floor) return;
            Damage(currentHealth - floor, DamageType.Poison, damager);
        }

        // HL2: the DMG_POISON bit of CBasePlayer::OnTakeDamage. a new dose restarts the clock and the tick count
        private void AddPoison(float amount)
        {
            m_nPoisonDmg += (int)amount;
            m_tbdPrev = Time.time;
            m_nPoisonTicks = 0;
            m_bPoisoned = true;
        }

        // HL2: CheckTimeBasedDamage, itbd_PoisonRecover. ten back every two seconds, ten goes at most.
        // whatever's still owed after that waits for the next dose
        private void CheckTimeBasedDamage()
        {
            if (!m_bPoisoned || Time.time - m_tbdPrev < 2f) return;
            m_tbdPrev = Time.time;
            int nDif = Math.Min(m_nPoisonDmg - m_nPoisonRestored, 10);
            if (nDif > 0)
            {
                m_nPoisonRestored += nDif;
                currentHealth = Mathf.Min(currentHealth + nDif, maxHealth);
                VRGUI.Instance.UpdateHealth(currentHealth);
            }
            if (++m_nPoisonTicks >= 10) m_bPoisoned = false;
        }

        private void ClearPoison()
        {
            m_nPoisonDmg = m_nPoisonRestored = 0;
            m_bPoisoned = false;
        }

        private void LateUpdate()
        {
            CheckTimeBasedDamage();
            if (queuedShots <= 0f || Time.time - lastDamageTime < damageCooldown) return;
            float amount = queuedShots;
            queuedShots = 0f;
            Damage(amount, DamageType.Bullet, queuedShooter);
        }

        internal void Damage(float amount, DamageType type, string damager, Action<bool> afterDamage)
        {
            if (NpcPossession.Active || godMode.GetBool() || GameModes.BeTheMonster.Active?.LocalWaiting == true)
                return;

            lastAttacker = damager;

            Log.Info($"GTHealth: Current health before damage: {currentHealth}");

            // poison always rides in right behind another hit, the cooldown would eat every dose
            if (type != DamageType.Poison && Time.time - lastDamageTime < damageCooldown)
                return;

            amount = Lua.GLua.FilterDamage("PlayerTakeDamage", amount, amount, type.ToString(), damager);
            if (amount <= 0f) return;

            VibrationManager.DamageVibration(amount);

            // buzz the controllers so it hurts a little
            EZBHaptic.GPhysHaptics.PlayDamageHaptic(type, amount);

            lastDamageTime = Time.time;

            float shieldAbsorb = 0f;

            // HL2: armor does nothing for poison
            if (currentShield > 0f && type != DamageType.Poison)
            {
                float absorbAttempt = amount * 0.6f;
                shieldAbsorb = Mathf.Min(currentShield, absorbAttempt);
                currentShield -= shieldAbsorb;
            }

            float healthDamage = amount - shieldAbsorb;

            currentHealth -= healthDamage;
            if (currentHealth < 0f)
                currentHealth = 0f;

            Log.Info("GTHealth: Current health after damage: " + currentHealth);

            AudioClip clip = GetDamageSound(amount, type);
            if (clip != null)
                soundPlayer.PlayOneShot(clip);

            bool lethal = lastHitKilled = currentHealth <= 0f;
            if (lethal) ClearPoison();
            else if (type == DamageType.Poison) AddPoison(healthDamage);
            if (afterDamage != null)
            {
                try { afterDamage(lethal); }
                catch (Exception ex) { Log.Exception(ex, "GTHealth afterDamage callback"); }
            }
            if (lethal)
            {
                Lua.GLua.RunHook("PlayerDeath", damager);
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
                        // morphine time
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

            Log.Info("HEV: Morphine shot administered");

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
            Log.Info("HEV: Morphine effect expired");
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
            HEVSuit.Instance?.BatteryPickup();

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

            // each damage type gets its own little opinion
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

            if (currentHealth <= 15f || projectedHealth <= 15f)
                return HEVLines.NearDeath;

            if (currentHealth <= 30f)
                return HEVLines.HealthCritical;

            if (currentHealth <= 50f)
                return HEVLines.SeekMedic;

            // random ouch lines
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
