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
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types
{
    [Unused]
    [Obsolete("Use GPhys.Plugin instead.")]
    public static class Input
    {
        // 319 lines of switch statement, pasted three times, one per method. claudes plan, claudes plan (drake voice).
        // whoever did this found ctrl+v and never looked back. it does work tho so nobody is allowed to breathe near it
        public static bool GetKeyDown(KeyCode key)
        {
            if (Keyboard.current == null)
                return false;

            switch (key)
            {
                case KeyCode.None:
                    return false;

                case KeyCode.BackQuote:
                    return Keyboard.current.backquoteKey.wasPressedThisFrame;

                case KeyCode.Minus:
                    return Keyboard.current.minusKey.wasPressedThisFrame;

                case KeyCode.Equals:
                    return Keyboard.current.equalsKey.wasPressedThisFrame;

                case KeyCode.LeftBracket:
                    return Keyboard.current.leftBracketKey.wasPressedThisFrame;

                case KeyCode.RightBracket:
                    return Keyboard.current.rightBracketKey.wasPressedThisFrame;

                case KeyCode.Backslash:
                    return Keyboard.current.backslashKey.wasPressedThisFrame;

                case KeyCode.Semicolon:
                    return Keyboard.current.semicolonKey.wasPressedThisFrame;

                case KeyCode.Quote:
                    return Keyboard.current.quoteKey.wasPressedThisFrame;

                case KeyCode.Comma:
                    return Keyboard.current.commaKey.wasPressedThisFrame;

                case KeyCode.Period:
                    return Keyboard.current.periodKey.wasPressedThisFrame;

                case KeyCode.Slash:
                    return Keyboard.current.slashKey.wasPressedThisFrame;

                case KeyCode.CapsLock:
                    return Keyboard.current.capsLockKey.wasPressedThisFrame;

                case KeyCode.Insert:
                    return Keyboard.current.insertKey.wasPressedThisFrame;

                case KeyCode.Home:
                    return Keyboard.current.homeKey.wasPressedThisFrame;

                case KeyCode.End:
                    return Keyboard.current.endKey.wasPressedThisFrame;

                case KeyCode.PageUp:
                    return Keyboard.current.pageUpKey.wasPressedThisFrame;

                case KeyCode.PageDown:
                    return Keyboard.current.pageDownKey.wasPressedThisFrame;

                case KeyCode.Numlock:
                    return Keyboard.current.numLockKey.wasPressedThisFrame;

                case KeyCode.Print:
                    return Keyboard.current.printScreenKey.wasPressedThisFrame;

                case KeyCode.ScrollLock:
                    return Keyboard.current.scrollLockKey.wasPressedThisFrame;

                case KeyCode.Pause:
                    return Keyboard.current.pauseKey.wasPressedThisFrame;

                case KeyCode.KeypadEnter:
                    return Keyboard.current.numpadEnterKey.wasPressedThisFrame;

                case KeyCode.KeypadDivide:
                    return Keyboard.current.numpadDivideKey.wasPressedThisFrame;

                case KeyCode.KeypadMultiply:
                    return Keyboard.current.numpadMultiplyKey.wasPressedThisFrame;

                case KeyCode.KeypadMinus:
                    return Keyboard.current.numpadMinusKey.wasPressedThisFrame;

                case KeyCode.KeypadPlus:
                    return Keyboard.current.numpadPlusKey.wasPressedThisFrame;

                case KeyCode.KeypadPeriod:
                    return Keyboard.current.numpadPeriodKey.wasPressedThisFrame;

                case KeyCode.KeypadEquals:
                    return Keyboard.current.numpadEqualsKey.wasPressedThisFrame;

                case KeyCode.Keypad0:
                    return Keyboard.current.numpad0Key.wasPressedThisFrame;

                case KeyCode.Keypad1:
                    return Keyboard.current.numpad1Key.wasPressedThisFrame;

                case KeyCode.Keypad2:
                    return Keyboard.current.numpad2Key.wasPressedThisFrame;

                case KeyCode.Keypad3:
                    return Keyboard.current.numpad3Key.wasPressedThisFrame;

                case KeyCode.Keypad4:
                    return Keyboard.current.numpad4Key.wasPressedThisFrame;

                case KeyCode.Keypad5:
                    return Keyboard.current.numpad5Key.wasPressedThisFrame;

                case KeyCode.Keypad6:
                    return Keyboard.current.numpad6Key.wasPressedThisFrame;

                case KeyCode.Keypad7:
                    return Keyboard.current.numpad7Key.wasPressedThisFrame;

                case KeyCode.Keypad8:
                    return Keyboard.current.numpad8Key.wasPressedThisFrame;

                case KeyCode.Keypad9:
                    return Keyboard.current.numpad9Key.wasPressedThisFrame;

                case KeyCode.W:
                    return Keyboard.current.wKey.wasPressedThisFrame;

                case KeyCode.A:
                    return Keyboard.current.aKey.wasPressedThisFrame;

                case KeyCode.S:
                    return Keyboard.current.sKey.wasPressedThisFrame;

                case KeyCode.D:
                    return Keyboard.current.dKey.wasPressedThisFrame;

                case KeyCode.Space:
                    return Keyboard.current.spaceKey.wasPressedThisFrame;

                case KeyCode.LeftShift:
                    return Keyboard.current.leftShiftKey.wasPressedThisFrame;

                case KeyCode.RightShift:
                    return Keyboard.current.rightShiftKey.wasPressedThisFrame;

                case KeyCode.Escape:
                    return Keyboard.current.escapeKey.wasPressedThisFrame;

                case KeyCode.UpArrow:
                    return Keyboard.current.upArrowKey.wasPressedThisFrame;

                case KeyCode.DownArrow:
                    return Keyboard.current.downArrowKey.wasPressedThisFrame;

                case KeyCode.LeftArrow:
                    return Keyboard.current.leftArrowKey.wasPressedThisFrame;

                case KeyCode.RightArrow:
                    return Keyboard.current.rightArrowKey.wasPressedThisFrame;

                case KeyCode.Return:
                    return Keyboard.current.enterKey.wasPressedThisFrame;

                case KeyCode.Tab:
                    return Keyboard.current.tabKey.wasPressedThisFrame;

                case KeyCode.Backspace:
                    return Keyboard.current.backspaceKey.wasPressedThisFrame;

                case KeyCode.Delete:
                    return Keyboard.current.deleteKey.wasPressedThisFrame;

                case KeyCode.LeftControl:
                    return Keyboard.current.leftCtrlKey.wasPressedThisFrame;

                case KeyCode.RightControl:
                    return Keyboard.current.rightCtrlKey.wasPressedThisFrame;

                case KeyCode.LeftAlt:
                    return Keyboard.current.leftAltKey.wasPressedThisFrame;

                case KeyCode.RightAlt:
                    return Keyboard.current.rightAltKey.wasPressedThisFrame;

                case KeyCode.F1:
                    return Keyboard.current.f1Key.wasPressedThisFrame;

                case KeyCode.F2:
                    return Keyboard.current.f2Key.wasPressedThisFrame;

                case KeyCode.F3:
                    return Keyboard.current.f3Key.wasPressedThisFrame;

                case KeyCode.F4:
                    return Keyboard.current.f4Key.wasPressedThisFrame;

                case KeyCode.F5:
                    return Keyboard.current.f5Key.wasPressedThisFrame;

                case KeyCode.F6:
                    return Keyboard.current.f6Key.wasPressedThisFrame;

                case KeyCode.F7:
                    return Keyboard.current.f7Key.wasPressedThisFrame;

                case KeyCode.F8:
                    return Keyboard.current.f8Key.wasPressedThisFrame;

                case KeyCode.F9:
                    return Keyboard.current.f9Key.wasPressedThisFrame;

                case KeyCode.F10:
                    return Keyboard.current.f10Key.wasPressedThisFrame;

                case KeyCode.F11:
                    return Keyboard.current.f11Key.wasPressedThisFrame;

                case KeyCode.F12:
                    return Keyboard.current.f12Key.wasPressedThisFrame;

                case KeyCode.Alpha0:
                    return Keyboard.current.digit0Key.wasPressedThisFrame;

                case KeyCode.Alpha1:
                    return Keyboard.current.digit1Key.wasPressedThisFrame;

                case KeyCode.Alpha2:
                    return Keyboard.current.digit2Key.wasPressedThisFrame;

                case KeyCode.Alpha3:
                    return Keyboard.current.digit3Key.wasPressedThisFrame;

                case KeyCode.Alpha4:
                    return Keyboard.current.digit4Key.wasPressedThisFrame;

                case KeyCode.Alpha5:
                    return Keyboard.current.digit5Key.wasPressedThisFrame;

                case KeyCode.Alpha6:
                    return Keyboard.current.digit6Key.wasPressedThisFrame;

                case KeyCode.Alpha7:
                    return Keyboard.current.digit7Key.wasPressedThisFrame;

                case KeyCode.Alpha8:
                    return Keyboard.current.digit8Key.wasPressedThisFrame;

                case KeyCode.Alpha9:
                    return Keyboard.current.digit9Key.wasPressedThisFrame;

                case KeyCode.B:
                    return Keyboard.current.bKey.wasPressedThisFrame;

                case KeyCode.C:
                    return Keyboard.current.cKey.wasPressedThisFrame;

                case KeyCode.E:
                    return Keyboard.current.eKey.wasPressedThisFrame;

                case KeyCode.F:
                    return Keyboard.current.fKey.wasPressedThisFrame;

                case KeyCode.G:
                    return Keyboard.current.gKey.wasPressedThisFrame;

                case KeyCode.H:
                    return Keyboard.current.hKey.wasPressedThisFrame;

                case KeyCode.I:
                    return Keyboard.current.iKey.wasPressedThisFrame;

                case KeyCode.J:
                    return Keyboard.current.jKey.wasPressedThisFrame;

                case KeyCode.K:
                    return Keyboard.current.kKey.wasPressedThisFrame;

                case KeyCode.L:
                    return Keyboard.current.lKey.wasPressedThisFrame;

                case KeyCode.M:
                    return Keyboard.current.mKey.wasPressedThisFrame;

                case KeyCode.N:
                    return Keyboard.current.nKey.wasPressedThisFrame;

                case KeyCode.O:
                    return Keyboard.current.oKey.wasPressedThisFrame;

                case KeyCode.P:
                    return Keyboard.current.pKey.wasPressedThisFrame;

                case KeyCode.Q:
                    return Keyboard.current.qKey.wasPressedThisFrame;

                case KeyCode.R:
                    return Keyboard.current.rKey.wasPressedThisFrame;

                case KeyCode.T:
                    return Keyboard.current.tKey.wasPressedThisFrame;

                case KeyCode.U:
                    return Keyboard.current.uKey.wasPressedThisFrame;

                case KeyCode.V:
                    return Keyboard.current.vKey.wasPressedThisFrame;

                case KeyCode.X:
                    return Keyboard.current.xKey.wasPressedThisFrame;

                case KeyCode.Y:
                    return Keyboard.current.yKey.wasPressedThisFrame;

                case KeyCode.Z:
                    return Keyboard.current.zKey.wasPressedThisFrame;

                default:
                    return false;
            }
        }

        // hi again. yes its the same switch. no im not okay
        public static bool GetKey(KeyCode key)
        {
            if (Keyboard.current == null)
                return false;

            switch (key)
            {
                case KeyCode.None:
                    return false;

                case KeyCode.BackQuote:
                    return Keyboard.current.backquoteKey.isPressed;

                case KeyCode.Minus:
                    return Keyboard.current.minusKey.isPressed;

                case KeyCode.Equals:
                    return Keyboard.current.equalsKey.isPressed;

                case KeyCode.LeftBracket:
                    return Keyboard.current.leftBracketKey.isPressed;

                case KeyCode.RightBracket:
                    return Keyboard.current.rightBracketKey.isPressed;

                case KeyCode.Backslash:
                    return Keyboard.current.backslashKey.isPressed;

                case KeyCode.Semicolon:
                    return Keyboard.current.semicolonKey.isPressed;

                case KeyCode.Quote:
                    return Keyboard.current.quoteKey.isPressed;

                case KeyCode.Comma:
                    return Keyboard.current.commaKey.isPressed;

                case KeyCode.Period:
                    return Keyboard.current.periodKey.isPressed;

                case KeyCode.Slash:
                    return Keyboard.current.slashKey.isPressed;

                case KeyCode.CapsLock:
                    return Keyboard.current.capsLockKey.isPressed;

                case KeyCode.Insert:
                    return Keyboard.current.insertKey.isPressed;

                case KeyCode.Home:
                    return Keyboard.current.homeKey.isPressed;

                case KeyCode.End:
                    return Keyboard.current.endKey.isPressed;

                case KeyCode.PageUp:
                    return Keyboard.current.pageUpKey.isPressed;

                case KeyCode.PageDown:
                    return Keyboard.current.pageDownKey.isPressed;

                case KeyCode.Numlock:
                    return Keyboard.current.numLockKey.isPressed;

                case KeyCode.Print:
                    return Keyboard.current.printScreenKey.isPressed;

                case KeyCode.ScrollLock:
                    return Keyboard.current.scrollLockKey.isPressed;

                case KeyCode.Pause:
                    return Keyboard.current.pauseKey.isPressed;

                case KeyCode.KeypadEnter:
                    return Keyboard.current.numpadEnterKey.isPressed;

                case KeyCode.KeypadDivide:
                    return Keyboard.current.numpadDivideKey.isPressed;

                case KeyCode.KeypadMultiply:
                    return Keyboard.current.numpadMultiplyKey.isPressed;

                case KeyCode.KeypadMinus:
                    return Keyboard.current.numpadMinusKey.isPressed;

                case KeyCode.KeypadPlus:
                    return Keyboard.current.numpadPlusKey.isPressed;

                case KeyCode.KeypadPeriod:
                    return Keyboard.current.numpadPeriodKey.isPressed;

                case KeyCode.KeypadEquals:
                    return Keyboard.current.numpadEqualsKey.isPressed;

                case KeyCode.Keypad0:
                    return Keyboard.current.numpad0Key.isPressed;

                case KeyCode.Keypad1:
                    return Keyboard.current.numpad1Key.isPressed;

                case KeyCode.Keypad2:
                    return Keyboard.current.numpad2Key.isPressed;

                case KeyCode.Keypad3:
                    return Keyboard.current.numpad3Key.isPressed;

                case KeyCode.Keypad4:
                    return Keyboard.current.numpad4Key.isPressed;

                case KeyCode.Keypad5:
                    return Keyboard.current.numpad5Key.isPressed;

                case KeyCode.Keypad6:
                    return Keyboard.current.numpad6Key.isPressed;

                case KeyCode.Keypad7:
                    return Keyboard.current.numpad7Key.isPressed;

                case KeyCode.Keypad8:
                    return Keyboard.current.numpad8Key.isPressed;

                case KeyCode.Keypad9:
                    return Keyboard.current.numpad9Key.isPressed;

                case KeyCode.W:
                    return Keyboard.current.wKey.isPressed;

                case KeyCode.A:
                    return Keyboard.current.aKey.isPressed;

                case KeyCode.S:
                    return Keyboard.current.sKey.isPressed;

                case KeyCode.D:
                    return Keyboard.current.dKey.isPressed;

                case KeyCode.Space:
                    return Keyboard.current.spaceKey.isPressed;

                case KeyCode.LeftShift:
                    return Keyboard.current.leftShiftKey.isPressed;

                case KeyCode.RightShift:
                    return Keyboard.current.rightShiftKey.isPressed;

                case KeyCode.Escape:
                    return Keyboard.current.escapeKey.isPressed;

                case KeyCode.UpArrow:
                    return Keyboard.current.upArrowKey.isPressed;

                case KeyCode.DownArrow:
                    return Keyboard.current.downArrowKey.isPressed;

                case KeyCode.LeftArrow:
                    return Keyboard.current.leftArrowKey.isPressed;

                case KeyCode.RightArrow:
                    return Keyboard.current.rightArrowKey.isPressed;

                case KeyCode.Return:
                    return Keyboard.current.enterKey.isPressed;

                case KeyCode.Tab:
                    return Keyboard.current.tabKey.isPressed;

                case KeyCode.Backspace:
                    return Keyboard.current.backspaceKey.isPressed;

                case KeyCode.Delete:
                    return Keyboard.current.deleteKey.isPressed;

                case KeyCode.LeftControl:
                    return Keyboard.current.leftCtrlKey.isPressed;

                case KeyCode.RightControl:
                    return Keyboard.current.rightCtrlKey.isPressed;

                case KeyCode.LeftAlt:
                    return Keyboard.current.leftAltKey.isPressed;

                case KeyCode.RightAlt:
                    return Keyboard.current.rightAltKey.isPressed;

                case KeyCode.F1:
                    return Keyboard.current.f1Key.isPressed;

                case KeyCode.F2:
                    return Keyboard.current.f2Key.isPressed;

                case KeyCode.F3:
                    return Keyboard.current.f3Key.isPressed;

                case KeyCode.F4:
                    return Keyboard.current.f4Key.isPressed;

                case KeyCode.F5:
                    return Keyboard.current.f5Key.isPressed;

                case KeyCode.F6:
                    return Keyboard.current.f6Key.isPressed;

                case KeyCode.F7:
                    return Keyboard.current.f7Key.isPressed;

                case KeyCode.F8:
                    return Keyboard.current.f8Key.isPressed;

                case KeyCode.F9:
                    return Keyboard.current.f9Key.isPressed;

                case KeyCode.F10:
                    return Keyboard.current.f10Key.isPressed;

                case KeyCode.F11:
                    return Keyboard.current.f11Key.isPressed;

                case KeyCode.F12:
                    return Keyboard.current.f12Key.isPressed;

                case KeyCode.Alpha0:
                    return Keyboard.current.digit0Key.isPressed;

                case KeyCode.Alpha1:
                    return Keyboard.current.digit1Key.isPressed;

                case KeyCode.Alpha2:
                    return Keyboard.current.digit2Key.isPressed;

                case KeyCode.Alpha3:
                    return Keyboard.current.digit3Key.isPressed;

                case KeyCode.Alpha4:
                    return Keyboard.current.digit4Key.isPressed;

                case KeyCode.Alpha5:
                    return Keyboard.current.digit5Key.isPressed;

                case KeyCode.Alpha6:
                    return Keyboard.current.digit6Key.isPressed;

                case KeyCode.Alpha7:
                    return Keyboard.current.digit7Key.isPressed;

                case KeyCode.Alpha8:
                    return Keyboard.current.digit8Key.isPressed;

                case KeyCode.Alpha9:
                    return Keyboard.current.digit9Key.isPressed;

                case KeyCode.B:
                    return Keyboard.current.bKey.isPressed;

                case KeyCode.C:
                    return Keyboard.current.cKey.isPressed;

                case KeyCode.E:
                    return Keyboard.current.eKey.isPressed;

                case KeyCode.F:
                    return Keyboard.current.fKey.isPressed;

                case KeyCode.G:
                    return Keyboard.current.gKey.isPressed;

                case KeyCode.H:
                    return Keyboard.current.hKey.isPressed;

                case KeyCode.I:
                    return Keyboard.current.iKey.isPressed;

                case KeyCode.J:
                    return Keyboard.current.jKey.isPressed;

                case KeyCode.K:
                    return Keyboard.current.kKey.isPressed;

                case KeyCode.L:
                    return Keyboard.current.lKey.isPressed;

                case KeyCode.M:
                    return Keyboard.current.mKey.isPressed;

                case KeyCode.N:
                    return Keyboard.current.nKey.isPressed;

                case KeyCode.O:
                    return Keyboard.current.oKey.isPressed;

                case KeyCode.P:
                    return Keyboard.current.pKey.isPressed;

                case KeyCode.Q:
                    return Keyboard.current.qKey.isPressed;

                case KeyCode.R:
                    return Keyboard.current.rKey.isPressed;

                case KeyCode.T:
                    return Keyboard.current.tKey.isPressed;

                case KeyCode.U:
                    return Keyboard.current.uKey.isPressed;

                case KeyCode.V:
                    return Keyboard.current.vKey.isPressed;

                case KeyCode.X:
                    return Keyboard.current.xKey.isPressed;

                case KeyCode.Y:
                    return Keyboard.current.yKey.isPressed;

                case KeyCode.Z:
                    return Keyboard.current.zKey.isPressed;

                default:
                    return false;
            }
        }

        // three nickels. isnt it weird that it happened three times
        public static bool GetKeyUp(KeyCode key)
        {
            if (Keyboard.current == null)
                return false;

            switch (key)
            {
                case KeyCode.None:
                    return false;

                case KeyCode.BackQuote:
                    return Keyboard.current.backquoteKey.wasReleasedThisFrame;

                case KeyCode.Minus:
                    return Keyboard.current.minusKey.wasReleasedThisFrame;

                case KeyCode.Equals:
                    return Keyboard.current.equalsKey.wasReleasedThisFrame;

                case KeyCode.LeftBracket:
                    return Keyboard.current.leftBracketKey.wasReleasedThisFrame;

                case KeyCode.RightBracket:
                    return Keyboard.current.rightBracketKey.wasReleasedThisFrame;

                case KeyCode.Backslash:
                    return Keyboard.current.backslashKey.wasReleasedThisFrame;

                case KeyCode.Semicolon:
                    return Keyboard.current.semicolonKey.wasReleasedThisFrame;

                case KeyCode.Quote:
                    return Keyboard.current.quoteKey.wasReleasedThisFrame;

                case KeyCode.Comma:
                    return Keyboard.current.commaKey.wasReleasedThisFrame;

                case KeyCode.Period:
                    return Keyboard.current.periodKey.wasReleasedThisFrame;

                case KeyCode.Slash:
                    return Keyboard.current.slashKey.wasReleasedThisFrame;

                case KeyCode.CapsLock:
                    return Keyboard.current.capsLockKey.wasReleasedThisFrame;

                case KeyCode.Insert:
                    return Keyboard.current.insertKey.wasReleasedThisFrame;

                case KeyCode.Home:
                    return Keyboard.current.homeKey.wasReleasedThisFrame;

                case KeyCode.End:
                    return Keyboard.current.endKey.wasReleasedThisFrame;

                case KeyCode.PageUp:
                    return Keyboard.current.pageUpKey.wasReleasedThisFrame;

                case KeyCode.PageDown:
                    return Keyboard.current.pageDownKey.wasReleasedThisFrame;

                case KeyCode.Numlock:
                    return Keyboard.current.numLockKey.wasReleasedThisFrame;

                case KeyCode.Print:
                    return Keyboard.current.printScreenKey.wasReleasedThisFrame;

                case KeyCode.ScrollLock:
                    return Keyboard.current.scrollLockKey.wasReleasedThisFrame;

                case KeyCode.Pause:
                    return Keyboard.current.pauseKey.wasReleasedThisFrame;

                case KeyCode.KeypadEnter:
                    return Keyboard.current.numpadEnterKey.wasReleasedThisFrame;

                case KeyCode.KeypadDivide:
                    return Keyboard.current.numpadDivideKey.wasReleasedThisFrame;

                case KeyCode.KeypadMultiply:
                    return Keyboard.current.numpadMultiplyKey.wasReleasedThisFrame;

                case KeyCode.KeypadMinus:
                    return Keyboard.current.numpadMinusKey.wasReleasedThisFrame;

                case KeyCode.KeypadPlus:
                    return Keyboard.current.numpadPlusKey.wasReleasedThisFrame;

                case KeyCode.KeypadPeriod:
                    return Keyboard.current.numpadPeriodKey.wasReleasedThisFrame;

                case KeyCode.KeypadEquals:
                    return Keyboard.current.numpadEqualsKey.wasReleasedThisFrame;

                case KeyCode.Keypad0:
                    return Keyboard.current.numpad0Key.wasReleasedThisFrame;

                case KeyCode.Keypad1:
                    return Keyboard.current.numpad1Key.wasReleasedThisFrame;

                case KeyCode.Keypad2:
                    return Keyboard.current.numpad2Key.wasReleasedThisFrame;

                case KeyCode.Keypad3:
                    return Keyboard.current.numpad3Key.wasReleasedThisFrame;

                case KeyCode.Keypad4:
                    return Keyboard.current.numpad4Key.wasReleasedThisFrame;

                case KeyCode.Keypad5:
                    return Keyboard.current.numpad5Key.wasReleasedThisFrame;

                case KeyCode.Keypad6:
                    return Keyboard.current.numpad6Key.wasReleasedThisFrame;

                case KeyCode.Keypad7:
                    return Keyboard.current.numpad7Key.wasReleasedThisFrame;

                case KeyCode.Keypad8:
                    return Keyboard.current.numpad8Key.wasReleasedThisFrame;

                case KeyCode.Keypad9:
                    return Keyboard.current.numpad9Key.wasReleasedThisFrame;

                case KeyCode.W:
                    return Keyboard.current.wKey.wasReleasedThisFrame;

                case KeyCode.A:
                    return Keyboard.current.aKey.wasReleasedThisFrame;

                case KeyCode.S:
                    return Keyboard.current.sKey.wasReleasedThisFrame;

                case KeyCode.D:
                    return Keyboard.current.dKey.wasReleasedThisFrame;

                case KeyCode.Space:
                    return Keyboard.current.spaceKey.wasReleasedThisFrame;

                case KeyCode.LeftShift:
                    return Keyboard.current.leftShiftKey.wasReleasedThisFrame;

                case KeyCode.RightShift:
                    return Keyboard.current.rightShiftKey.wasReleasedThisFrame;

                case KeyCode.Escape:
                    return Keyboard.current.escapeKey.wasReleasedThisFrame;

                case KeyCode.UpArrow:
                    return Keyboard.current.upArrowKey.wasReleasedThisFrame;

                case KeyCode.DownArrow:
                    return Keyboard.current.downArrowKey.wasReleasedThisFrame;

                case KeyCode.LeftArrow:
                    return Keyboard.current.leftArrowKey.wasReleasedThisFrame;

                case KeyCode.RightArrow:
                    return Keyboard.current.rightArrowKey.wasReleasedThisFrame;

                case KeyCode.Return:
                    return Keyboard.current.enterKey.wasReleasedThisFrame;

                case KeyCode.Tab:
                    return Keyboard.current.tabKey.wasReleasedThisFrame;

                case KeyCode.Backspace:
                    return Keyboard.current.backspaceKey.wasReleasedThisFrame;

                case KeyCode.Delete:
                    return Keyboard.current.deleteKey.wasReleasedThisFrame;

                case KeyCode.LeftControl:
                    return Keyboard.current.leftCtrlKey.wasReleasedThisFrame;

                case KeyCode.RightControl:
                    return Keyboard.current.rightCtrlKey.wasReleasedThisFrame;

                case KeyCode.LeftAlt:
                    return Keyboard.current.leftAltKey.wasReleasedThisFrame;

                case KeyCode.RightAlt:
                    return Keyboard.current.rightAltKey.wasReleasedThisFrame;

                case KeyCode.F1:
                    return Keyboard.current.f1Key.wasReleasedThisFrame;

                case KeyCode.F2:
                    return Keyboard.current.f2Key.wasReleasedThisFrame;

                case KeyCode.F3:
                    return Keyboard.current.f3Key.wasReleasedThisFrame;

                case KeyCode.F4:
                    return Keyboard.current.f4Key.wasReleasedThisFrame;

                case KeyCode.F5:
                    return Keyboard.current.f5Key.wasReleasedThisFrame;

                case KeyCode.F6:
                    return Keyboard.current.f6Key.wasReleasedThisFrame;

                case KeyCode.F7:
                    return Keyboard.current.f7Key.wasReleasedThisFrame;

                case KeyCode.F8:
                    return Keyboard.current.f8Key.wasReleasedThisFrame;

                case KeyCode.F9:
                    return Keyboard.current.f9Key.wasReleasedThisFrame;

                case KeyCode.F10:
                    return Keyboard.current.f10Key.wasReleasedThisFrame;

                case KeyCode.F11:
                    return Keyboard.current.f11Key.wasReleasedThisFrame;

                case KeyCode.F12:
                    return Keyboard.current.f12Key.wasReleasedThisFrame;

                case KeyCode.Alpha0:
                    return Keyboard.current.digit0Key.wasReleasedThisFrame;

                case KeyCode.Alpha1:
                    return Keyboard.current.digit1Key.wasReleasedThisFrame;

                case KeyCode.Alpha2:
                    return Keyboard.current.digit2Key.wasReleasedThisFrame;

                case KeyCode.Alpha3:
                    return Keyboard.current.digit3Key.wasReleasedThisFrame;

                case KeyCode.Alpha4:
                    return Keyboard.current.digit4Key.wasReleasedThisFrame;

                case KeyCode.Alpha5:
                    return Keyboard.current.digit5Key.wasReleasedThisFrame;

                case KeyCode.Alpha6:
                    return Keyboard.current.digit6Key.wasReleasedThisFrame;

                case KeyCode.Alpha7:
                    return Keyboard.current.digit7Key.wasReleasedThisFrame;

                case KeyCode.Alpha8:
                    return Keyboard.current.digit8Key.wasReleasedThisFrame;

                case KeyCode.Alpha9:
                    return Keyboard.current.digit9Key.wasReleasedThisFrame;

                case KeyCode.B:
                    return Keyboard.current.bKey.wasReleasedThisFrame;

                case KeyCode.C:
                    return Keyboard.current.cKey.wasReleasedThisFrame;

                case KeyCode.E:
                    return Keyboard.current.eKey.wasReleasedThisFrame;

                case KeyCode.F:
                    return Keyboard.current.fKey.wasReleasedThisFrame;

                case KeyCode.G:
                    return Keyboard.current.gKey.wasReleasedThisFrame;

                case KeyCode.H:
                    return Keyboard.current.hKey.wasReleasedThisFrame;

                case KeyCode.I:
                    return Keyboard.current.iKey.wasReleasedThisFrame;

                case KeyCode.J:
                    return Keyboard.current.jKey.wasReleasedThisFrame;

                case KeyCode.K:
                    return Keyboard.current.kKey.wasReleasedThisFrame;

                case KeyCode.L:
                    return Keyboard.current.lKey.wasReleasedThisFrame;

                case KeyCode.M:
                    return Keyboard.current.mKey.wasReleasedThisFrame;

                case KeyCode.N:
                    return Keyboard.current.nKey.wasReleasedThisFrame;

                case KeyCode.O:
                    return Keyboard.current.oKey.wasReleasedThisFrame;

                case KeyCode.P:
                    return Keyboard.current.pKey.wasReleasedThisFrame;

                case KeyCode.Q:
                    return Keyboard.current.qKey.wasReleasedThisFrame;

                case KeyCode.R:
                    return Keyboard.current.rKey.wasReleasedThisFrame;

                case KeyCode.T:
                    return Keyboard.current.tKey.wasReleasedThisFrame;

                case KeyCode.U:
                    return Keyboard.current.uKey.wasReleasedThisFrame;

                case KeyCode.V:
                    return Keyboard.current.vKey.wasReleasedThisFrame;

                case KeyCode.X:
                    return Keyboard.current.xKey.wasReleasedThisFrame;

                case KeyCode.Y:
                    return Keyboard.current.yKey.wasReleasedThisFrame;

                case KeyCode.Z:
                    return Keyboard.current.zKey.wasReleasedThisFrame;

                default:
                    return false;
            }
        }

        public static bool GetMouseButtonDown(int button)
        {
            if (Mouse.current == null)
                return false;

            switch (button)
            {
                case 0:
                    return Mouse.current.leftButton.wasPressedThisFrame;

                case 1:
                    return Mouse.current.rightButton.wasPressedThisFrame;

                case 2:
                    return Mouse.current.middleButton.wasPressedThisFrame;

                default:
                    return false;
            }
        }

        public static bool GetMouseButton(int button)
        {
            if (Mouse.current == null)
                return false;

            switch (button)
            {
                case 0:
                    return Mouse.current.leftButton.isPressed;

                case 1:
                    return Mouse.current.rightButton.isPressed;

                case 2:
                    return Mouse.current.middleButton.isPressed;

                default:
                    return false;
            }
        }

        public static bool GetMouseButtonUp(int button)
        {
            if (Mouse.current == null)
                return false;

            switch (button)
            {
                case 0:
                    return Mouse.current.leftButton.wasReleasedThisFrame;

                case 1:
                    return Mouse.current.rightButton.wasReleasedThisFrame;

                case 2:
                    return Mouse.current.middleButton.wasReleasedThisFrame;

                default:
                    return false;
            }
        }

        public static Vector2 GetMousePosition()
        {
            if (Mouse.current == null)
                return Vector2.zero;

            return Mouse.current.position.ReadValue();
        }

        public static Vector2 GetMouseDelta()
        {
            if (Mouse.current == null)
                return Vector2.zero;

            return Mouse.current.delta.ReadValue();
        }

        public static float GetMouseScrollDelta()
        {
            if (Mouse.current == null)
                return 0f;

            return Mouse.current.scroll.ReadValue().y;
        }

        public static bool GetControllerButtonDown(string button, bool isLeft = false)
        {
            switch (button.ToLower().Trim())
            {
                case "primary":
                    return isLeft ? ControllerInputPoller.instance.leftControllerPrimaryButton : ControllerInputPoller.instance.rightControllerPrimaryButton;

                case "secondary":
                    return isLeft ? ControllerInputPoller.instance.leftControllerSecondaryButton : ControllerInputPoller.instance.rightControllerSecondaryButton;

                case "grip":
                    return isLeft ? ControllerInputPoller.instance.leftControllerGripFloat > 0.5f : ControllerInputPoller.instance.rightControllerGripFloat > 0.5f;

                case "thumbstick":
                    return Plugin.GetJoystickDown(isLeft);
            }
            return false;
        }
    }
}
