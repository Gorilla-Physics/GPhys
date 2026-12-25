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
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types.Objects
{
    // the toolgun for people with a mouse. works like gmod's: left click uses it, right click is the next tool.
    public partial class ToolGun
    {
        private static string Pull => HEVSuit.IsDesktop ? "left click" : "pull trigger";

        internal static System.Collections.Generic.IReadOnlyList<string> ToolNames => modeNames;
        internal string ToolName => modeNames[(int)currentMode];
        internal string Status => currentMode == ToolGunMode.Spawning && allSpawnableNames.Count != 0 ? GetCurrentSpawnableName() : "";

        // shift + wheel picks what you spawn, on its own the wheel is still the weapon menu.
        internal bool WantsWheel => currentMode == ToolGunMode.Spawning && Keyboard.current?.shiftKey.isPressed == true;

        private static int WheelStep()
        {
            float y = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
            return y == 0f ? 0 : y > 0f ? -1 : 1;
        }

        internal string Help => currentMode switch
        {
            ToolGunMode.Spawning => "Left click: spawn it\nShift + wheel: change what you spawn",
            ToolGunMode.Removing => "Left click: remove what you're looking at",
            ToolGunMode.ClearingAll => "Left click: remove everything you spawned",
            ToolGunMode.Teleporting => "Left click: go where you're looking",
            ToolGunMode.WieldTool => firstProp ? "Left click: weld it to this prop" : "Left click: pick the first prop",
            ToolGunMode.RopeTool => firstProp ? "Left click: tie the rope to this prop" : "Left click: pick the first prop",
            ToolGunMode.RerouteSoundTool => soundSourceObject ? "Left click: pick the speaker" : "Left click: pick the microphone",
            ToolGunMode.SpawnMicrophone => "Left click: put a microphone here",
            ToolGunMode.BalloonTool => "Left click: tie a balloon to a prop",
            ToolGunMode.ThrusterTool => "Left click: put a thruster on a prop",
            ToolGunMode.Grapple => "Hold left click: grapple\nWheel: reel in and out",
            ToolGunMode.Possession => "Left click: take control of an npc",
            _ => "",
        } + "\nRight click: next tool\nShift + right click: previous tool";

        private bool seated;
        private Vector3 loose;

        // the hold point is for real hands. the pistol pose wants the grip in the palm.
        private void Seat()
        {
            bool wanted = HEVSuit.Instance && HEVSuit.Instance.isPCOrConsoleMode && holdable && holdable.isMine;
            if (wanted == seated) return;
            seated = wanted;
            if (wanted) loose = transform.localPosition;
            transform.localPosition = wanted ? loose + PlayerAnims.GModHold.Known["ToolGun"].seat : loose;
        }
    }
}
