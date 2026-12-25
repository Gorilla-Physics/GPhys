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
using System.Globalization;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        internal static string PickupModel(string kind) => kind switch
        {
            "item_healthkit" => "models/items/healthkit.mdl",
            "item_healthvial" => "models/healthvial.mdl",
            "item_battery" => "models/items/battery.mdl",
            "item_suit" => "models/items/hevsuit.mdl",
            "item_dynamic_resupply" => "models/items/healthkit.mdl",
            "item_ammo_pistol" => "models/items/boxsrounds.mdl",
            "item_ammo_pistol_large" => "models/items/largeBoxSRounds.mdl",
            "item_ammo_smg1" => "models/items/boxmrounds.mdl",
            "item_ammo_smg1_large" => "models/items/largeBoxMRounds.mdl",
            "item_ammo_ar2" => "models/items/boxbrounds.mdl",
            "item_ammo_ar2_large" => "models/items/largeBoxBRounds.mdl",
            "item_ammo_ar2_altfire" => "models/items/combine_rifle_ammo01.mdl",
            "item_ammo_357" => "models/items/357ammo.mdl",
            "item_ammo_357_large" => "models/items/357ammobox.mdl",
            "item_ammo_crossbow" => "models/items/crossbowrounds.mdl",
            "item_ammo_smg1_grenade" => "models/items/ar2_grenade.mdl",
            "item_box_buckshot" => "models/items/boxbuckshot.mdl",
            "item_rpg_round" => "models/weapons/w_missile_closed.mdl",
            "item_ammo_crate" => "models/items/ammocrate_rockets.mdl",
            "item_item_crate" => "models/items/item_item_crate.mdl",
            "item_healthcharger" => "models/props_combine/health_charger001.mdl",
            "item_suitcharger" => "models/props_combine/suit_charger001.mdl",
            "item_longjump" => "models/items/longjump.mdl",
            "weapon_crowbar" => "models/weapons/w_crowbar.mdl",
            "weapon_stunstick" => "models/weapons/w_stunbaton.mdl",
            "weapon_pistol" => "models/weapons/w_pistol.mdl",
            "weapon_ar2" => "models/weapons/w_irifle.mdl",
            "weapon_rpg" => "models/weapons/w_rocket_launcher.mdl",
            "weapon_smg1" => "models/weapons/w_smg1.mdl",
            "weapon_357" => "models/weapons/w_357.mdl",
            "weapon_crossbow" => "models/weapons/w_crossbow.mdl",
            "weapon_shotgun" => "models/weapons/w_shotgun.mdl",
            "weapon_frag" => "models/weapons/w_grenade.mdl",
            "weapon_physcannon" => "models/weapons/w_physics.mdl",
            "weapon_physgun" => "models/weapons/w_physics.mdl",
            "weapon_bugbait" => "models/spore.mdl",
            "weapon_alyxgun" => "models/weapons/w_alyx_gun.mdl",
            "weapon_annabelle" => "models/weapons/w_annabelle.mdl",
            "weapon_striderbuster" => "models/magnusson_device.mdl",
            _ => null
        };

        private void AddPickup(Actor actor)
        {
            string kind = actor.Entity.Kind;
            if (kind is "item_healthcharger" or "item_suitcharger")
            {
                if (!actor.Object.GetComponent<Collider>())
                {
                    var volume = actor.Object.AddComponent<BoxCollider>();
                    volume.center = new Vector3(0f, .6f, 0f);
                    volume.size = new Vector3(.8f, 1.2f, .6f);
                }
                else
                {
                    foreach (var collider in actor.Object.GetComponents<Collider>()) collider.enabled = true;
                }
                foreach (var collider in actor.Object.GetComponents<Collider>()) usable[collider] = actor;
                actor.Value = 100f;
                return;
            }
            if (kind is "item_item_crate" or "item_ammo_crate") return;
            string pickupKind = kind switch
            {
                "item_dynamic_resupply" => "item_healthvial",
                "weapon_physgun" => "weapon_physcannon",
                _ => kind
            };
            if (pickupKind.StartsWith("item_", StringComparison.Ordinal) || pickupKind.StartsWith("weapon_", StringComparison.Ordinal))
            {
                if (GameBindings.HasPickup(pickupKind))
                {
                    actor.Pickup = new MapEntity();
                    foreach (var (key, value) in actor.Entity.Keys) actor.Pickup[key] = value;
                    actor.Pickup["classname"] = pickupKind;
                    if (actor.Object.GetComponent<MeshRenderer>())
                    {
                        var trigger = actor.Object.AddComponent<SphereCollider>();
                        trigger.radius = .4f;
                        trigger.isTrigger = true;
                    }
                    else GameBindings.AddPickupCollider(actor.Object, pickupKind);
                    GoldSrcEntityIO.AssignPlayerTriggerLayer(actor.Object);
                    playerVolumes.Add((actor.Object.GetComponents<Collider>(), actor));
                    actor.Object.AddComponent<SourceTriggerContact>().Bind(this, actor);
                    return;
                }
            }
            if (kind is "item_healthcharger" or "item_suitcharger") return;
        }

        private bool ChargerInput(Actor actor, string input, GameObject activator)
        {
            string kind = actor.Entity.Kind;
            if (kind is not ("item_healthcharger" or "item_suitcharger")) return false;
            if (input == "recharge")
            {
                actor.Value = 100f;
                Fire(actor, "OnFull", activator);
                Fire(actor, kind == "item_healthcharger" ? "OutRemainingHealth" : "OutRemainingCharge", activator, "100");
                return true;
            }
            if (input != "use") return false;
            if (!activator) return true;
            bool shield = kind == "item_suitcharger";
            float amount = kind == "item_suitcharger" ? 20f : 15f;
            float before = actor.Value;
            if (GameBindings.Charge(shield, amount, activator))
            {
                actor.Value = Mathf.Max(0f, before - amount);
                Fire(actor, "OnPlayerUse", activator);
                Fire(actor, kind == "item_healthcharger" ? "OutRemainingHealth" : "OutRemainingCharge", activator,
                    actor.Value.ToString(CultureInfo.InvariantCulture));
                if (actor.Value <= 0f) Fire(actor, "OnEmpty", activator);
                else if (before > 50f && actor.Value <= 50f) Fire(actor, "OnHalfEmpty", activator);
            }
            return true;
        }
    }
}
