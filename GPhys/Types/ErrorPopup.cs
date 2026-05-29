// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public class ErrorPopup : Singleton<ErrorPopup>
    {
        // Import MessageBoxW (Unicode version) to support special characters and symbols
        [DllImport("user32.dll", EntryPoint = "MessageBoxW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int MessageBox(IntPtr hwnd, string lpText, string lpCaption, uint uType);

        // Win32 Constants for styling the popup
        private const uint MB_OK = 0x00000000;
        private const uint MB_ICONERROR = 0x00000010;
        private const uint MB_TOPMOST = 0x00040000;

        public void Show(string message, string title = "GPhys Error", bool crashGameAlong = false)
        {
            uint style = MB_OK | MB_ICONERROR | MB_TOPMOST;

            CLog($"Error Popup: {title} - {message}", GConsole.LogLevel.Info);
            MessageBox(IntPtr.Zero, message, title, style);

            if (crashGameAlong)
            {
                System.Diagnostics.Process.GetCurrentProcess().Kill();
            }
        }
    }
}
