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
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.Objects;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GPhys.Types
{
    internal static class SandboxProperties
    {
        private static readonly float[] Masses = { 1f, 5f, 10f, 50f, 100f, 500f, 1000f, 10000f };

        internal static void AddAll()
        {
            Gmod();
            Ours();
        }

        private static PropertyState State(PropertyTarget t) => PropertyState.Of(t.Entity);
        private static PropertyState Peek(PropertyTarget t) => PropertyState.Peek(t.Entity);
        private static bool Burning(PropertyTarget t) => PropertyState.Burnable(t.Entity).Any(FlameManager.IsEntityBurning);
        private static bool Frozen(PropertyTarget t) => t.Body && t.Body.isKinematic;

        private static void Gmod()
        {
            Properties.Add("bodygroups", new Property
            {
                MenuLabel = "Body Groups", Order = 600, MenuIcon = "icon16/link_edit.png",
                Filter = t => t.IsNpc && t.Npc.gameObject == t.Entity && t.Npc.BodyGroups.Count > 0,
                MenuOpen = (option, t) =>
                {
                    var menu = option.AddSubMenu();
                    foreach (var group in t.Npc.BodyGroups)
                    {
                        string name = group.Key;
                        menu.AddCheck(name, PropertyState.IsOn(group.Value), _ => { if (Properties.CanBeTargeted(t)) State(t).FlipGroup(name); });
                    }
                },
            });

            Properties.Add("skin", new Property
            {
                MenuLabel = "Skin", Order = 601, MenuIcon = "icon16/picture_edit.png",
                Filter = t => t.IsNpc && t.Npc.gameObject == t.Entity && t.Npc.GetAvailableSkins().Any(),
                MenuOpen = (option, t) =>
                {
                    var menu = option.AddSubMenu();
                    string current = t.Npc.GetCurrentSkin()?.Name;
                    foreach (var skin in t.Npc.GetAvailableSkins())
                    {
                        string name = skin.Name;
                        menu.AddCheck(name, name == current, _ => { if (Properties.CanBeTargeted(t)) State(t).SetSkin(name); }, radio: true);
                    }
                },
            });

            Properties.Add("keepupright", new Property
            {
                MenuLabel = "Keep Upright", Order = 900, MenuIcon = "icon16/arrow_up.png",
                Filter = t => t.IsProp && !t.Ragdoll && t.Body.gameObject == t.Entity && Peek(t)?.Upright != true,
                Action = t => State(t).SetUpright(true),
            });
            Properties.Add("keepupright_stop", new Property
            {
                MenuLabel = "Stop Keep Upright", Order = 900, MenuIcon = "icon16/arrow_rotate_clockwise.png",
                Filter = t => t.IsProp && Peek(t)?.Upright == true,
                Action = t => State(t).SetUpright(false),
            });

            Properties.Add("ignite", new Property
            {
                MenuLabel = "Ignite", Order = 999, MenuIcon = "icon16/fire.png",
                Filter = t => (t.IsProp || t.IsNpc) && !Burning(t),
                Action = t => FlameManager.IgniteEntity(t.Explosive ? t.Explosive.gameObject : t.Npc ? t.Npc.gameObject : t.Entity, false),
            });
            Properties.Add("extinguish", new Property
            {
                MenuLabel = "Extinguish", Order = 999, MenuIcon = "icon16/water.png",
                Filter = Burning,
                Action = t => State(t).Douse(),
            });

            Properties.Add("remove", new Property
            {
                MenuLabel = "Remove", Order = 1000, MenuIcon = "icon16/delete.png",
                Filter = t => t.IsValid,
                Action = t =>
                {
                    HL2FXLibrary.Instance?.Sparks(t.Bounds.center, 2, 2, Vector3.up);
                    Plugin.Instance.createdObjects.Remove(t.Entity);
                    Object.Destroy(t.Entity);
                },
            });

            Properties.Add("gravity", new Property
            {
                MenuLabel = "Gravity", Order = 1001, Toggle = true,
                Filter = t => t.IsProp,
                Checked = t => Peek(t)?.GravityOff != true,
                Action = t => State(t).SetGravity(State(t).GravityOff),
            });

            // "drive" in gmod. ours comes with teeth.
            Properties.Add("drive", new Property
            {
                MenuLabel = "Take Control", Order = 1100, MenuIcon = "icon16/joystick.png",
                Filter = t => t.IsNpc && !t.Npc.isBeingMindControlled && !GPhysGorTag.isInVehicle,
                Action = t =>
                {
                    if (!t.Npc.TryPossess()) NotificationSystem.Instance?.ShowNotification(NotificationSystem.NotificationType.Error, "You can't control that one right now");
                },
            });

            Properties.Add("collision_off", new Property
            {
                MenuLabel = "Disable Collisions", Order = 1500, MenuIcon = "icon16/collision_off.png",
                Filter = t => t.IsProp && Peek(t)?.CollisionsOff != true,
                Action = t => State(t).SetCollisions(false),
            });
            Properties.Add("collision_on", new Property
            {
                MenuLabel = "Enable Collisions", Order = 1500, MenuIcon = "icon16/collision_on.png",
                Filter = t => t.IsProp && Peek(t)?.CollisionsOff == true,
                Action = t => State(t).SetCollisions(true),
            });

            Properties.Add("statue", new Property
            {
                MenuLabel = "Make Statue", Order = 1501, MenuIcon = "icon16/lock.png",
                Filter = t => t.Ragdoll && t.Bodies.Length > 1 && Peek(t)?.Statue != true,
                Action = t => State(t).SetStatue(t.Bodies, true),
            });
            Properties.Add("statue_stop", new Property
            {
                MenuLabel = "Un-Statue", Order = 1501, MenuIcon = "icon16/lock_open.png",
                Filter = t => t.Ragdoll && Peek(t)?.Statue == true,
                Action = t => State(t).SetStatue(t.Bodies, false),
            });

            // npcs only in gmod. props can take it here, ragdolls can't: joints hate being resized.
            Properties.Add("npc_bigger", new Property
            {
                MenuLabel = "Biggify", Order = 1799, MenuIcon = "icon16/magnifier_zoom_in.png",
                Filter = t => (t.IsNpc || t.IsProp && !t.Ragdoll) && (Peek(t)?.Size ?? 1f) < PropertyState.MaxScale,
                Action = t => State(t).Resize(1.25f),
            });
            Properties.Add("npc_smaller", new Property
            {
                // gmod's has a typo in its icon's name. the icon does too.
                MenuLabel = "Smallify", Order = 1800, MenuIcon = "icon16/magifier_zoom_out.png",
                Filter = t => (t.IsNpc || t.IsProp && !t.Ragdoll) && (Peek(t)?.Size ?? 1f) > PropertyState.MinScale,
                Action = t => State(t).Resize(.8f),
            });
        }

        private static void Ours()
        {
            Properties.Add("explode", new Property
            {
                MenuLabel = "Explode", Order = 50, MenuIcon = "icon16/bomb.png",
                Filter = t => t.Explosive && !t.Explosive.hasExploded && !t.Explosive.WaitForNetworkDetonation ||
                    t.IsNpc && t.Npc is RollerMine || t.Entity.GetComponentInChildren<CombineBall>(),
                Action = t =>
                {
                    if (t.Explosive) t.Explosive.Explode();
                    else if (t.Npc is RollerMine mine) mine.Explode();
                    else t.Entity.GetComponentInChildren<CombineBall>().Explode();
                },
            });

            Properties.Add("enter", new Property
            {
                MenuLabel = "Get In", Order = 55, MenuIcon = "icon16/car.png",
                Filter = t => t.Vehicle && !t.Vehicle.EntranceLocked && !GPhysGorTag.isInVehicle && ModdingLockedMeasures.isInModdedLobby,
                Action = t => t.Vehicle.OnPlayerEnter(),
            });

            Properties.Add("npc_kill", new Property
            {
                MenuLabel = "Kill", Order = 60, MenuIcon = "icon16/gun.png",
                Filter = t => t.IsNpc,
                Action = t => t.Npc.ForceKill(),
            });
            Properties.Add("npc_gib", new Property
            {
                MenuLabel = "Gib", Order = 61, MenuIcon = "icon16/cut_red.png",
                // these are bolted together too well.
                Filter = t => t.IsNpc && t.Npc is not (CeilingTurret or CombineCamera or FloorTurret or GroundTurret),
                Action = t => t.Npc.Gib(),
            });
            Properties.Add("npc_heal", new Property
            {
                MenuLabel = "Heal", Order = 62, MenuIcon = "icon16/heart_add.png",
                Filter = t => t.IsNpc && t.Npc.CurrentHealth < t.Npc.maxHealth,
                Action = t => t.Npc.SetHealth(t.Npc.maxHealth),
            });

            Properties.Add("mass", new Property
            {
                MenuLabel = "Weight", Order = 610, MenuIcon = "icon16/anchor.png",
                Filter = t => t.IsProp && !t.Ragdoll,
                MenuOpen = (option, t) =>
                {
                    var menu = option.AddSubMenu();
                    foreach (float mass in Masses)
                        menu.AddCheck($"{mass:0} kg", Mathf.Approximately(t.Body.mass, mass), _ => { if (Properties.CanBeTargeted(t) && t.IsMine) t.Body.mass = mass; }, radio: true);
                },
            });

            Properties.Add("duplicate", new Property
            {
                MenuLabel = "Duplicate", Order = 995, MenuIcon = "icon16/page_copy.png",
                Filter = t => SpawnName(t) != null,
                Action = Duplicate,
            });

            Properties.Add("freeze", new Property
            {
                MenuLabel = "Frozen", Order = 1002, Toggle = true,
                Filter = t => t.IsProp,
                Checked = Frozen,
                Action = t =>
                {
                    bool freeze = !Frozen(t);
                    foreach (var body in t.Bodies)
                    {
                        if (freeze && !body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
                        body.isKinematic = freeze;
                    }
                },
            });

            Properties.Add("npc_think", new Property
            {
                MenuLabel = "Thinking", Order = 1003, Toggle = true,
                Filter = t => t.IsNpc,
                Checked = t => !t.Npc.disableThinking,
                Action = t =>
                {
                    t.Npc.disableThinking = !t.Npc.disableThinking;
                    if (t.Npc.PossessedAgent is { } agent && agent && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = t.Npc.disableThinking;
                },
            });
            Properties.Add("npc_god", new Property
            {
                MenuLabel = "God Mode", Order = 1004, Toggle = true,
                Filter = t => t.IsNpc,
                Checked = t => Peek(t)?.God == true,
                Action = t =>
                {
                    var state = State(t);
                    state.God = !state.God;
                    if (state.God)
                    {
                        state.mortalHealth = t.Npc.maxHealth;
                        t.Npc.MakeNotKillable();
                        return;
                    }
                    t.Npc.maxHealth = state.mortalHealth;
                    t.Npc.SetHealth(state.mortalHealth);
                },
            });
        }

        private static string SpawnName(PropertyTarget t)
        {
            if (t.Ragdoll) return null;
            string name = t.Entity.GetComponent<NetworkedObject>()?.SpawnPrefab ?? t.Entity.name;
            name = name.Replace("(Clone)", "").Trim();
            return Plugin.Instance.allPrefabs.Any(p => p?.SpawnFunc != null && p.Prefab && p.Prefab.name.Trim().Equals(name, StringComparison.OrdinalIgnoreCase)) ||
                Plugin.Instance.customSpawnables.ContainsKey(name) ? name : null;
        }

        private static void Duplicate(PropertyTarget t)
        {
            var bounds = t.Bounds;
            Vector3 side = Camera.main.transform.right;
            side.y = 0f;
            float apart = Mathf.Max(bounds.size.x, bounds.size.z) + .15f;
            var copy = Plugin.Instance.SpawnObjectWithName(SpawnName(t), t.Entity.transform.position + side.normalized * apart, t.Entity.transform.rotation, false);
            if (copy && Peek(t)) Peek(t).CopyTo(copy);
        }
    }
}
