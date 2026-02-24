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
using System.IO;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text;

namespace GPhys.Types
{
    [Serializable]
    public class Config
    {
        public float MasterVolume { get; set; } = 1.0f;
        public float SoundVolume { get; set; } = 1.0f;
        public float MusicVolume { get; set; } = 1.0f;
        public float HEVVolume { get; set; } = 1.0f;
    }

    public static class EmbeddableCF
    {
        private static readonly string FilePath = "config.bin";

        public static void Save(Config cfg)
        {
            using (var stream = new FileStream(FilePath, FileMode.Create, FileAccess.Write))
            {
                var formatter = new BinaryFormatter();
                formatter.Serialize(stream, cfg);
            }
        }

        public static Config Load()
        {
            if (!File.Exists(FilePath))
                return new Config();

            using (var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read))
            {
                var formatter = new BinaryFormatter();
                return (Config)formatter.Deserialize(stream);
            }
        }
    }
}
