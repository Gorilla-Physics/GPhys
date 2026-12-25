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
using System.Collections.Generic;
using System.Linq;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.Types
{
    /// <summary>What you right clicked on, with the parts everybody asks about already found.</summary>
    public sealed class PropertyTarget
    {
        public GameObject Entity { get; }
        /// <summary>Where the cursor hit it.</summary>
        public RaycastHit Trace { get; internal set; }
        public GNPC Npc { get; }
        public GVehicle Vehicle { get; }
        public ExplosiveObject Explosive { get; }
        public Ragdoll Ragdoll { get; }
        /// <summary>Null for anything that doesn't do physics.</summary>
        public Rigidbody Body => Bodies.Length > 0 ? Bodies[0] : null;
        public Rigidbody[] Bodies { get; }

        public bool IsValid => Entity;
        public bool IsNpc => Npc && !Npc.IsDead;
        /// <summary>A loose thing: not an npc, not a car.</summary>
        public bool IsProp => Bodies.Length > 0 && !Npc && (!Vehicle || Vehicle is Seat);
        /// <summary>False if another player's game is the one running it.</summary>
        public bool IsMine => Entity && (Entity.GetComponentInParent<NetworkedObject>() is not { } net || net.isMine);

        public PropertyTarget(GameObject entity)
        {
            Entity = entity;
            Npc = entity.GetComponentInChildren<GNPC>();
            Vehicle = entity.GetComponentInChildren<GVehicle>();
            Explosive = entity.GetComponentInChildren<ExplosiveObject>();
            Ragdoll = entity.GetComponentInChildren<Ragdoll>();
            var bodies = entity.GetComponentsInChildren<Rigidbody>();
            Bodies = Ragdoll ? bodies.Where(b => !Ragdoll.IsHelperBody(Ragdoll.transform, b)).ToArray() : bodies;
        }

        public Bounds Bounds
        {
            get
            {
                Bounds all = default;
                bool any = false;
                foreach (var r in Entity.GetComponentsInChildren<Renderer>())
                {
                    if (r is not (MeshRenderer or SkinnedMeshRenderer) || !r.enabled) continue;
                    if (any) all.Encapsulate(r.bounds);
                    else all = r.bounds;
                    any = true;
                }
                return any ? all : new Bounds(Entity.transform.position, Vector3.one * .3f);
            }
        }
    }

    /// <summary>One line in the menu you get from right clicking something. Same fields as GMod's properties.Add.</summary>
    public sealed class Property
    {
        public string InternalName { get; internal set; }
        public string MenuLabel;
        /// <summary>Lower goes higher up.</summary>
        public float Order;
        /// <summary>One of GMod's silk icons, "icon16/bomb.png".</summary>
        public string MenuIcon;
        /// <summary>Toggles get a tick and live at the bottom.</summary>
        public bool Toggle;
        public bool PrependSpacer;
        /// <summary>Shows up on things other players own as well. Whatever it does then has to be networked by you.</summary>
        public bool AnyOwner;
        /// <summary>Return true if this entity should have it.</summary>
        public Func<PropertyTarget, bool> Filter;
        public Action<PropertyTarget> Action;
        public Func<PropertyTarget, bool> Checked;
        /// <summary>Fill in option.AddSubMenu() here.</summary>
        public Action<DMenu.Option, PropertyTarget> MenuOpen;
        public Action<DMenu, DMenu.Option> OnCreate;
    }

    public static class Properties
    {
        public const float Range = 1024f * .019f;

        private static readonly Dictionary<string, Property> list = new();
        private static readonly RaycastHit[] hits = new RaycastHit[64];

        static Properties() => SandboxProperties.AddAll();

        public static IReadOnlyDictionary<string, Property> List => list;

        public static void Add(string name, Property property)
        {
            if (string.IsNullOrEmpty(name) || property == null) return;
            property.InternalName = name.ToLowerInvariant();
            list[property.InternalName] = property;
        }

        public static void Remove(string name)
        {
            if (!string.IsNullOrEmpty(name)) list.Remove(name.ToLowerInvariant());
        }

        /// <summary>Things can wander off while the menu is open, so everything checks again before it happens.</summary>
        public static bool CanBeTargeted(PropertyTarget target)
        {
            if (target == null || !target.IsValid) return false;
            var eye = Camera.main;
            if (!eye) return false;
            var bounds = target.Bounds;
            return Vector3.Distance(bounds.center, eye.transform.position) <= bounds.extents.magnitude + Range * 1.5f;
        }

        private static bool Allows(Property property, PropertyTarget target)
        {
            // somebody's addon will throw in here one day. that's one line missing, not the whole menu.
            try { return property.Filter != null && (property.AnyOwner || target.IsMine) && property.Filter(target); }
            catch (Exception e)
            {
                Log.Exception(e, $"property '{property.InternalName}' couldn't make up its mind");
                return false;
            }
        }

        private static void Run(Property property, PropertyTarget target)
        {
            if (!CanBeTargeted(target) || !Allows(property, target)) return;
            try { property.Action?.Invoke(target); }
            catch (Exception e) { Log.Exception(e, $"property '{property.InternalName}' fell over"); }
        }

        internal static DMenu CreateEntityMenu(PropertyTarget target)
        {
            var menu = new DMenu();
            var allowed = list.Values.Where(p => Allows(p, target)).OrderBy(p => p.Order).ThenBy(p => p.InternalName, StringComparer.Ordinal).ToArray();
            foreach (var p in allowed.Where(p => !p.Toggle))
            {
                if (p.PrependSpacer) menu.AddSpacer();
                AddOption(menu, p, target);
            }
            bool spaced = menu.Options.Count == 0;
            foreach (var p in allowed.Where(p => p.Toggle))
            {
                if (!spaced) menu.AddSpacer();
                spaced = true;
                AddOption(menu, p, target).Checked = p.Checked?.Invoke(target) == true;
            }
            if (!target.IsMine)
            {
                var whose = menu.AddOption(PhysNetworking.OwnerName(target.Entity) is { Length: > 0 } name ? $"{name} owns this" : "Somebody else owns this");
                whose.Enabled = false;
                whose.Icon = "icon16/user.png";
            }
            return menu;
        }

        private static DMenu.Option AddOption(DMenu menu, Property property, PropertyTarget target)
        {
            var option = menu.AddOption(property.MenuLabel ?? property.InternalName, property.Action == null ? null : () => Run(property, target));
            option.Icon = property.MenuIcon;
            try
            {
                property.MenuOpen?.Invoke(option, target);
                property.OnCreate?.Invoke(menu, option);
            }
            catch (Exception e) { Log.Exception(e, $"property '{property.InternalName}' broke its own menu"); }
            return option;
        }

        public static void OpenEntityMenu(PropertyTarget target) => CreateEntityMenu(target).Open();

        /// <summary>What's under this ray, if it's something you could right click.</summary>
        public static PropertyTarget GetHovered(Ray ray, PropertyTarget last = null)
        {
            // solid things first, then triggers for the stuff that isn't.
            var entity = Trace(ray, QueryTriggerInteraction.Ignore, out var hit, out float wall);
            if (!entity && wall < 0f) entity = Trace(ray, QueryTriggerInteraction.Collide, out hit, out _);
            if (!entity) return null;
            var target = last != null && last.Entity == entity ? last : new PropertyTarget(entity);
            target.Trace = hit;
            return target;
        }

        private static GameObject Trace(Ray ray, QueryTriggerInteraction triggers, out RaycastHit hit, out float wall)
        {
            hit = default;
            wall = -1f;
            int count = Physics.RaycastNonAlloc(ray, hits, Range, Physics.DefaultRaycastLayers, triggers);
            Array.Sort(hits, 0, count, Nearest.First);
            for (int i = 0; i < count; i++)
            {
                if (IsYou(hits[i].collider)) continue;
                var entity = EntityOf(hits[i].collider);
                if (!entity && hits[i].collider.isTrigger) continue;
                hit = hits[i];
                if (!entity) wall = hit.distance;
                return entity;
            }
            return null;
        }

        private sealed class Nearest : IComparer<RaycastHit>
        {
            internal static readonly Nearest First = new();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }

        private static bool IsYou(Collider collider) => PhysGun.IsPlayerCollider(collider);

        // whatever got spawned, or an npc or car the map came with. never the map.
        private static GameObject EntityOf(Collider collider)
        {
            var spawned = Plugin.Instance.createdObjects;
            for (var t = collider.transform; t; t = t.parent)
                if (spawned.Contains(t.gameObject)) return t.gameObject;
            Component found = collider.GetComponentInParent<GNPC>();
            if (!found) found = collider.GetComponentInParent<ExplosiveObject>();
            if (!found) found = collider.GetComponentInParent<Ragdoll>();
            if (!found) found = collider.GetComponentInParent<GVehicle>();
            return found ? found.gameObject : null;
        }
    }
}
