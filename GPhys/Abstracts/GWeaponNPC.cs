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
using GPhys.Types.Objects;
using System;
using UnityEngine;

namespace GPhys.Abstracts
{
    public abstract class GWeaponNPC : MonoBehaviour
    {
        public GNPC owner;

        public Transform shootPoint;
        public float maxRange = 100f;
        public float damage = 25f;
        public float fireCooldown = 0.1f;
        public int maxAmmo = 30;
        public float reloadTime = 1.2f;

        protected int currentAmmo;
        protected bool canShoot = true;
        protected bool isReloading = false;
        protected float lastShotTime = 0f;

        protected virtual void Awake()
        {
            currentAmmo = maxAmmo;
        }

        public virtual int GetCurrentAmmo() => currentAmmo;
        public virtual int GetMaxAmmo() => maxAmmo;
        public virtual bool IsReloading() => isReloading;

        public virtual void Shoot()
        {
            if (!canShoot || isReloading || currentAmmo <= 0)
                return;

            lastShotTime = Time.time;
            currentAmmo--;

            // Raycast for hit detection
            if (shootPoint != null)
            {
                Ray ray = new Ray(shootPoint.position, shootPoint.forward);
                if (Physics.Raycast(ray, out RaycastHit hit, maxRange))
                {
                    ProcessHit(hit);
                }
            }

            if (currentAmmo <= 0)
                StartReload();
        }

        public virtual void StartReload()
        {
            if (isReloading || currentAmmo == maxAmmo)
                return;

            isReloading = true;
            Invoke(nameof(FinishReload), reloadTime);
        }

        protected virtual void FinishReload()
        {
            currentAmmo = maxAmmo;
            isReloading = false;
        }

        public virtual void ProcessHit(RaycastHit hit)
        {
            if (hit.collider.TryGetComponent<GNPC>(out var npc))
            {
                if (npc == owner)
                    return; 
                npc.TakeDamage(damage);
            }
            else if (hit.collider.TryGetComponent<ExplosiveObject>(out var explosive))
            {
                explosive.TryExplode();
            }

            // check if we are hitting the player (hit is close enough to the player)
            if(hit.point.isCloseTo(GorillaLocomotion.GTPlayer.Instance.bodyCollider.transform.position, 0.2f))
            {
                GTHealth.Instance.Damage(damage);
            }
        }
    }
}
