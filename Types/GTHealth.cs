using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public class GTHealth : MonoBehaviour
    {
        public static GTHealth Instance { get; private set; }

        public float maxHealth = 100f;
        public float currentHealth = 100;

        public AudioSource soundPlayer;

        public AudioClip[] weakDamage;
        public AudioClip[] mediumDamage;
        public AudioClip[] strongDamage;
        public AudioClip deathSound;

        private float lastDamageTime = -999f;
        private float damageCooldown = 0.5f;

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

        public void Damage(float amount)
        {
            Debug.Log($"GTHealth: Current health before damage: {currentHealth}");

            if (Time.time - lastDamageTime < damageCooldown)
                return;

            lastDamageTime = Time.time;

            currentHealth -= amount;

            if (currentHealth < 0f)
                currentHealth = 0f;

            Debug.Log("GTHealth: Current health after damage: " + currentHealth);

            AudioClip clip = GetDamageSound(amount);
            if (clip != null)
            {
                soundPlayer.PlayOneShot(clip);
            }
            else
            {
                Debug.LogWarning("No damage sound clip found for damage amount: " + amount);
            }

            if (currentHealth <= 0f)
            {
                DeathMGR.KillPlayer();
            }
        }

        public void Heal(float amount)
        {
            currentHealth += amount;
            if (currentHealth > maxHealth)
            {
                currentHealth = maxHealth;
            }
        }
        private AudioClip GetDamageSound(float amount)
        {
            AudioClip[] pool;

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
    }
}
