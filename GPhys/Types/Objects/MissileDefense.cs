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

using GPhys.Abstracts;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class MissileDefense : GNPC
    {
        public override string NpcClass => "Combine";

        public Transform Horz;
        public Transform Vert;
        public AudioSource audioSource;
        public AudioClip[] fireSound;
        public AudioSource turnLoop;
        public float turnSpeed = 95f;
        public Vector3 targetPos;
        public Rocket currentTarget;

        protected override void Start()
        {
            audioSource = GetComponent<AudioSource>();
            turnLoop = transform.FindBone("turnLoop").GetComponent<AudioSource>();
            fireSound = new AudioClip[]
            {
                PrecacheAsset<AudioClip>("ar1_dist1"),
                PrecacheAsset<AudioClip>("ar1_dist2")
            };
            Horz = transform.FindBone("Horz");
            Vert = transform.FindBone("Vert");
            base.Start();
        }

        public Vector3 EnemyShootPosition(Rocket pEnemy)
        {
            if (pEnemy == null)
            {
                return Vector3.zero;
            }
            Vector3 vPosition = pEnemy.transform.position;
            float flDist = (pEnemy.transform.position - transform.position).magnitude;
            Vector3 vPredVel = pEnemy.GetSmoothedVelocity() * 0.5f;
            if (flDist > vPredVel.magnitude)
            {
                vPosition += vPredVel;
            }
            return vPosition;
        }

        /*void CNPC_MissileDefense::FireCannons( void )
{
	// ----------------------------------------------
	//  Make sure I have an enemy
	// ----------------------------------------------
	if (GetEnemy() == NULL)
	{
		return;
	}

	// ----------------------------------------------
	//  Make sure I have ammo
	// ----------------------------------------------
	if( m_iAmmoLoaded < 1 )
	{
		return;
	}
	// ----------------------------------------------
	// Make sure gun it pointing in right direction	
	// ----------------------------------------------
	Vector vGunDir;
	GetGunAim( &vGunDir );
	Vector vTargetPos;
	EnemyShootPosition(GetEnemy(),&vTargetPos);

	Vector vTargetDir = vTargetPos - GetAbsOrigin();
	VectorNormalize( vTargetDir );

	float fDotPr = DotProduct( vGunDir, vTargetDir );
	if (fDotPr < 0.95)
	{
		return;
	}

	// ----------------------------------------------
	// Check line of sight
	// ----------------------------------------------
	trace_t tr;
	AI_TraceLine( GetEnemy()->EyePosition(), GetAbsOrigin(), MASK_SOLID_BRUSHONLY, this, COLLISION_GROUP_NONE, &tr);
	if (tr.fraction < 1.0)
	{
		return;
	}

	Vector vecRight;
	Vector vecDir;
	Vector vecCenter;
	AngleVectors( GetLocalAngles(), NULL, &vecRight, NULL );

	vecCenter = WorldSpaceCenter();

	if( GetEnemy() == NULL )
	{
		return;
	}

	bool fSound = false;
	if( random->RandomInt( 0, 3 ) == 0 )
	{
		fSound = true;
	}


	EmitSound( "NPC_MissileDefense.Attack" );

	Vector vecGun;
	QAngle vecAng;
	
	GetAttachment( MD_AP_LGUN, vecGun, vecAng );

	Vector vecTarget;
	EnemyShootPosition(GetEnemy(),&vecTarget);

	vecDir = vecTarget - vecCenter;
	VectorNormalize(vecDir);
	vecDir.x += random->RandomFloat( -NOISE, NOISE );
	vecDir.y += random->RandomFloat( -NOISE, NOISE );

	Vector vecStart = vecGun + vecDir * 110;
	Vector vecEnd	= vecGun + vecDir * 4096;
	UTIL_Tracer( vecStart, vecEnd, 0, TRACER_DONT_USE_ATTACHMENT, 3000 + random->RandomFloat( 0, 2000 ), fSound );

	vecDir = vecTarget - vecCenter;
	VectorNormalize(vecDir);
	vecDir.x += random->RandomFloat( -NOISE, NOISE );
	vecDir.y += random->RandomFloat( -NOISE, NOISE );
	vecDir.z += random->RandomFloat( -NOISE, NOISE );

	GetAttachment( MD_AP_RGUN, vecGun, vecAng );
	vecStart = vecGun + vecDir * 110;
	vecEnd = vecGun + vecDir * 4096;
	UTIL_Tracer( vecStart, vecEnd, 0, TRACER_DONT_USE_ATTACHMENT, 3000 + random->RandomFloat( 0, 2000 ) );

	m_iAmmoLoaded -= 2;

	if( m_iAmmoLoaded < 1 )
	{
		// Incite a reload.
		EmitSound( "NPC_MissileDefense.Reload" );
		m_flReloadedTime = gpGlobals->curtime + 0.3;
		return;
	}

	// Do damage to the missile based on distance.
	// if < 1, make damage 0.

	float flDist = (GetEnemy()->GetLocalOrigin() - vecGun).Length();
	float flDamage;

	flDamage = 4000 - flDist;

	flDamage /= 1000.0;

	if( flDamage > 0 )
	{
		if( flDist <= 1500 )
		{
			flDamage *= 2;
		}

		CTakeDamageInfo info( this, this, flDamage, DMG_MISSILEDEFENSE );
		CalculateBulletDamageForce( &info, GetAmmoDef()->Index("SMG1"), vecDir, GetEnemy()->GetAbsOrigin() );
		GetEnemy()->TakeDamage( info );
	}
}
*/
        public void FireCannons()
        {
            if (currentTarget == null)
            {
                return;
            }

            Vector3 vGunDir = Vert.forward;
            Vector3 vTargetPos = EnemyShootPosition(currentTarget);
            Vector3 vTargetDir = (vTargetPos - transform.position).normalized;

            // any of these noises
            if (fireSound.Length > 0)
            {
                audioSource.PlayOneShot(fireSound[UnityEngine.Random.Range(0, fireSound.Length)]);
            }

            Vector3 vecDir = vTargetDir;
            vecDir.x += UnityEngine.Random.Range(-0.1f, 0.1f);
            vecDir.y += UnityEngine.Random.Range(-0.1f, 0.1f);
            vecDir.z += UnityEngine.Random.Range(-0.1f, 0.1f);
            vecDir.Normalize();

            FireBulletAtRocket(transform.FindBone("L_Gun_AtchPnt"), vecDir);

            vecDir = vTargetDir;
            vecDir.x += UnityEngine.Random.Range(-0.1f, 0.1f);
            vecDir.y += UnityEngine.Random.Range(-0.1f, 0.1f);
            vecDir.z += UnityEngine.Random.Range(-0.1f, 0.1f);
            vecDir.Normalize();

            FireBulletAtRocket(transform.FindBone("R_Gun_AtchPnt"), vecDir);
        }

        protected internal override float PossessedAttackInterval => .13f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !ShootLibrary.Instance) return false;
            Vector3 start = EyePosition();
            ShootLibrary.Instance.FireShot(GPhys.Types.BulletType.AR2, start, start + aim * 100f, transform,
                damageMultiplier: ShootLibrary.Instance.ShotDamageMultiplier(GPhys.Types.BulletType.AR2, 25f));
            return true;
        }

        private void FireBulletAtRocket(Transform gunPoint, Vector3 direction)
        {
            Vector3 startPos = gunPoint.position + direction * 2.8f;
            Vector3 endPos = startPos + direction * 104f;

            if (Physics.Raycast(startPos, direction, out RaycastHit hit, 104f))
            {
                endPos = hit.point;
            }

            float flDist = (currentTarget.transform.position - gunPoint.position).magnitude;
            float flDamage = (102f - flDist) / 25.5f;

            if (flDamage > 0f)
            {
                if (flDist <= 38.25f)
                {
                    flDamage *= 2f;
                }

                currentTarget.TakeDamage(flDamage);
            }

            ShootLibrary.Instance.FireShot(
                BulletType.Defense,
                startPos,
                endPos,
                transform,
                null,
                1f,
                new List<Transform>() { transform }
            );
        }

        public override void Gib()
        {
            GameObject gibParents = transform.FindBone("missile_defense_gibs").gameObject;
            transform.FindBone("missile_defense").gameObject.SetActive(false);
            gibParents.SetActive(true);
            Rigidbody[] gibs = gibParents.GetComponentsInChildren<Rigidbody>();
            for(int i = 0; i < gibs.Length; i++)
            {
                gibs[i].AddExplosionForce(1000f, transform.position, 10f);
            }
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type)
        {
            if (CanTakeDamageOfType(type))
            {
                base.TakeDamage(damage, type);
            }
        }
        public override void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            if (CanTakeDamageOfType(type))
            {
                base.TakeDamage(damage, type, hitPoint, normalHit);
            }
        }

        public override bool CanTakeDamageOfType(GTHealth.DamageType type)
        {
            bool canWe = false;
            switch (type)
            {
                case GTHealth.DamageType.Blast:
                    canWe = true;
                    break;
            }
            return canWe;
        }

        public void LookAt(Vector3 pos)
        {
            Vector3 direction = pos - transform.position;
            Quaternion targetRotation = Quaternion.LookRotation(direction);

            float angleX = targetRotation.eulerAngles.x;
            float angleY = targetRotation.eulerAngles.y;

            float currentX = Vert.localEulerAngles.x;
            float currentY = Horz.localEulerAngles.y;

            float newX = Mathf.MoveTowardsAngle(currentX, angleX, turnSpeed * Time.deltaTime);
            float newY = Mathf.MoveTowardsAngle(currentY, angleY, turnSpeed * Time.deltaTime);

            Horz.localEulerAngles = new Vector3(270f, newY, 0f);
            Vert.localEulerAngles = new Vector3(newX, newY, 0f);

            if (Mathf.Abs(Mathf.DeltaAngle(currentX, newX)) > 0.01f || Mathf.Abs(Mathf.DeltaAngle(currentY, newY)) > 0.01f)
            {
                if (!turnLoop.isPlaying)
                    turnLoop.Play();
            }
            else
            {
                if (turnLoop.isPlaying)
                    turnLoop.Stop();
            }
        }

        public override string GetCurrentState()
        {
            return "Idle";
        }

        public override void HandleForceChangeState(string newState)
        {
            // yeah
        }

        protected override void HandleStateChange()
        {
            // yeah
        }

        protected override void OnDie()
        {
            Gib();
        }

        public void Update()
        {
            if (currentTarget != null)
            {
                LookAt(currentTarget.transform.position);
            }
        }

        protected override void Think()
        {
            if (IsDead)
            {
                return;
            }
            if (currentTarget != null && !Rocket.activeRockets.Contains(currentTarget))
            {
                currentTarget = null;
            }

            if (currentTarget == null)
            {
                if (turnLoop.isPlaying)
                {
                    turnLoop.Stop();
                }

                Rocket[] r = Rocket.activeRockets.ToArray();
                if (r.Length > 0)
                {
                    Rocket closest = null;
                    float closestDist = float.MaxValue;
                    for (int i = 0; i < r.Length; i++)
                    {
                        Vector3 dirToRocket = (r[i].transform.position - transform.position).normalized;
                        float dist = (r[i].transform.position - transform.position).sqrMagnitude;
                        if (dist < closestDist)
                        {
                            closest = r[i];
                            closestDist = dist;
                        }
                    }
                    if (closest != null)
                    {
                        currentTarget = closest;
                    }
                }
            }
            else
            {
                FireCannons();
            }
        }
    }
}
