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

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.AI;

namespace GPhys.Types.Objects.Extensions
{
    public static class AgentExtensions
    {
        #region Jumping

        /* bool CAI_BaseNPC::IsJumpLegal( const Vector &startPos, const Vector &apex, const Vector &endPos, 
                               float maxUp, float maxDown, float maxDist ) const
        {
        if ((endPos.z - startPos.z) > maxUp + 0.1) 
        return false;
        if ((startPos.z - endPos.z) > maxDown + 0.1) 
        return false;

        if ((apex.z - startPos.z) > maxUp * 1.25 ) 
        return false;

        float dist = (startPos - endPos).Length();
        if ( dist > maxDist + 0.1) 
        return false;
        return true;
        }
        */
        public static bool IsJumpLegal(this NavMeshAgent agent, Vector3 startPos, Vector3 apex, Vector3 endPos, float maxUp, float maxDown, float maxDist)
        {
            if ((endPos.y - startPos.y) > maxUp + 0.1f)
                return false;
            if ((startPos.y - endPos.y) > maxDown + 0.1f)
                return false;
            if ((apex.y - startPos.y) > maxUp * 1.25f)
                return false;
            float dist = Vector3.Distance(startPos, endPos);
            if (dist > maxDist + 0.1f)
                return false;
            return true;
        }
        /*
         * Vector CAI_MoveProbe::CalcJumpLaunchVelocity(const Vector &startPos, const Vector &endPos, float flGravity, float *pminHeight, float maxHorzVelocity, Vector *pvecApex ) const
{
	// Get the height I have to jump to get to the target
	float	stepHeight = endPos.z - startPos.z;

	// get horizontal distance to target
	Vector targetDir2D	= endPos - startPos;
	targetDir2D.z = 0;
	float distance = VectorNormalize(targetDir2D);

	Assert( maxHorzVelocity > 0 );

	// get minimum times and heights to meet ideal horz velocity
	float minHorzTime = distance / maxHorzVelocity;
	float minHorzHeight = 0.5 * flGravity * (minHorzTime * 0.5) * (minHorzTime * 0.5);

	// jump height must be enough to hang in the air
	*pminHeight = MAX( *pminHeight, minHorzHeight );
	// jump height must be enough to cover the step up
	*pminHeight = MAX( *pminHeight, stepHeight );

	// time from start to apex
	float t0 = sqrt( ( 2.0 * *pminHeight) / flGravity );
	// time from apex to end
	float t1 = sqrt( ( 2.0 * fabs( *pminHeight - stepHeight) ) / flGravity );

	float velHorz = distance / (t0 + t1);

	Vector jumpVel = targetDir2D * velHorz;

	jumpVel.z = (float)sqrt(2.0f * flGravity * (*pminHeight));

	if (pvecApex)
	{
		*pvecApex = startPos + targetDir2D * velHorz * t0 + Vector( 0, 0, *pminHeight );
	}

	// -----------------------------------------------------------
	// Make the horizontal jump vector and add vertical component
	// -----------------------------------------------------------

	return jumpVel;
}
*/
        public static Vector3 CalcJumpLaunchVelocity(this NavMeshAgent agent, Vector3 startPos, Vector3 endPos, float gravity, ref float minHeight, float maxHorzVelocity, out Vector3 apex)
        {
            float stepHeight = endPos.y - startPos.y;
            Vector3 targetDir2D = endPos - startPos;
            targetDir2D.y = 0;
            float distance = targetDir2D.magnitude;
            if (maxHorzVelocity <= 0)
                throw new ArgumentException("maxHorzVelocity must be greater than 0");
            float minHorzTime = distance / maxHorzVelocity;
            float minHorzHeight = 0.5f * gravity * (minHorzTime * 0.5f) * (minHorzTime * 0.5f);
            minHeight = Mathf.Max(minHeight, minHorzHeight);
            minHeight = Mathf.Max(minHeight, stepHeight);
            float t0 = Mathf.Sqrt((2.0f * minHeight) / gravity);
            float t1 = Mathf.Sqrt((2.0f * Mathf.Abs(minHeight - stepHeight)) / gravity);
            float velHorz = distance / (t0 + t1);
            Vector3 jumpVel = targetDir2D.normalized * velHorz;
            jumpVel.y = Mathf.Sqrt(2.0f * gravity * minHeight);
            apex = startPos + targetDir2D.normalized * velHorz * t0 + new Vector3(0, minHeight, 0);
            return jumpVel;
        }

        /* void CAI_MoveProbe::JumpMoveLimit( const Vector &vecStart, const Vector &vecEnd, 
	unsigned int collisionMask, const CBaseEntity *pTarget, AIMoveTrace_t *pMoveTrace ) const
{
	pMoveTrace->vJumpVelocity.Init( 0, 0, 0 );

	float flDist = ComputePathDistance( NAV_JUMP, vecStart, vecEnd );

	if (!IsJumpLegal(vecStart, vecEnd, vecEnd))
	{
		pMoveTrace->fStatus = AIMR_ILLEGAL;
		pMoveTrace->flDistObstructed = flDist;
		return;
	}

	// --------------------------------------------------------------------------
	// Drop start and end vectors to the floor and check to see if they're legal
	// --------------------------------------------------------------------------
	Vector vecFrom;
	IterativeFloorPoint( vecStart, collisionMask, &vecFrom );

	Vector vecTo;
	IterativeFloorPoint( vecEnd, collisionMask, StepHeight() * 0.5, &vecTo );
	if (!CheckStandPosition( vecTo, collisionMask))
	{
		pMoveTrace->fStatus = AIMR_ILLEGAL;
		pMoveTrace->flDistObstructed = flDist;
		return;
	}

	if (vecFrom == vecTo)
	{
		pMoveTrace->fStatus = AIMR_ILLEGAL;
		pMoveTrace->flDistObstructed = flDist;
		return;
	}

	if ((vecFrom - vecTo).Length2D() == 0.0)
	{
		pMoveTrace->fStatus = AIMR_ILLEGAL;
		pMoveTrace->flDistObstructed = flDist;
		return;
	}

	// FIXME: add max jump velocity callback?  Look at the velocity in the jump animation?  use ideal running speed?
	float maxHorzVel = GetOuter()->GetMaxJumpSpeed();

	Vector gravity = Vector(0, 0, GetCurrentGravity() * GetOuter()->GetJumpGravity() );

	if ( gravity.z < 0.01 )
	{
		pMoveTrace->fStatus = AIMR_ILLEGAL;
		pMoveTrace->flDistObstructed = flDist;
		return;
	}

	// intialize error state to it being an illegal jump
	CBaseEntity *pObstruction = NULL;
	AIMoveResult_t fStatus = AIMR_ILLEGAL;
	float flDistObstructed = flDist;

	// initialize jump state
	float minSuccessfulJumpHeight = 1024.0;
	float minJumpHeight = 0.0;
	float minJumpStep = 1024.0;

	// initial jump, sets baseline for minJumpHeight
	Vector vecApex;
	Vector rawJumpVel = CalcJumpLaunchVelocity(vecFrom, vecTo, gravity.z, &minJumpHeight, maxHorzVel, &vecApex );
	float baselineJumpHeight = minJumpHeight;

	// FIXME: this is a binary search, which really isn't the right thing to do.  If there's a gap 
	// the npc can jump through, this won't reliably find it.  The only way I can think to do this is a 
	// linear search trying ever higher jumps until the gap is either found or the jump is illegal.
	do
	{
		rawJumpVel = CalcJumpLaunchVelocity(vecFrom, vecTo, gravity.z, &minJumpHeight, maxHorzVel, &vecApex );
		// DevMsg( "%.0f ", minJumpHeight );

		if (!IsJumpLegal(vecFrom, vecApex, vecTo))
		{
			// too high, try lower
			minJumpStep = minJumpStep / 2.0;
			minJumpHeight = minJumpHeight - minJumpStep;
		}
		else
		{
			// Calculate the total time of the jump minus a tiny fraction
			float jumpTime		= (vecFrom - vecTo).Length2D()/rawJumpVel.Length2D();
			float timeStep		= jumpTime / 10.0;	

			Vector vecTest = vecFrom;
			bool bMadeIt = true;

			// this sweeps out a rough approximation of the jump
			// FIXME: this won't reliably hit the apex
			for (float flTime = 0 ; flTime < jumpTime - 0.01; flTime += timeStep )
			{
				trace_t trace;

				// Calculate my position after the time step (average velocity over this time step)
				Vector nextPos = vecTest + (rawJumpVel - 0.5 * gravity * timeStep) * timeStep;

				TraceHull( vecTest, nextPos, collisionMask, &trace );

				if (trace.startsolid || trace.fraction < 0.99) // FIXME: getting inconsistant trace fractions, revisit after Jay resolves collision eplisons
				{
					// NDebugOverlay::Box( trace.endpos, WorldAlignMins(), WorldAlignMaxs(), 255, 255, 0, 0, 10.0 );
					
					// save error state
					pObstruction = trace.m_pEnt;
					fStatus = AIComputeBlockerMoveResult( pObstruction );
					flDistObstructed = ComputePathDistance( NAV_JUMP, vecTest, vecTo );

					if (trace.plane.normal.z < 0.0)
					{
						// hit a ceiling looking thing, too high, try lower
						minJumpStep = minJumpStep / 2.0;
						minJumpHeight = minJumpHeight - minJumpStep;
					}
					else
					{
						// hit wall looking thing, try higher
						minJumpStep = minJumpStep / 2.0;
						minJumpHeight += minJumpStep;
					}
					
					if ( ai_moveprobe_jump_debug.GetBool() )
					{
						NDebugOverlay::Line( vecTest, nextPos, 255, 0, 0, true, 2.0f );
					}

					bMadeIt = false;
					break;
				}
				else
				{
					if ( ai_moveprobe_jump_debug.GetBool() )
					{
						NDebugOverlay::Line( vecTest, nextPos, 0, 255, 0, true, 2.0f );
					}
				}

				rawJumpVel	= rawJumpVel - gravity * timeStep;
				vecTest		= nextPos;
			}

			if (bMadeIt)
			{
				// made it, try lower
				minSuccessfulJumpHeight = minJumpHeight;
				minJumpStep = minJumpStep / 2.0;
				minJumpHeight -= minJumpStep;
			}
		}
	}
	while (minJumpHeight > baselineJumpHeight && minJumpHeight <= 1024.0 && minJumpStep >= 16.0);

	// DevMsg( "(%.0f)\n", minSuccessfulJumpHeight );

	if (minSuccessfulJumpHeight != 1024.0)
	{
		// Get my jump velocity
		pMoveTrace->vJumpVelocity = CalcJumpLaunchVelocity(vecFrom, vecTo, gravity.z, &minSuccessfulJumpHeight, maxHorzVel, &vecApex );
	}
	else
	{
		// ----------------------------------------------------------
		// If blocked by an npc remember
		// ----------------------------------------------------------
		pMoveTrace->pObstruction = pObstruction;
		pMoveTrace->vHitNormal	= vec3_origin;
		pMoveTrace->fStatus = fStatus;
		pMoveTrace->flDistObstructed = flDistObstructed;
	}
}*/
        public class AIMoveTrace
        {
            public Vector3 vJumpVelocity;
            public GameObject pObstruction;
            public Vector3 vHitNormal;
            public int fStatus;
            public float flDistObstructed;
        }

        public static AIMoveTrace JumpMoveLimit(this NavMeshAgent agent, Vector3 startPos, Vector3 endPos, LayerMask collisionMask, GameObject target, float maxUp, float maxDown, float maxDist)
        {
            var moveTrace = new AIMoveTrace
            {
                vJumpVelocity = Vector3.zero,
                pObstruction = null,
                vHitNormal = Vector3.zero,
                fStatus = 0,
                flDistObstructed = Vector3.Distance(startPos, endPos)
            };
            if (!agent.IsJumpLegal(startPos, endPos, endPos, maxUp, maxDown, maxDist))
            {
                moveTrace.fStatus = -1; // AIMR_ILLEGAL
                moveTrace.flDistObstructed = Vector3.Distance(startPos, endPos);
                return moveTrace;
            }

            // Drop start and end to the floor
            Vector3 vecFrom = IterativeFloorPoint(startPos, collisionMask);
            Vector3 vecTo = IterativeFloorPoint(endPos, collisionMask);

            if (!CheckStandPosition(vecTo, collisionMask))
            {
                moveTrace.fStatus = -1;
                moveTrace.flDistObstructed = Vector3.Distance(startPos, endPos);
                return moveTrace;
            }

            if (vecFrom == vecTo || (new Vector2(vecFrom.x, vecFrom.z) - new Vector2(vecTo.x, vecTo.z)).magnitude == 0f)
            {
                moveTrace.fStatus = -1;
                moveTrace.flDistObstructed = Vector3.Distance(startPos, endPos);
                return moveTrace;
            }

            float maxHorzVel = agent.speed > 0 ? agent.speed : 7.0f;
            float gravity = Mathf.Abs(Physics.gravity.y);

            if (gravity < 0.01f)
            {
                moveTrace.fStatus = -1;
                moveTrace.flDistObstructed = Vector3.Distance(startPos, endPos);
                return moveTrace;
            }

            GameObject pObstruction = null;
            int fStatus = -1;
            float flDistObstructed = Vector3.Distance(startPos, endPos);

            float minSuccessfulJumpHeight = 1024.0f;
            float minJumpHeight = 0.0f;
            float minJumpStep = 1024.0f;

            Vector3 vecApex;
            float baselineJumpHeight = minJumpHeight;
            Vector3 rawJumpVel = agent.CalcJumpLaunchVelocity(vecFrom, vecTo, gravity, ref minJumpHeight, maxHorzVel, out vecApex);
            baselineJumpHeight = minJumpHeight;

            do
            {
                rawJumpVel = agent.CalcJumpLaunchVelocity(vecFrom, vecTo, gravity, ref minJumpHeight, maxHorzVel, out vecApex);

                if (!agent.IsJumpLegal(vecFrom, vecApex, vecTo, maxUp, maxDown, maxDist))
                {
                    minJumpStep = minJumpStep / 2.0f;
                    minJumpHeight = minJumpHeight - minJumpStep;
                }
                else
                {
                    float jumpTime = (new Vector2(vecFrom.x, vecFrom.z) - new Vector2(vecTo.x, vecTo.z)).magnitude / new Vector2(rawJumpVel.x, rawJumpVel.z).magnitude;
                    float timeStep = jumpTime / 10.0f;

                    Vector3 vecTest = vecFrom;
                    bool bMadeIt = true;
                    Vector3 jumpVelStep = rawJumpVel;

                    for (float flTime = 0; flTime < jumpTime - 0.01f; flTime += timeStep)
                    {
                        Vector3 nextPos = vecTest + (jumpVelStep - 0.5f * Vector3.up * gravity * timeStep) * timeStep;

                        RaycastHit hit;
                        bool collided = Physics.CapsuleCast(vecTest, vecTest + Vector3.up * agent.height, agent.radius, (nextPos - vecTest).normalized, out hit, (nextPos - vecTest).magnitude, collisionMask);

                        if (collided)
                        {
                            pObstruction = hit.collider.gameObject;
                            fStatus = -1;
                            flDistObstructed = Vector3.Distance(vecTest, vecTo);

                            if (hit.normal.y < 0.0f)
                            {
                                minJumpStep = minJumpStep / 2.0f;
                                minJumpHeight = minJumpHeight - minJumpStep;
                            }
                            else
                            {
                                minJumpStep = minJumpStep / 2.0f;
                                minJumpHeight += minJumpStep;
                            }

                            bMadeIt = false;
                            break;
                        }

                        jumpVelStep = jumpVelStep - Vector3.up * gravity * timeStep;
                        vecTest = nextPos;
                    }

                    if (bMadeIt)
                    {
                        minSuccessfulJumpHeight = minJumpHeight;
                        minJumpStep = minJumpStep / 2.0f;
                        minJumpHeight -= minJumpStep;
                    }
                }
            }
            while (minJumpHeight > baselineJumpHeight && minJumpHeight <= 1024.0f && minJumpStep >= 16.0f);

            if (minSuccessfulJumpHeight != 1024.0f)
            {
                moveTrace.vJumpVelocity = agent.CalcJumpLaunchVelocity(vecFrom, vecTo, gravity, ref minSuccessfulJumpHeight, maxHorzVel, out vecApex);
            }
            else
            {
                moveTrace.pObstruction = pObstruction;
                moveTrace.vHitNormal = Vector3.zero;
                moveTrace.fStatus = fStatus;
                moveTrace.flDistObstructed = flDistObstructed;
            }

            return moveTrace;
        }

        private static Vector3 IterativeFloorPoint(Vector3 pos, LayerMask mask)
        {
            RaycastHit hit;
            if (Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, out hit, 5f, mask))
                return hit.point;
            return pos;
        }

        private static bool CheckStandPosition(Vector3 pos, LayerMask mask)
        {
            return !Physics.CheckSphere(pos + Vector3.up * 0.5f, 0.3f, mask);
        }
        #endregion
    }
}