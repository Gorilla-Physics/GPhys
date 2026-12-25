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

using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys
{
    public class LogNotify : MonoBehaviour
    {
        public static GPhys.Types.GConsole.ConVar gphys_log_notify = new GPhys.Types.GConsole.ConVar("gphys_log_notify", "0",
            "Show GPhys log lines in the top left like Half-Life developer text. 1 = warnings and errors, 2 = everything.");
        public static GPhys.Types.GConsole.ConVar gphys_log_notifytime = new GPhys.Types.GConsole.ConVar("gphys_log_notifytime", "3",
            "How many seconds a notify line hangs around before it scrolls off.");
        public static GPhys.Types.GConsole.ConVar gphys_log_notifylines = new GPhys.Types.GConsole.ConVar("gphys_log_notifylines", "4",
            "How many notify lines fit on screen at once.");

        struct Line { public string text; public Color color; public float born; }

        static readonly List<Line> lines = new();
        static readonly object gate = new();
        // Singleton.cs sitting in Abstracts like a dog at the window waiting to be used. anyway heres another instance field
        static LogNotify instance;

        static readonly Color InfoColor = new Color32(255, 160, 0, 255);
        static readonly Color WarnColor = new Color32(255, 230, 120, 255);
        static readonly Color ErrorColor = new Color32(255, 16, 16, 255);

        Font font;
        GUIStyle style;
        TextMesh vrText;
        readonly StringBuilder sb = new();

        public static void Push(string text, int level)
        {
            int mode = gphys_log_notify.GetInt();
            if (mode <= 0 || (mode == 1 && level == 0)) return;
            var color = level == 2 ? ErrorColor : level == 1 ? WarnColor : InfoColor;
            lock (gate)
            {
                lines.Add(new Line { text = text, color = color, born = -1f });
                while (lines.Count > 32) lines.RemoveAt(0);
            }
        }

        public static void Ensure()
        {
            if (instance) return;
            var go = new GameObject("GPhys Log Notify");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LogNotify>();
        }

        void Awake()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Verdana", "Tahoma", "DejaVu Sans" }, 14);
            if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        void Update()
        {
            float now = Time.unscaledTime;
            float life = Mathf.Max(0.1f, gphys_log_notifytime.GetFloat());
            int max = Mathf.Clamp(gphys_log_notifylines.GetInt(), 1, 32);
            sb.Clear();
            lock (gate)
            {
                for (int i = 0; i < lines.Count; i++)
                    if (lines[i].born < 0f) { var l = lines[i]; l.born = now; lines[i] = l; }
                lines.RemoveAll(l => now - l.born > life);
                while (lines.Count > max) lines.RemoveAt(0);
                foreach (var l in lines)
                    sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(l.color)).Append('>')
                      .Append(Escape(l.text)).Append("</color>\n");
            }
            UpdateVr(sb.ToString());
        }

        void UpdateVr(string text)
        {
            var tagger = GorillaTagger.Instance;
            var head = tagger && tagger.mainCamera ? tagger.mainCamera.transform : Camera.main ? Camera.main.transform : null;
            if (!head || text.Length == 0) { if (vrText) vrText.gameObject.SetActive(false); return; }
            if (!vrText)
            {
                var go = new GameObject("GPhys Log Notify VR");
                vrText = go.AddComponent<TextMesh>();
                vrText.font = font;
                vrText.fontSize = 48;
                vrText.characterSize = 0.0022f;
                vrText.anchor = TextAnchor.UpperLeft;
                vrText.richText = true;
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = new Material(font.material);
                mr.sharedMaterial.renderQueue = 5000;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (vrText.transform.parent != head)
            {
                vrText.transform.SetParent(head, false);
                vrText.transform.localPosition = new Vector3(-0.32f, 0.2f, 0.6f);
                vrText.transform.localRotation = Quaternion.identity;
                vrText.transform.localScale = Vector3.one;
            }
            vrText.gameObject.SetActive(true);
            vrText.text = text;
        }

        void OnGUI()
        {
            if (sb.Length == 0) return;
            style ??= new GUIStyle { font = font, richText = true, wordWrap = false };
            style.fontSize = Mathf.Max(11, Screen.height / 60);
            float y = 0f, h = style.fontSize + 1f;
            lock (gate)
            {
                foreach (var l in lines)
                {
                    if (l.born < 0f) continue;
                    var c = new GUIContent(Escape(l.text));
                    style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
                    GUI.Label(new Rect(9f, y + 1f, Screen.width, h), c, style);
                    style.normal.textColor = l.color;
                    GUI.Label(new Rect(8f, y, Screen.width, h), c, style);
                    y += h;
                }
            }
        }

        static string Escape(string s) => s.Replace("<", "<​");
    }
}
