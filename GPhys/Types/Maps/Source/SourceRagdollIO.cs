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
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourcePropModels
    {
        private sealed class DollData
        {
            internal readonly Dictionary<int, MapEntity> Solids = new();
            internal readonly List<MapEntity> Joints = new();
            internal readonly HashSet<(int, int)> Touching = new();
            internal bool HasRules;
        }

        private readonly Dictionary<string, DollData> dolls = new();

        // the text at the end of a .phy. solids, joints, and which limbs are allowed to slap each other.
        private DollData ReadDoll(string name)
        {
            if (dolls.TryGetValue(name, out var known)) return known;
            var doll = dolls[name] = new DollData();
            var phy = content.Read(name.Substring(0, name.Length - 4) + ".phy");
            if (phy == null || phy.Length < 20) return doll;
            int offset = Int(phy, 0), count = Int(phy, 8);
            for (int i = 0; i < count && offset + 4 <= phy.Length && Int(phy, offset) > 0; i++) offset += 4 + Int(phy, offset);
            if (offset < 16 || offset >= phy.Length) return doll;
            var tokens = MapKeyValues.Tokenize(Encoding.UTF8.GetString(phy, offset, phy.Length - offset));
            for (int i = 0; i + 1 < tokens.Count; i++)
            {
                if (tokens[i + 1] != "{") continue;
                string kind = tokens[i].ToLowerInvariant();
                var block = new MapEntity();
                for (i += 2; i + 1 < tokens.Count && tokens[i] != "}"; i += 2)
                {
                    if (kind == "collisionrules" && tokens[i].Equals("collisionpair", StringComparison.OrdinalIgnoreCase))
                    {
                        string[] pair = tokens[i + 1].Split(',');
                        if (pair.Length == 2 && int.TryParse(pair[0], out int a) && int.TryParse(pair[1], out int b))
                            doll.Touching.Add((Math.Min(a, b), Math.Max(a, b)));
                    }
                    else block[tokens[i]] = tokens[i + 1];
                }
                if (kind == "solid") doll.Solids[(int)block.Number("index", doll.Solids.Count)] = block;
                else if (kind == "ragdollconstraint") doll.Joints.Add(block);
                else if (kind == "collisionrules") doll.HasRules = true;
            }
            return doll;
        }

        // ragdoll_shared.cpp and CRagdollProp::InitRagdoll. root first, everybody else hangs off somebody.
        internal Rigidbody[] Ragdoll(GameObject obj, string name, int skin, string pose)
        {
            name = SourceContent.Normalize(name);
            var doll = ReadDoll(name);
            if (doll.Solids.Count < 2 || Rig(obj, name, skin) is not { } rig) return null;
            rig.enabled = false;
            rig.Play("ACT_DIERAGDOLL");
            rig.Pose();

            var data = rig.Data;
            var bones = new Dictionary<int, int>();
            var parts = new SortedDictionary<int, Rigidbody>();
            var shapes = new Dictionary<int, List<Collider>>();
            foreach (var (index, solid) in doll.Solids)
            {
                int bone = Array.FindIndex(data.Bones, item => item.Name.Equals(solid.Get("name"), StringComparison.OrdinalIgnoreCase));
                if (bone < 0) continue;
                var own = shapes[index] = new List<Collider>();
                foreach (var hull in Hulls(name))
                {
                    if (!hullBones.TryGetValue(hull, out var home) || !home.Bone.Equals(solid.Get("name"), StringComparison.OrdinalIgnoreCase)) continue;
                    var local = SourceRigData.Convert(home.Pose).inverse;
                    var part = new GameObject(BoneHull) { layer = obj.layer };
                    part.transform.SetParent(rig.Bones[bone], false);
                    part.transform.SetLocalPositionAndRotation(local.GetColumn(3), local.rotation);
                    var collider = part.AddComponent<MeshCollider>();
                    collider.convex = true;
                    collider.sharedMesh = hull;
                    own.Add(collider);
                }
                var body = rig.Bones[bone].gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.mass = Mathf.Max(.1f, solid.Number("mass", 1f));
                body.linearDamping = solid.Number("damping");
                body.angularDamping = solid.Number("rotdamping");
                body.maxDepenetrationVelocity = 2f;
                body.solverIterations = 12;
                bones[index] = bone;
                parts[index] = body;
            }
            if (parts.Count < 2) return null;

            var positions = Array.ConvertAll(rig.Bones, bone => bone.localPosition);
            var rotations = Array.ConvertAll(rig.Bones, bone => bone.localRotation);
            var parents = new Dictionary<int, (int Index, Vector3 Offset)>();
            foreach (var limits in doll.Joints)
            {
                int parent = (int)limits.Number("parent", -1), child = (int)limits.Number("child", -1);
                if (parent == child || !parts.TryGetValue(parent, out var holder) || !parts.TryGetValue(child, out var limb) || parents.ContainsKey(child)) continue;
                var rest = SourceRigData.Convert(data.Bones[bones[parent]].InverseBind) * SourceRigData.Convert(data.Bones[bones[child]].InverseBind).inverse;
                Vector3 offset = rest.GetColumn(3);
                parents[child] = (parent, offset);
                Bend(holder, limb, offset, rest.rotation, limits);
            }
            for (int i = 0; i < rig.Bones.Length; i++) rig.Bones[i].SetLocalPositionAndRotation(positions[i], rotations[i]);

            // "0,pitch yaw roll,1,pitch yaw roll": somebody at valve arranged every one of these bodies by hand.
            string[] angles = pose.Split(',');
            for (int i = 0; i + 1 < angles.Length; i += 2)
            {
                if (!int.TryParse(angles[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int index) || !parts.TryGetValue(index, out var body) ||
                    !new MapEntity { ["angles"] = angles[i + 1].Trim() }.TryGetVector("angles", out var turn)) continue;
                body.transform.SetPositionAndRotation(parents.TryGetValue(index, out var parent)
                    ? parts[parent.Index].transform.TransformPoint(parent.Offset) : obj.transform.position, Rotation(turn));
            }

            foreach (var (first, left) in shapes)
                foreach (var (second, right) in shapes)
                {
                    if (first >= second) continue;
                    bool joined = parents.TryGetValue(first, out var a) && a.Index == second || parents.TryGetValue(second, out var b) && b.Index == first;
                    if (doll.HasRules ? doll.Touching.Contains((first, second)) : !joined) continue;
                    foreach (var one in left)
                        foreach (var other in right) Physics.IgnoreCollision(one, other);
                }
            if (obj.TryGetComponent<SkinnedMeshRenderer>(out var skinned) && skinned.sharedMesh)
            {
                // the mesh follows the body around and the body can be curled up any way it likes.
                skinned.updateWhenOffscreen = false;
                skinned.rootBone = parts[FirstKey(parts)].transform;
                skinned.localBounds = new Bounds(Vector3.zero, Vector3.one * (skinned.sharedMesh.bounds.size.magnitude * 1.5f));
            }
            Physics.SyncTransforms();
            foreach (var (index, body) in parts)
            {
                float inertia = doll.Solids[index].Number("inertia", 1f);
                if (inertia > 1f) body.inertiaTensor *= inertia;
            }
            var result = new Rigidbody[parts.Count];
            parts.Values.CopyTo(result, 0);
            return result;
        }

        private static int FirstKey(SortedDictionary<int, Rigidbody> parts)
        {
            foreach (int key in parts.Keys) return key;
            return 0;
        }

        // unity only takes lopsided limits on one axis. starting the joint halfway makes all three of them even.
        private static void Bend(Rigidbody parent, Rigidbody child, Vector3 offset, Quaternion rest, MapEntity limits)
        {
            var half = new Vector3(Half("x"), Half("y"), Half("z"));
            var middle = new Vector3(Middle("x"), Middle("y"), Middle("z"));
            var bent = rest * Quaternion.AngleAxis(-middle.z, Vector3.up) * Quaternion.AngleAxis(-middle.y, Vector3.forward) *
                Quaternion.AngleAxis(-middle.x, Vector3.right);
            child.transform.SetPositionAndRotation(parent.transform.TransformPoint(offset), parent.transform.rotation * bent);
            Physics.SyncTransforms();
            int widest = half.x >= half.y && half.x >= half.z ? 0 : half.y >= half.z ? 1 : 2, second = (widest + 1) % 3, third = (widest + 2) % 3;
            var joint = child.gameObject.AddComponent<ConfigurableJoint>();
            joint.autoConfigureConnectedAnchor = false;
            joint.axis = Axis(widest);
            joint.secondaryAxis = Axis(second);
            joint.connectedBody = parent;
            joint.anchor = Vector3.zero;
            joint.connectedAnchor = offset;
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
            joint.angularXMotion = Freedom(half[widest]);
            joint.angularYMotion = Freedom(half[second]);
            joint.angularZMotion = Freedom(half[third]);
            joint.lowAngularXLimit = new SoftJointLimit { limit = -Mathf.Min(177f, half[widest]) };
            joint.highAngularXLimit = new SoftJointLimit { limit = Mathf.Min(177f, half[widest]) };
            joint.angularYLimit = new SoftJointLimit { limit = Mathf.Min(177f, half[second]) };
            joint.angularZLimit = new SoftJointLimit { limit = Mathf.Min(177f, half[third]) };
            joint.projectionMode = JointProjectionMode.PositionAndRotation;
            joint.projectionDistance = .05f;
            joint.projectionAngle = 20f;
            joint.enablePreprocessing = false;

            float Half(string axis) => Mathf.Abs(limits.Number(axis + "max") - limits.Number(axis + "min")) * .5f;
            float Middle(string axis) => (limits.Number(axis + "max") + limits.Number(axis + "min")) * .5f;
            static ConfigurableJointMotion Freedom(float amount) => amount < 1f ? ConfigurableJointMotion.Locked : ConfigurableJointMotion.Limited;
            // source x, y, z in unity's idea of a bone.
            static Vector3 Axis(int index) => index == 0 ? Vector3.right : index == 1 ? Vector3.forward : Vector3.up;
        }
    }

    // server/physics_prop_ragdoll.cpp. half the bodies in city 17 are one of these.
    internal sealed partial class SourceEntityIO
    {
        private const uint DollDebris = 4, DollFrozen = 0x4000, DollAsleep = 0x10000;
        private readonly Dictionary<Actor, Rigidbody[]> mapDolls = new();
        internal IReadOnlyDictionary<Actor, Rigidbody[]> MapDolls => mapDolls;
        internal GameObject PlayerObject;

        private void ActivateRagdolls(IEnumerable<Actor> added)
        {
            foreach (var actor in added)
                if (actor.Entity.Kind == "prop_ragdoll" && !actor.TemplateOnly && !actor.Removed && !mapDolls.ContainsKey(actor)) DropBody(actor);
        }

        private void DropBody(Actor actor)
        {
            if (visualGeometry == null || !actor.Object) return;
            string model = actor.Entity.Keys.Get("model");
            var parts = visualGeometry.Ragdoll(actor.Object, model, (int)actor.Entity.Keys.Number("skin"), actor.Entity.Keys.Get("angleoverride"));
            bool debris = actor.Entity.HasFlag(DollDebris), asleep = actor.Entity.HasFlag(DollAsleep);
            if (parts == null)
            {
                visualGeometry.AddCollision(actor.Object, model);
                if (MakePhysical(actor, asleep, debris, 0f) && actor.Object.TryGetComponent<Rigidbody>(out var single)) parts = new[] { single };
                else return;
            }
            else
            {
                foreach (var part in parts)
                {
                    foreach (var shape in part.GetComponentsInChildren<Collider>())
                    {
                        // the limbs further down have their own body and get their own turn.
                        if (shape.attachedRigidbody != part || !debris) continue;
                        SourceCollision.Set(shape.gameObject, SourceMask.Physics | SourceMask.Shot, true);
                        restricted.Add((shape, shape.GetComponent<SourceCollision>()));
                    }
                    RegisterPhysicsObject?.Invoke(part);
                }
                if (debris) IgnoreEverybody(parts);
            }
            // whatever was tied to the prop is tied to its pelvis now. that's CRagdollProp's own body too.
            foreach (var child in actors)
                if (child != actor && child.Object && child.Object.transform.parent == actor.Object.transform) Reparent(child, parts[0].transform);
            mapDolls[actor] = parts;
            bool frozen = actor.Entity.HasFlag(DollFrozen);
            foreach (var part in parts)
            {
                part.isKinematic = frozen;
                if (frozen) continue;
                if (asleep) part.Sleep();
                else part.WakeUp();
            }
            if (actor.Entity.Keys.Number("StartDisabled") != 0) ShowBody(actor, false);
        }

        // CGameRules::ShouldCollide. debris lies on props, but players, npcs and other debris go right through.
        private void IgnoreEverybody(Rigidbody[] parts)
        {
            if (PlayerObject) Ignore(PlayerObject);
            foreach (var other in actors)
            {
                if (other.Removed || !other.Object) continue;
                if (other.Npc) Ignore(other.Npc.gameObject);
                else if (other.Entity.Kind == "prop_ragdoll" ? mapDolls.ContainsKey(other) && other.Entity.HasFlag(DollDebris)
                    : other.Object.TryGetComponent<SourceCollision>(out var rule) && rule.DebrisGroup) Ignore(other.Object);
            }

            void Ignore(GameObject other)
            {
                if (!other) return;
                var shapes = other.GetComponentsInChildren<Collider>(true);
                foreach (var part in parts)
                    foreach (Transform child in part.transform)
                        if (child.TryGetComponent<MeshCollider>(out var mine))
                            foreach (var shape in shapes) if (!shape.isTrigger) Physics.IgnoreCollision(mine, shape);
            }
        }

        private static void ShowBody(Actor actor, bool visible)
        {
            foreach (var renderer in actor.Object.GetComponentsInChildren<Renderer>(true)) renderer.enabled = visible;
        }

        private bool RagdollInput(Actor actor, string input, string parameter, GameObject activator)
        {
            if (actor.Entity.Kind != "prop_ragdoll") return false;
            switch (input)
            {
                case "enable": case "disable": ShowBody(actor, input == "enable"); return true;
                case "enablemotion": case "disablemotion":
                    if (mapDolls.TryGetValue(actor, out var parts))
                        foreach (var part in parts)
                        {
                            if (!part) continue;
                            part.isKinematic = input == "disablemotion";
                            if (!part.isKinematic) part.WakeUp();
                        }
                    return true;
                case "fadeandremove":
                    StartCoroutine(Remove(TryNumber(parameter, out float time) && time > 0f ? time : 1f));
                    return true;
            }
            return false;

            IEnumerator Remove(float wait)
            {
                yield return new WaitForSeconds(wait);
                Input(actor, "kill", "", activator);
            }
        }
    }
}
