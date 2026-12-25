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
using System.Linq;
using System.Threading.Tasks;
using GPhys.Types.Maps.Source;
using GPhys.Types.Objects;
using UnityEngine;

internal static class SourceArrivalFixture
{
    internal static bool Requested => Environment.GetCommandLineArgs().Contains("-gphysSourceArrival");

    internal static async Task Verify(GActor actor, string label, bool run)
    {
        var body = (ISourceScriptBody)actor;
        var anim = body.ScriptAnimator;
        var agent = body.ScriptAgent;
        actor.SourceMapBlocksThinking = true;
        var start = actor.transform.position;
        Vector3 goal = start + Vector3.right * 3f;
        if (!body.ScriptMoveTo(goal, run, .15f))
            throw new Exception(label + " rejected the first leg");
        bool sawStride = false;
        for (int frame = 0; frame < 240 && body.ScriptEnRoute; frame++)
        {
            await Awaitable.NextFrameAsync();
            if (anim.GroundSpeed() > .05f && actor.Velocity.magnitude > .1f) sawStride = true;
        }
        if (!sawStride || body.ScriptEnRoute || Vector3.Distance(goal, actor.transform.position) > .35f)
            throw new Exception(label + " never reached its mark with a moving stride, activity " + actor.Activity);
        body.ScriptStopMoving();
        for (int frame = 0; frame < 10; frame++)
        {
            await Awaitable.NextFrameAsync();
            if (!agent.isStopped || agent.hasPath || anim.GroundSpeed() > .05f ||
                anim.Current == null || !anim.Current.activity.StartsWith("ACT_IDLE", StringComparison.Ordinal) ||
                !Mathf.Approximately(anim.StrideRate, 1f))
                throw new Exception($"{label} scripted hold frame {frame}, activity {anim.Current?.activity}, " +
                    $"stopped {agent.isStopped}, path {agent.hasPath}, speed {anim.GroundSpeed()}, rate {anim.StrideRate}");
        }

        if (!body.ScriptMoveTo(start, run, .15f)) throw new Exception(label + " failed to resume");
        for (int frame = 0; frame < 40 && anim.GroundSpeed() <= .05f; frame++)
            await Awaitable.NextFrameAsync();
        if (anim.GroundSpeed() <= .05f) throw new Exception(label + " did not resume the stride");
        body.ScriptRelease();
        if (anim.GroundSpeed() > .05f || !agent.isStopped) throw new Exception(label + " kept moving on cancel");

        if (!body.ScriptMoveTo(start, run, .15f)) throw new Exception(label + " rejected final leg");
        for (int frame = 0; frame < 40 && anim.GroundSpeed() <= .05f; frame++)
            await Awaitable.NextFrameAsync();
        if (anim.GroundSpeed() <= .05f) throw new Exception(label + " did not start final leg");
        if (!actor.SetActivity("ACT_IDLE", true)) throw new Exception(label + " missing idle");
        int authored = anim.Sequence;
        anim.Cycle = .4f;
        body.ScriptStopMoving();
        if (anim.Sequence != authored || !Mathf.Approximately(anim.Cycle, .4f))
            throw new Exception(label + " overwrote the next scripted sequence on stop");
        actor.SourceMapBlocksThinking = false;
        Debug.Log("Source arrival verified for " + label + ": stride, hold, resume, cancellation and sequence handoff.");
    }
}
