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

// Runs the real GTHealth.Damage/PoisonDown/recovery (cut out by Run.ps1) and the real PhysNetworking.Poison.cs against stubs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.GameModes;
using GPhys.Types.Networking;

public class Unit { public static implicit operator bool(Unit x) => x != null; }
public static class Time { public static float time = 100; }
public static class Mathf { public static float Min(float a, float b) => Math.Min(a, b); }
public class Player { public string UserId; }
public class VRRig : Unit { public bool isLocal; public Player Creator; }
public class VRGUI { public static VRGUI Instance = new(); public void UpdateHealth(float x) { } }
namespace GPhys.Types.GameModes { public class BeTheMonster : Unit { public static BeTheMonster Active; } }
namespace GPhys.Types.Networking
{
    public static class GhostPlayers { public static string Ghost; public static bool TryPoisonLocal(string id, float floor, string by) => id == Ghost; }
}
namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        public static string LocalNetworkId;
        public static List<string[]> Sent = new();
        public static int Budget = 100;
        public static void SendNetwEvent(string type, params string[] stuff) => Sent.Add(new[] { type }.Concat(stuff).ToArray());
        static string SafeDamageSource(string s) => s;
        static object FindRoomPlayer(string id) => id is "attacker" or "victim" ? id : null;
        static bool SpendCommandBudget(string a, string b, float c, float d) => Budget-- > 0;
        static bool TryParseNetworkFloat(string s, out float f) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f) && float.IsFinite(f);
        public static void Receive(params string[] args) => ApplyPoison(args);
    }
}
public static class PoisonRegression
{
    static void Check(bool ok, string what) { if (!ok) throw new Exception("FAIL " + what); }
    static GTHealth Fresh(float health = 100, float shield = 100)
    {
        Time.time += 10;
        return GTHealth.Instance = new GTHealth { currentHealth = health, currentShield = shield };
    }

    public static void Main()
    {
        var h = Fresh();
        h.Damage(20, GTHealth.DamageType.Slash, "guardian", null);
        float shield = h.currentShield;
        h.PoisonDown(12, "guardian");
        Check(h.currentHealth == 12 && h.currentShield == shield, "same frame poison, through the shield");
        h.Damage(5, GTHealth.DamageType.Slash, "guardian", null);
        Check(h.currentHealth == 12, "the cooldown is back on after the poison");
        Time.time += 1.9f; h.Tick(); Check(h.currentHealth == 12, "too early to heal");
        Time.time += .2f; h.Tick(); Check(h.currentHealth == 22, "ten back after two seconds");
        for (int i = 0; i < 30; i++) { Time.time += 2.1f; h.Tick(); }
        Check(Math.Abs(h.currentHealth - 92) < .01f, "gets the poison back, not the shove: " + h.currentHealth);

        // a second dose restarts the two seconds
        h = Fresh(); h.PoisonDown(12, "guardian"); Time.time += 1.5f; h.Tick();
        h.Damage(2, GTHealth.DamageType.Poison, "guardian", null); Time.time += 1; h.Tick();
        Check(h.currentHealth == 10, "new dose restarts the clock");
        Time.time += 1.1f; h.Tick(); Check(h.currentHealth == 20, "then ten back");

        // ten ticks a dose, the rest waits for the next one
        h = Fresh(200); h.maxHealth = 200; h.PoisonDown(12, "guardian");
        for (int i = 0; i < 30; i++) { Time.time += 2.1f; h.Tick(); }
        Check(h.currentHealth == 112, "ten ticks at most: " + h.currentHealth);
        h.Damage(1, GTHealth.DamageType.Poison, "guardian", null);
        for (int i = 0; i < 30; i++) { Time.time += 2.1f; h.Tick(); }
        Check(h.currentHealth == 200, "leftover comes back with the next dose: " + h.currentHealth);

        h = Fresh(10); h.PoisonDown(12, "guardian"); Check(h.currentHealth == 10, "already under the floor");
        h = Fresh(5, 0); h.ResetOnDeath = true;
        h.Damage(20, GTHealth.DamageType.Slash, "guardian", null); h.PoisonDown(12, "guardian");
        Check(h.currentHealth == 100, "poisoned someone who just respawned");
        h = Fresh(); h.God = true; h.PoisonDown(12, "guardian"); Time.time += 3; h.Tick();
        Check(h.currentHealth == 100, "god mode");

        // the wire, sender to victim
        var rig = new VRRig { Creator = new Player { UserId = "victim" } };
        PhysNetworking.LocalNetworkId = "attacker";
        PhysNetworking.PoisonPlayer(rig, 12, "Antlion Guardian");
        Check(PhysNetworking.Sent.Count == 1, "sent once");
        var packet = PhysNetworking.Sent[0];
        PhysNetworking.LocalNetworkId = "victim";
        h = Fresh(); h.Damage(20, GTHealth.DamageType.Normal, "guardian", null); PhysNetworking.Receive(packet);
        Check(h.currentHealth == 12, "remote victim");

        void Ignored(string why, params string[] args) { h = Fresh(); PhysNetworking.Receive(args); Check(h.currentHealth == 100, why); }
        Ignored("someone else's", "poisonplayer", "bystander", "12", "x", "attacker", "0");
        Ignored("sender not in the room", "poisonplayer", "victim", "12", "x", "stranger", "0");
        Ignored("from ourselves", "poisonplayer", "victim", "12", "x", "victim", "0");
        Ignored("lethal floor", "poisonplayer", "victim", "0", "x", "attacker", "0");
        Ignored("nan floor", "poisonplayer", "victim", "NaN", "x", "attacker", "0");
        Ignored("short packet", "poisonplayer", "victim", "12");
        Ignored("nan bite", "poisonplayer", "victim", "1", "x", "attacker", "NaN");

        // black headcrab: down to one from anywhere, and it never kills. the bite stays gone, the poison heals
        PhysNetworking.Sent.Clear(); PhysNetworking.LocalNetworkId = "attacker";
        Check(PhysNetworking.PoisonPlayer(rig, 1, "Headcrab", 20), "bite sent");
        var bite = PhysNetworking.Sent[0];
        PhysNetworking.LocalNetworkId = "victim";
        foreach (float health in new[] { 100f, 60f, 15f, 2f, 1f })
        {
            h = Fresh(health, 0); PhysNetworking.Receive(bite);
            Check(h.currentHealth == 1, $"bitten at {health} left {h.currentHealth}");
        }
        h = Fresh(100, 0); PhysNetworking.Receive(bite);
        for (int i = 0; i < 30; i++) { Time.time += 2.1f; h.Tick(); }
        Check(h.currentHealth == 80, "bite heals back to " + h.currentHealth);
        BeTheMonster.Active = new BeTheMonster();
        Ignored("monster rounds have their own rules", packet);
        PhysNetworking.LocalNetworkId = "attacker"; Check(!PhysNetworking.PoisonPlayer(rig, 12, "x"), "monster round refuses");
        BeTheMonster.Active = null;
        GhostPlayers.Ghost = "victim"; PhysNetworking.PoisonPlayer(rig, 12, "x");
        Check(PhysNetworking.Sent.Count == 1, "monster round or ghost leaked a packet");
        PhysNetworking.LocalNetworkId = "victim"; PhysNetworking.Budget = 0;
        Ignored("spam", packet);
        Console.WriteLine("POISON PASS damage, shield, cooldown, recovery, death, packets");
    }
}
