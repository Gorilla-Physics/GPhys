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
using GPhys.Types.Filmmaker;
using GPhys.Types.Objects;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace GPhys.Types
{
    // hl2's weapon menu for hev movement: 1 to 6 and the wheel. vr keeps the hexagons.
    // goes before the weapons so the click that picks one can't also fire it.
    [DefaultExecutionOrder(-500)]
    internal sealed class HudWeaponSelection : MonoBehaviour
    {
        internal static readonly GConsole.ConVar hud_fastswitch = new("hud_fastswitch", "0", "1 = number keys and the wheel switch weapons right away, no menu");
        internal static readonly GConsole.ConVar crosshair = new("crosshair", "1", "0 = no crosshair in pc mode, 1 = every weapon has its own, 2 = five dots for everything like hl2");
        internal static readonly GConsole.ConVar hud_quickinfo = new("hud_quickinfo", "1", "0 = no health and ammo around the crosshair");
        internal static readonly GConsole.ConVar gmod_drawhelp = new("gmod_drawhelp", "1", "0 = don't explain the toolgun in the corner");

        private const int Hands = -1;

        // slot, name, icon, crosshair, scripted, index in HEVSuit.allHoldables. in the order they show up.
        // hl2 really does use the five dots for nearly everything. bolt and launcher are what its weapon scripts ask for when
        // autoaim is on something, and the rest of valve's sheet never got used, so those are handed out by feel.
        private static readonly (int slot, string text, string icon, string crosshair, bool scripted, int holdable)[] Loadout =
        {
            (0, "CROWBAR", "c", "x_dot", false, 14),
            (0, "ZERO-POINT ENERGY GUN\n(GRAVITY GUN)", "m", "x_launcher", false, 3),
            (0, "PHYSICS GUN", "h", "x_launcher", false, 4),
            (0, "FISTS", "swep", "x_dot", true, Networking.GPhysNetworkPlayer.FistsSlot),
            (0, "HANDS", null, "x_dot", false, Hands),
            (1, "9MM PISTOL", "d", "x_dots", false, 1),
            (1, ".357 MAGNUM", "e", "x_cross", false, 12),
            (2, "SMG\n(SUBMACHINE GUN)", "a", "x_ticks", false, 7),
            (2, "OVERWATCH STANDARD ISSUE\n(PULSE-RIFLE)", "l", "x_scope", false, 2),
            (3, "SHOTGUN", "b", "x_circle", false, 11),
            (3, "CROSSBOW", "g", "x_bolt", false, 13),
            (3, "SNIPER RIFLE", "swep", "x_cross", true, Networking.GPhysNetworkPlayer.SniperSlot),
            (3, "APERTURE SCIENCE\nHANDHELD PORTAL DEVICE", "swep", "x_circle", true, Networking.GPhysNetworkPlayer.PortalGunSlot),
            (4, "RPG\n(ROCKET PROPELLED GRENADE)", "i", "x_launcher", false, 6),
            (4, "DISPLACER CANNON", "swep", "x_saltire", true, 8),
            (4, "STASIS CANNON", "swep", "x_saltire", true, 9),
            (5, "TOOL GUN", "tool", "x_dots", true, 0),
            (5, "PHEROPOD\n(BUGBAIT)", "j", "x_launcher", false, 10),
        };

        // guns from addons get the plain one.
        internal static string CrosshairFor(int holdable)
        {
            foreach (var w in Loadout) if (w.holdable == holdable) return w.crosshair;
            return "x_dots";
        }

        private readonly WeaponSelection menu = new();
        private readonly QuickInfo quick = new();
        private AudioSource source;

        private void Awake()
        {
            useGUILayout = false;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }

        private void OnDisable() => menu.HideSelection();

        // no guns is no reason to lose the crosshair.
        private static GPhysHoldable[] All => HEVSuit.Instance.allHoldables ?? Array.Empty<GPhysHoldable>();

        private static bool Allowed
        {
            get
            {
                var suit = HEVSuit.Instance;
                return suit && suit.isPCOrConsoleMode && Plugin.Instance && !Plugin.Instance.menuEnabled &&
                    !DeathMGR.alreadyDed && !NpcPossession.Active && !GPhysGorTag.Vehicle && !FilmGPhysHost.InputBlocked &&
                    GameModes.BeTheMonster.Active?.LocalChainsawChosen != true;
            }
        }

        private void Update()
        {
            DesktopMouse.Tick();
            if (!Allowed || ContextMenu.IsOpen)
            {
                menu.HideSelection();
                return;
            }
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            float now = Time.time;

            // ProcessInput. holding fire while you scroll picks straight away, which is also what hl2 does.
            if (menu.IsInSelectionMode)
            {
                if (DesktopMouse.Attack || DesktopMouse.Attack2)
                {
                    DesktopMouse.Swallow();
                    Select(menu.Selected);
                    menu.HideSelection();
                    Play("wpn_select");
                }
                else if (keys != null && keys.escapeKey.wasPressedThisFrame)
                {
                    menu.HideSelection();
                    Play("wpn_hudoff");
                }
            }

            int slot = keys == null ? -1 : PressedSlot(keys);
            float wheel = mouse == null || WheelIsBusy(keys) ? 0f : mouse.scroll.ReadValue().y;
            if (slot >= 0 || wheel != 0f)
            {
                Refresh();
                bool fast = hud_fastswitch.GetInt() > 0;
                if (slot >= 0) SelectSlot(slot, fast, now);
                else if (menu.Cycle(wheel < 0f, Active, now))
                {
                    Play("wpn_moveselect");
                    if (fast)
                    {
                        Select(menu.Selected);
                        menu.HideSelection();
                        Play("wpn_select");
                    }
                }
            }
            menu.Think(now);
        }

        // after the guns have had their turn, so it knows about this frame's shot.
        private void LateUpdate()
        {
            if (!Allowed) return;
            var held = HEVSuit.Instance.currentHoldable;
            var gun = held && held.TryGetComponent<Abstracts.GWeapon>(out var g) ? g : null;
            var health = GTHealth.Instance;
            quick.Think(held, gun ? gun.GetCurrentAmmo() : 0, gun ? gun.GetMaxAmmo() : 0, health ? health.currentHealth : 100f, health ? health.maxHealth : 100f, Time.time, Time.deltaTime);
        }

        private void SelectSlot(int slot, bool fast, float now)
        {
            if (!fast)
            {
                menu.SelectWeaponSlot(slot, now);
                Play("wpn_moveselect");
                return;
            }
            var weapon = menu.FastWeaponSwitch(slot, Active);
            if (weapon == null) Play("wpn_denyselect");
            else if (weapon != Active) Select(weapon);
        }

        private static int PressedSlot(Keyboard keys)
        {
            for (int i = 0; i < WeaponSelection.MAX_WEAPON_SLOTS; i++)
            {
                KeyControl key = keys[Key.Digit1 + i];
                if (key.wasPressedThisFrame) return i;
            }
            return -1;
        }

        // props on the physgun and the stasis cannon, rope and spawnables on the toolgun, brush size with ctrl.
        private static bool WheelIsBusy(Keyboard keys)
        {
            if (keys != null && keys.ctrlKey.isPressed) return true;
            var held = HEVSuit.Instance.currentHoldable;
            if (!held) return false;
            return held.TryGetComponent<PhysGun>(out var phys) && phys.isGrabbing || held.TryGetComponent<StasisCannon>(out var stasis) && stasis.isGrabbing ||
                held.TryGetComponent<ToolGun>(out var tool) && (tool.Grappling || tool.WantsWheel);
        }

        private WeaponSelection.Weapon Active
        {
            get
            {
                var suit = HEVSuit.Instance;
                int held = suit.currentHoldable ? Array.IndexOf(All, suit.currentHoldable) : Hands;
                foreach (var w in menu.weapons) if (w.holdable == held) return w;
                return null;
            }
        }

        private static void Select(WeaponSelection.Weapon weapon)
        {
            if (weapon == null) return;
            var suit = HEVSuit.Instance;
            if (weapon.holdable == Hands) suit.NoHoldable();
            else if (weapon.holdable < All.Length && All[weapon.holdable]) suit.SetHoldable(All[weapon.holdable]);
        }

        private int known = -1;

        private void Refresh()
        {
            var all = All;
            int count = 0;
            foreach (var h in all) if (h) count++;
            if (count == known) return;
            known = count;
            menu.HideSelection();
            Fill(menu, i => i == Hands || i < all.Length && all[i]);
            if (!GWeaponSelect.Instance) return;
            // guns from addons go at the end of the last bucket.
            foreach (var item in GWeaponSelect.Instance.items)
                if (item.hevIndex >= Networking.GPhysNetworkPlayer.SlotCount && item.hevIndex < all.Length && all[item.hevIndex])
                    Add(menu, WeaponSelection.MAX_WEAPON_SLOTS - 1, item.text ? item.text.text.ToUpperInvariant() : "", "swep", true, item.hevIndex);
        }

        internal static void Fill(WeaponSelection menu, Func<int, bool> have)
        {
            menu.weapons.Clear();
            foreach (var (slot, text, icon, _, scripted, holdable) in Loadout)
                if (have(holdable)) Add(menu, slot, text, icon, scripted, holdable);
        }

        private static void Add(WeaponSelection menu, int slot, string text, string icon, bool scripted, int holdable)
        {
            int position = 0;
            foreach (var w in menu.weapons) if (w.slot == slot) position++;
            menu.weapons.Add(new WeaponSelection.Weapon { slot = slot, position = position, text = text, icon = icon, scripted = scripted, holdable = holdable });
        }

        private void Play(string name)
        {
            var clip = WeaponSelectPack.Clip(name);
            if (clip) source.PlayOneShot(clip, .32f);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Allowed) return;
            var held = HEVSuit.Instance.currentHoldable;
            var tool = gmod_drawhelp.GetInt() > 0 && held && held.TryGetComponent<ToolGun>(out var t) ? t : null;
            int style = crosshair.GetInt();
            string cross = style <= 0 ? null : style > 1 ? "x_dots" : CrosshairFor(held ? Array.IndexOf(All, held) : Hands);
            DesktopHud.Paint(Screen.width, Screen.height, cross, hud_quickinfo.GetInt() > 0 ? quick : null, tool ? tool.ToolName : null, tool ? tool.Status : null, tool ? tool.Help : null);
            if (menu.IsInSelectionMode) menu.Paint(Screen.width, Screen.height, Time.time);
        }
    }
}
