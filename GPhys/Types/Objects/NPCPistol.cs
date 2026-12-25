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

using System;
using UnityEngine;
using GPhys.Abstracts;
using System.Collections.Generic;

namespace GPhys.Types.Objects
{
    public class NPCPistol : GWeaponNPC
    {
        public AudioSource audioSource;
        public AudioClip[] shootSounds;
        public AudioClip[] emptyClickSounds;
        public ParticleSystem muzzleFlash;

        protected override void Awake()
        {
            base.Awake();
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();
        }

        public override void Shoot()
        {
            if (!canShoot || isReloading || currentAmmo <= 0)
            {
                PlayEmptyClick();
                return;
            }

            lastShotTime = Time.time;
            currentAmmo--;
            canShoot = false;

            PlayRandomSound(shootSounds);

            if (shootPoint != null)
            {
                if (muzzleFlash != null)
                    muzzleFlash.Play();
                Vector3 finalPos = shootPoint.position + shootPoint.forward * maxRange;
                if (
                    Physics.Raycast(
                        shootPoint.position,
                        shootPoint.forward,
                        out RaycastHit hit,
                        maxRange
                    )
                )
                {
                    finalPos = hit.point;
                }
                ShootLibrary.Instance.FireShot(BulletType.Pistol, shootPoint.position, finalPos, owner ? owner.transform : transform,
                    null, ShootLibrary.Instance.ShotDamageMultiplier(BulletType.Pistol, 3f), new List<Transform> { transform });
            }

            if (currentAmmo <= 0)
                StartReload();

            Invoke(nameof(ResetCanShoot), fireCooldown);
        }

        private void ResetCanShoot()
        {
            canShoot = true;
        }

        private void PlayEmptyClick()
        {
            PlayRandomSound(emptyClickSounds);
        }

        private void PlayRandomSound(AudioClip[] sounds)
        {
            if (audioSource != null && sounds != null && sounds.Length > 0)
            {
                AudioClip clip = sounds[UnityEngine.Random.Range(0, sounds.Length)];
                audioSource.PlayOneShot(clip);
            }
        }
    }
}
