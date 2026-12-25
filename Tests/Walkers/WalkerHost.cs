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

using System.Collections.Generic;
using GPhys.Types.Objects;
using UnityEngine;
using UnityEngine.Animations.Rigging;

public class WalkerHost : MonoBehaviour, ILegIKHost
{
    public Animator animator;
    public bool moving;
    public float probeCeiling;
    public float baseOffset;
    public readonly List<LegIK> legs = new List<LegIK>();
    public readonly Dictionary<LegIK, Transform> tips = new Dictionary<LegIK, Transform>();
    public readonly Dictionary<LegIK, int> curvePlants = new Dictionary<LegIK, int>();
    public int proceduralPlants;
    public System.Action onLateUpdate;

    private void LateUpdate() => onLateUpdate?.Invoke();

    public Transform LegRoot => transform;
    public Animator LegAnimator => animator;
    public bool LegIKSuspended => false;
    public bool UseContactCurves => moving;
    public float LegGroundHeight => transform.position.y - baseOffset;
    public float LegProbeCeiling => probeCeiling;
    public LayerMask LegGroundMask => ~0;
    public bool IgnoreLegHit(Collider c) => c.transform.IsChildOf(transform);

    public void OnLegPlant(LegIK leg, Vector3 point, bool procedural)
    {
        if (procedural) proceduralPlants++;
        else curvePlants[leg] = curvePlants.TryGetValue(leg, out int n) ? n + 1 : 1;
    }

    public void OnLegLift(LegIK leg) { }

    public void AddLeg(string bone, string curve, LegTuning tuning)
    {
        Transform t = Find(transform, bone);
        if (!t) throw new System.InvalidOperationException($"Missing leg bone {bone}.");
        LegIK leg = t.gameObject.AddComponent<LegIK>();
        leg.Tune(tuning);
        legs.Add(leg);
        curvePlants[leg] = 0;
        leg.hideFlags = HideFlags.None;
        pending.Add((leg, curve));
    }

    private readonly List<(LegIK leg, string curve)> pending = new List<(LegIK, string)>();

    public void BindLegs()
    {
        LegIK[] group = legs.ToArray();
        foreach (var (leg, curve) in pending)
        {
            Transform sphere = leg.transform.childCount > 0 ? leg.transform.GetChild(0) : null;
            foreach (TwoBoneIKConstraint ik in GetComponentsInChildren<TwoBoneIKConstraint>(true))
                if (ik.data.target == sphere)
                    tips[leg] = ik.data.tip;
            foreach (ChainIKConstraint ik in GetComponentsInChildren<ChainIKConstraint>(true))
                if (ik.data.target == sphere)
                    tips[leg] = ik.data.tip;
        }
        foreach (var (leg, curve) in pending)
            leg.Bind(this, curve, group);
        if (tips.Count != legs.Count)
            throw new System.InvalidOperationException($"Only found {tips.Count} of {legs.Count} IK chains for the leg targets.");
    }

    public static Transform Find(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }
}
