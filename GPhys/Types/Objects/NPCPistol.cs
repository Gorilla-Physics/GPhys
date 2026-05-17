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
                ShootLibrary.Instance.FireShot(BulletType.Pistol, shootPoint.position, finalPos, GorillaTagger.Instance.transform, null, 1, new List<Transform>() { this.transform });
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
