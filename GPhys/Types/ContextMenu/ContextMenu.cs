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
using GPhys.Types.Filmmaker;
using GPhys.Types.Objects;
using GPhys.Types.PlayerAnims;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types
{
    [DefaultExecutionOrder(-600)]
    public sealed class ContextMenu : MonoBehaviour
    {
        private static readonly GConsole.ConVar toggle = new("spawnmenu_toggle", "0", "1 = tap C to open and close the context menu instead of holding it");
        private const float TapTime = .18f;

        private static readonly List<DesktopIcon> desktop = new();

        public static bool IsOpen { get; private set; }
        public static DMenuBar MenuBar { get; } = new();
        public static PropertyTarget Hovered { get; private set; }

        public static void AddDesktopIcon(DesktopIcon icon)
        {
            if (icon != null && !desktop.Contains(icon)) desktop.Add(icon);
        }

        public static void RemoveDesktopIcon(DesktopIcon icon) => desktop.Remove(icon);

        static ContextMenu()
        {
            AddDesktopIcon(new DesktopIcon { Title = "Third Person", Icon = "icon64/playermodel.png", OnClick = () => HEVThirdPerson.Enabled.SetInt(HEVThirdPerson.Enabled.GetBool() ? 0 : 1) });
            AddDesktopIcon(new DesktopIcon { Title = "Undo", Icon = "icon16/arrow_undo.png", OnClick = () => Plugin.Instance.Undo() });
            AddDesktopIcon(new DesktopIcon { Title = "Redo", Icon = "icon16/arrow_redo.png", OnClick = () => Plugin.Instance.Redo() });
            AddDesktopIcon(new DesktopIcon { Title = "Clean Up", Icon = "icon16/bin.png", OnClick = OpenCleanup });
            MenuBar.AddMenu("Drawing", Drawing);
            MenuBar.AddMenu("NPCs", Npcs);
            MenuBar.AddMenu("Player", Player);
        }

        private static void Drawing(DMenu menu)
        {
            menu.AddCVar("Draw Crosshair", HudWeaponSelection.crosshair);
            menu.AddCVar("Draw Tool Gun Help", HudWeaponSelection.gmod_drawhelp);
            menu.AddSpacer();
            menu.AddCVar("Third Person", HEVThirdPerson.Enabled);
            menu.AddCVar("Player Animations", GModPlayerAnimator.Enabled);
            menu.AddSpacer();
            menu.AddCVar("Debug Visuals", GConsole.gphys_debug);
        }

        private static void Npcs(DMenu menu)
        {
            menu.AddCheck("Disable Thinking", GNPC.globalDisableThinking, on => GNPC.globalDisableThinking = on);
            menu.AddCVar("Ignore Players", GNPC.noTarget);
            menu.AddSpacer();
            var yours = Plugin.Instance.createdObjects.Where(o => o && Yours(o) && o.TryGetComponent<GNPC>(out var npc) && !npc.IsDead).ToArray();
            var kill = menu.AddOption($"Kill All Of Yours ({yours.Length})", () =>
            {
                foreach (var o in yours) if (o && o.TryGetComponent<GNPC>(out var npc) && !npc.IsDead) npc.ForceKill();
            });
            kill.Icon = "icon16/gun.png";
            kill.Enabled = yours.Length > 0;
        }

        private static void Player(DMenu menu)
        {
            // not in somebody's normal lobby.
            bool allowed = NetworkSystem.Instance?.InRoom != true || ModdingLockedMeasures.isInModdedLobby;
            menu.AddCVar("God Mode", GTHealth.godMode).Enabled = allowed;
            menu.AddCVar("Noclip", HEVSuit.Instance.noclip).Enabled = allowed;
            menu.AddSpacer();
            menu.AddCVar("Fast Weapon Switch", HudWeaponSelection.hud_fastswitch);
            menu.AddCVar("Context Menu Stays Open", toggle);
        }

        private static bool Yours(GameObject o) => !o.TryGetComponent<NetworkedObject>(out var net) || net.isMine;

        // one click to delete everything you've built is one too few.
        private static void OpenCleanup()
        {
            var menu = new DMenu();
            menu.AddOption("Clean Up Everything", () => Plugin.Instance.Cleanup()).Icon = "icon16/bin_empty.png";
            menu.AddOption("Never Mind").Icon = "icon16/cancel.png";
            menu.Open();
        }

        private readonly ContextMenuPanels panels = new();
        private readonly HoverHalo halo = new();
        private Vector2 cursor;
        private Vector2? remembered;
        private float openedAt;
        private bool warp;

        private static bool Allowed
        {
            get
            {
                var suit = HEVSuit.Instance;
                return suit && HEVSuit.IsDesktop && Plugin.Instance && !Plugin.Instance.menuEnabled && !DeathMGR.alreadyDed && !NpcPossession.Active &&
                    !GPhysGorTag.Vehicle && !FilmGPhysHost.InputBlocked && Camera.main && DermaSkin.Ready;
            }
        }

        private void Awake()
        {
            useGUILayout = false;
        }

        private void OnDisable() => Close();

        private void OnDestroy()
        {
            halo.Dispose();
        }

        private void Update()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (!Allowed || keys == null || mouse == null)
            {
                Close();
                return;
            }
            if (!IsOpen)
            {
                if (!keys.cKey.wasPressedThisFrame || keys.ctrlKey.isPressed) return;
                Open();
            }
            else if (keys.escapeKey.wasPressedThisFrame || (toggle.GetBool() ? keys.cKey.wasPressedThisFrame : !keys.cKey.isPressed && Time.unscaledTime - openedAt > TapTime))
            {
                Close();
                return;
            }
            // the cursor only goes where you put it once it isn't locked anymore, which takes a frame.
            if (warp && Cursor.lockState == CursorLockMode.None && Time.unscaledTime > openedAt)
            {
                warp = false;
                mouse.WarpCursorPosition(remembered ?? new Vector2(Screen.width, Screen.height) / 2f);
                return;
            }
            Think(mouse);
        }

        private void Open()
        {
            IsOpen = true;
            openedAt = Time.unscaledTime;
            warp = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Hovered = null;
            DMenu.CloseAll();
            MenuBar.Close();
            // RememberCursorPosition.
            if (Mouse.current != null && !warp) remembered = Mouse.current.position.ReadValue();
            // letting go of c mid click shouldn't fire the gun.
            DesktopMouse.Swallow();
        }

        private void Think(Mouse mouse)
        {
            Vector2 at = mouse.position.ReadValue();
            cursor = new Vector2(at.x, Screen.height - at.y);
            bool down = mouse.leftButton.wasPressedThisFrame, up = mouse.leftButton.wasReleasedThisFrame, right = mouse.rightButton.wasPressedThisFrame;

            DMenu.SetScreen(Screen.width, Screen.height, cursor);
            bool taken = DMenu.Think(down, up, right, mouse.scroll.ReadValue().y);
            MenuBar.Think(Screen.width, Screen.height, cursor, down, taken);
            taken |= MenuBar.Hovering;

            var held = HEVSuit.Instance.currentHoldable;
            var tool = held && held.TryGetComponent<ToolGun>(out var t) ? t : null;
            panels.PanelTitle = tool ? "Tool Gun" : null;
            panels.Rows = tool ? ToolGun.ToolNames : null;
            panels.SelectedRow = tool ? (int)tool.currentMode : -1;
            panels.Layout(Screen.width, Screen.height, cursor, desktop.Where(i => i.Visible == null || i.Visible()).ToArray(), taken);

            if (!taken && down)
            {
                var (row, icon) = panels.Clicked;
                if (row >= 0) tool.currentMode = (ToolGun.ToolGunMode)row;
                else if (icon != null)
                {
                    try { icon.OnClick?.Invoke(); }
                    catch (Exception e) { Log.Exception(e, $"desktop icon '{icon.Title}' fell over"); }
                }
            }

            if (taken || panels.Hovering || !Application.isFocused)
            {
                Hovered = null;
                return;
            }
            // the halo stays put while its menu is up.
            if (DMenu.Current != null) return;
            Hovered = Properties.GetHovered(CursorRay(at), Hovered);
            if (!right || mouse.leftButton.isPressed || Hovered == null) return;
            // it might have lost a few bits since you started looking at it.
            Hovered = new PropertyTarget(Hovered.Entity) { Trace = Hovered.Trace };
            Properties.OpenEntityMenu(Hovered);
        }

        // in third person you're pointing from where the picture was taken, not from your head.
        private static Ray CursorRay(Vector2 at)
        {
            var camera = Camera.main;
            var ray = camera.ScreenPointToRay(at);
            if (HEVThirdPerson.Outside is not { } pose) return ray;
            return new Ray(pose.position, pose.rotation * camera.transform.InverseTransformDirection(ray.direction));
        }

        private void OnGUI()
        {
            if (!IsOpen || Event.current.type != EventType.Repaint || !Camera.main) return;
            GUI.depth = -10;
            if (Hovered != null && Hovered.IsValid)
            {
                var eye = Camera.main.transform;
                halo.Paint(Hovered.Entity, Camera.main, HEVThirdPerson.Outside ?? new Pose(eye.position, eye.rotation), Screen.width, Screen.height, Time.time);
            }
            bool srgb = GL.sRGBWrite;
            GL.sRGBWrite = false;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);
            try
            {
                panels.Paint();
                MenuBar.Paint();
                DMenu.PaintAll();
            }
            finally
            {
                GL.PopMatrix();
                GL.sRGBWrite = srgb;
            }
        }
    }
}
