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

using GPhys.Types.Maps.GoldSrc;
using UnityEngine;

namespace GPhys.Types.Objects.Healers
{
    public class Battery : MonoBehaviour
    {
        public const float SkBattery = 15f;
        private bool used;

        public void OnTriggerEnter(Collider other) => TryPickup(other);
        public void OnTriggerStay(Collider other) => TryPickup(other);
        public void OnCollisionEnter(Collision collision) => TryPickup(collision.collider);

        private void TryPickup(Collider other)
        {
            if (used || !IsLocalPlayer(other) || !MyTouch()) return;
            used = true;
            Destroy(gameObject);
        }

        protected virtual bool MyTouch()
        {
            var health = GTHealth.Instance;
            if (health == null || health.currentShield >= health.maxShield) return false;
            health.PowerUpShield(SkBattery);
            return true;
        }

        internal static bool IsLocalPlayer(Collider other)
        {
            var tagger = GorillaTagger.Instance;
            if (!other || !tagger) return false;
            return other == tagger.bodyCollider || other == tagger.headCollider ||
                   other.transform.root == tagger.transform.root || GameBindings.IsPlayer(other.gameObject);
        }

        internal static void PlayPickup(string clipPath)
        {
            var clip = PrecacheAsset<AudioClip>(clipPath);
            var head = GorillaTagger.Instance ? GorillaTagger.Instance.headCollider.transform : null;
            if (clip && head) AudioSource.PlayClipAtPoint(clip, head.position);
        }
    }

    public class HealthKit : Battery
    {
        public const float SkHealthKit = 25f;
        public const string TouchSound = "Assets/BundledAssets/GPhys/Audio/Player/HEV/smallmedkit1.wav";

        protected override bool MyTouch()
        {
            var health = GTHealth.Instance;
            if (health == null || health.currentHealth <= 0f || health.currentHealth >= health.maxHealth) return false;
            health.Heal(SkHealthKit);
            PlayPickup(TouchSound);
            return true;
        }
    }
}
