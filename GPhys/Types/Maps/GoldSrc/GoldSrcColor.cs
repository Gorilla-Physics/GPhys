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
using System.IO;
using System.Linq;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcColor
    {
        internal readonly byte[] Texture = new byte[256];
        internal readonly byte[] Light = new byte[1021];
        internal readonly bool Overbright;

        private GoldSrcColor(float gamma, float textureGamma, float lightGamma, float brightness, bool overbright)
        {
            for (int i = 0; i < Texture.Length; i++)
                Texture[i] = (byte)(Math.Pow(i / 255d, textureGamma / gamma) * 255d);

            float knee = .125f - .075f * Math.Min(brightness, 1f) * Math.Min(brightness, 1f);
            double scale = overbright ? 1d : Math.Pow(2d, 1d / lightGamma);
            for (int i = 0; i < Light.Length; i++)
            {
                double sample = Math.Pow(Math.Min(i * scale / 255d, 1d), lightGamma) * Math.Max(1f, brightness);
                double corrected = sample <= knee ? sample * .125d / knee : .125d + (sample - knee) * .875d / (1d - knee);
                Light[i] = (byte)Math.Min(255, Math.Pow(corrected, 1d / gamma) * 255d);
            }
            Overbright = overbright;
        }

        internal static GoldSrcColor Read(string[] directories)
        {
            float gamma = 2.5f, textureGamma = 2f, lightGamma = 2.5f, brightness = 0f;
            bool overbright = false;
            string config = directories.Select(directory => Path.Combine(directory, "config.cfg")).FirstOrDefault(File.Exists);
            if (config != null)
            {
                foreach (string line in File.ReadLines(config))
                {
                    var values = MapKeyValues.Tokenize(line);
                    if (values.Count != 2 || !float.TryParse(values[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                        || !float.IsFinite(value)) continue;
                    switch (values[0].ToLowerInvariant())
                    {
                        case "gamma": gamma = Math.Clamp(value, 1.8f, 3f); break;
                        case "texgamma": textureGamma = Math.Clamp(value, 1.8f, 3f); break;
                        case "lightgamma": lightGamma = Math.Clamp(value, 1.8f, 3f); break;
                        case "brightness": brightness = Math.Clamp(value, 0f, 3f); break;
                        case "gl_overbright": overbright = value != 0f; break;
                    }
                }
            }
            return new GoldSrcColor(gamma, textureGamma, lightGamma, brightness, overbright);
        }
    }
}
