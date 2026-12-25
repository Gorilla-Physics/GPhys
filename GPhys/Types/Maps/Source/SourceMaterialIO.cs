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
using System.Collections;
using System.Globalization;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private Action<GameObject, string, int> setTextureFrame;
        private Func<GameObject, string, string, float, bool> setMaterialVar;

        private bool MaterialInput(Actor actor, string input, string parameter)
        {
            var keys = actor.Entity.Keys;
            if (actor.Entity.Kind == "env_texturetoggle" &&
                input is "settextureindex" or "incrementtextureindex")
            {
                if (targets.TryGetValue(keys.Get("target"), out var named))
                    foreach (var receiver in named)
                    {
                        if (receiver.Removed || receiver.TemplateOnly || !receiver.Object) continue;
                        if (input == "incrementtextureindex") receiver.TextureFrame++;
                        else if (int.TryParse(parameter, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index))
                            receiver.TextureFrame = index;
                        else continue;
                        setTextureFrame?.Invoke(receiver.Object, "", receiver.TextureFrame);
                    }
                return true;
            }
            if (actor.Entity.Kind != "material_modify_control") return false;
            string variable = keys.Get("materialVar");

            var target = actor.Object.transform.parent;
            if (!target || target == transform) return false;
            string material = SourceContent.Normalize(keys.Get("materialName"));
            if (material.StartsWith("materials/", StringComparison.Ordinal)) material = material.Substring(10);
            if (material.EndsWith(".vmt", StringComparison.Ordinal)) material = material.Substring(0, material.Length - 4);
            if (material.Length == 0) return false;

            if (input == "setmaterialvar" && TryNumber(parameter, out float frame))
            {
                StopMaterialMotion(actor);
                SetVar(target.gameObject, material, variable, frame);
                return true;
            }
            if (input != "startfloatlerp") return false;
            var parts = parameter.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 4 || !TryNumber(parts[0], out float from) ||
                !TryNumber(parts[1], out float to) || !TryNumber(parts[2], out float duration)) return true;
            StopMaterialMotion(actor);
            if (duration <= 0f)
                SetVar(target.gameObject, material, variable, to);
            else
                actor.MaterialMotion = StartCoroutine(LerpVar(target.gameObject, material, variable, from, to, duration));
            return true;
        }

        private void StopMaterialMotion(Actor actor)
        {
            if (actor.MaterialMotion == null) return;
            StopCoroutine(actor.MaterialMotion);
            actor.MaterialMotion = null;
        }

        private void SetVar(GameObject target, string material, string variable, float value)
        {
            if (variable.Equals("$frame", StringComparison.OrdinalIgnoreCase)) setTextureFrame?.Invoke(target, material, Mathf.FloorToInt(value));
            else setMaterialVar?.Invoke(target, material, variable, value);
        }

        private IEnumerator LerpVar(GameObject target, string material, string variable, float from, float to, float duration)
        {
            float start = Time.time, last = float.NaN;
            bool frames = variable.Equals("$frame", StringComparison.OrdinalIgnoreCase);
            while (target)
            {
                float progress = Mathf.Clamp01((Time.time - start) / duration);
                float now = Mathf.Lerp(from, to, progress);
                if (frames) now = Mathf.Floor(now);
                if (now != last) SetVar(target, material, variable, now);
                if (progress >= 1f) yield break;
                last = now;
                yield return null;
            }
        }

        internal static bool TryNumber(string text, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value);
    }
}
