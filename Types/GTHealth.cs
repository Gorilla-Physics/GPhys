using System;
using UnityEngine;

namespace GPhys.Types
{
    public class GTHealth : MonoBehaviour
    {
        public static GTHealth Instance { get; private set; }

        public enum DamageType
        {
            Normal,
            Acid,
            Fire,
            Electric,
        }

        public float maxHealth = 100f;
        public float currentHealth = 100;

        public AudioSource soundPlayer;

        public AudioClip[] weakDamage;
        public AudioClip[] mediumDamage;
        public AudioClip[] strongDamage;
        public AudioClip deathSound;

        private float lastDamageTime = -999f;
        private float damageCooldown = 0.5f;

        private float hevVoiceCooldown = 4f;
        private float lastHEVVoiceTime = -999f;

        public static float LastPlayerSpawnTime = -100f;
        public static float PlayerSpawnProtectionDuration = 2f;

        public bool godMode = false;

        public static void SetInstance(GTHealth instance)
        {
            if (Instance == null)
            {
                Instance = instance;
            }
            else
            {
                Debug.LogWarning("GTHealth instance already set. Ignoring new instance.");
            }
        }

        public float GetHealthPercentage(float min, float max)
        {
            if (max == min)
                return 0f;

            float normalized = (currentHealth - 0f) / (maxHealth - 0f);
            return Mathf.Lerp(min, max, Mathf.Clamp01(normalized));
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

        public void Damage(float amount, DamageType type = DamageType.Normal)
        {
            if (godMode)
                return;

            Debug.Log($"GTHealth: Current health before damage: {currentHealth}");

            if (Time.time - lastDamageTime < damageCooldown)
                return;

            VibrationManager.DamageVibration(amount);

            lastDamageTime = Time.time;

            currentHealth -= amount;

            if (currentHealth < 0f)
                currentHealth = 0f;

            Debug.Log("GTHealth: Current health after damage: " + currentHealth);

            AudioClip clip = GetDamageSound(amount, type);
            if (clip != null)
            {
                soundPlayer.PlayOneShot(clip);
            }
            else
            {
                Debug.LogWarning("No damage sound clip found for damage amount: " + amount);
            }

            string hevSound = GetHEVDamageName(amount, type);

            if (!string.IsNullOrEmpty(hevSound) && Time.time - lastHEVVoiceTime >= hevVoiceCooldown)
            {
                HEVSuit.Instance.PlaySound(hevSound);
                lastHEVVoiceTime = Time.time;
            }

            if (currentHealth <= 0f)
            {
                DeathMGR.KillPlayer();
            }

            VRGUI.Instance.UpdateHealth(currentHealth);
        }

        public void Heal(float amount)
        {
            currentHealth += amount;
            if (currentHealth > maxHealth)
            {
                currentHealth = maxHealth;
            }
            VRGUI.Instance.UpdateHealth(currentHealth);
        }

        private AudioClip GetDamageSound(float amount, DamageType type)
        {
            AudioClip[] pool;

            if (type == DamageType.Acid || type == DamageType.Electric)
            {
                pool = strongDamage;
            }
            else
            {
                if (amount < 10f)
                {
                    pool = weakDamage;
                }
                else if (amount < 30f)
                {
                    pool = mediumDamage;
                }
                else
                {
                    pool = strongDamage;
                }
            }

            if (pool == null || pool.Length == 0)
            {
                Debug.LogWarning("Damage sound pool is empty for amount: " + amount);
                return null;
            }

            var clip = pool[UnityEngine.Random.Range(0, pool.Length)];
            if (clip == null)
            {
                Debug.LogWarning("Damage clip is null in pool for amount: " + amount);
            }

            return clip;
        }

        public string GetHEVDamageName(float amt, DamageType type)
        {
            float projectedHealth = currentHealth - amt;

            if (currentHealth == 0)
            {
                return "";
            }
            if(type == DamageType.Acid)
            {
                return "chemical_detected";
            }
            if (type == DamageType.Fire)
            {
                return "heat_damage";
            }
            if (type == DamageType.Electric)
            {
                return "shock_damage";
            }

            if (projectedHealth <= 5f)
                return "near_death";

            if (projectedHealth <= 10f)
                return "seek_medic";

            if (amt >= 60f || projectedHealth <= 20f)
                return "internal_bleeding";

            if (amt >= 45f)
                return UnityEngine.Random.value > 0.5f ? "major_fracture" : "major_lacerations";

            if (amt >= 30f)
                return UnityEngine.Random.value > 0.5f ? "minor_fracture" : "minor_lacerations";

            return "";
        }
    }
}
