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
using UnityEngine;

namespace GPhys.Tests.SourceDspRooms
{
    public sealed class FixtureRoom
    {
        public string Name;
        public float Width;
        public float Length;
        public float Height;
        public bool Ceiling = true;
        public bool[] Walls = { true, true, true, true };
        public string Material = "concrete";

        public int ExpectShape = -1;

        public Vector3 Origin;
    }

    public static class DspRoomFixture
    {
        public const float WallThickness = 0.5f;
        public const float NodeSpacing = 2.0f;

        public static readonly FixtureRoom[] Rooms =
        {
            new FixtureRoom
            {
                Name = "duct", Width = 0.9f, Length = 8.0f, Height = 1.2f,
                Material = "metal", ExpectShape = 1,
            },
            new FixtureRoom
            {
                Name = "hall", Width = 1.8f, Length = 15.0f, Height = 3.0f,
                Material = "concrete", ExpectShape = 2,
            },
            new FixtureRoom
            {
                Name = "tunnel", Width = 4.6f, Length = 40.0f, Height = 4.0f,
                Material = "concrete", ExpectShape = 3,
            },
            new FixtureRoom
            {
                Name = "closet", Width = 2.5f, Length = 3.0f, Height = 2.8f,
                Material = "wood", ExpectShape = 0,
            },
            new FixtureRoom
            {
                Name = "room", Width = 7.0f, Length = 8.0f, Height = 3.4f,
                Material = "concrete", ExpectShape = 0,
            },
            new FixtureRoom
            {
                Name = "warehouse", Width = 24.0f, Length = 30.0f, Height = 10.0f,
                Material = "concrete", ExpectShape = 0,
            },
            new FixtureRoom
            {
                Name = "courtyard", Width = 22.0f, Length = 26.0f, Height = 22.0f,
                Ceiling = false, Material = "concrete", ExpectShape = 6,
            },
            new FixtureRoom
            {
                Name = "alley", Width = 3.0f, Length = 40.0f, Height = 22.0f,
                Ceiling = false, Material = "concrete", ExpectShape = 5,
            },
            new FixtureRoom
            {
                Name = "street", Width = 9.0f, Length = 45.0f, Height = 22.0f,
                Ceiling = false, Material = "concrete", ExpectShape = 4,
            },
            new FixtureRoom
            {
                Name = "open yard", Width = 22.0f, Length = 26.0f, Height = 22.0f,
                Ceiling = false, Walls = new[] { true, true, true, false },
                Material = "concrete", ExpectShape = 10,
            },
            new FixtureRoom
            {
                Name = "open field", Width = 60.0f, Length = 60.0f, Height = 30.0f,
                Ceiling = false, Walls = new[] { false, false, false, false },
                Material = "concrete", ExpectShape = 7,
            },
        };

        public static float ReflectivityOfMaterial(string name)
        {
            if (string.IsNullOrEmpty(name))
                return 0.5f;

            switch (name)
            {
                case "metal": return 0.83f;
                case "tile": return 0.99f;
                case "concrete": return 0.66f;
                case "glass": return 0.66f;
                case "wood": return 0.33f;
                case "carpet": return 0.03f;
                default: return 0.5f;
            }
        }

        public const float RoomGap = 150f;

        public static void Layout()
        {
            float x = 0f;

            for (int i = 0; i < Rooms.Length; i++)
            {
                FixtureRoom r = Rooms[i];

                x += r.Width * 0.5f + RoomGap;

                r.Origin = new Vector3(x, 0f, 0f);

                x += r.Width * 0.5f;
            }
        }

        public static bool FullyEnclosed(FixtureRoom r)
        {
            for (int i = 0; i < r.Walls.Length; i++)
            {
                if (!r.Walls[i])
                    return false;
            }

            return true;
        }

        public static GameObject Build(FixtureRoom r, out List<Vector3> nodes)
        {
            GameObject root = new GameObject("room_" + r.Name);
            root.transform.position = r.Origin;

            float hw = r.Width * 0.5f;
            float hl = r.Length * 0.5f;

            AddBox(root, r, "floor",
                   new Vector3(0f, -WallThickness * 0.5f, 0f),
                   new Vector3(r.Width + WallThickness * 2f, WallThickness, r.Length + WallThickness * 2f));

            if (r.Ceiling)
            {
                AddBox(root, r, "ceiling",
                       new Vector3(0f, r.Height + WallThickness * 0.5f, 0f),
                       new Vector3(r.Width + WallThickness * 2f, WallThickness, r.Length + WallThickness * 2f));
            }

            if (r.Walls[0])
                AddBox(root, r, "wall-x", new Vector3(-hw - WallThickness * 0.5f, r.Height * 0.5f, 0f),
                       new Vector3(WallThickness, r.Height, r.Length + WallThickness * 2f));

            if (r.Walls[1])
                AddBox(root, r, "wall+x", new Vector3(hw + WallThickness * 0.5f, r.Height * 0.5f, 0f),
                       new Vector3(WallThickness, r.Height, r.Length + WallThickness * 2f));

            if (r.Walls[2])
                AddBox(root, r, "wall-z", new Vector3(0f, r.Height * 0.5f, -hl - WallThickness * 0.5f),
                       new Vector3(r.Width + WallThickness * 2f, r.Height, WallThickness));

            if (r.Walls[3])
                AddBox(root, r, "wall+z", new Vector3(0f, r.Height * 0.5f, hl + WallThickness * 0.5f),
                       new Vector3(r.Width + WallThickness * 2f, r.Height, WallThickness));

            nodes = new List<Vector3>();

            float margin = 0.6f;

            for (float nz = -hl + margin; nz <= hl - margin + 0.001f; nz += NodeSpacing)
            {
                for (float nx = -hw + margin; nx <= hw - margin + 0.001f; nx += NodeSpacing)
                    nodes.Add(r.Origin + new Vector3(nx, 0f, nz));
            }

            if (nodes.Count == 0)
                nodes.Add(r.Origin);

            return root;
        }

        private static void AddBox(GameObject root, FixtureRoom r, string name, Vector3 local, Vector3 size)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);

            go.name = r.Material + "_" + name;
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = local;
            go.transform.localScale = size;

            Renderer rend = go.GetComponent<Renderer>();

            if (rend != null)
                rend.sharedMaterial = MaterialFor(r.Material);
        }

        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        private static Material MaterialFor(string material)
        {
            if (Materials.TryGetValue(material, out Material cached) && cached != null)
                return cached;

            Material mat = Resources.Load<Material>("mat_" + material);

            if (mat == null)
            {
                Shader shader = Shader.Find("Legacy Shaders/Diffuse")
                                ?? Shader.Find("Standard")
                                ?? Shader.Find("Unlit/Color")
                                ?? Shader.Find("Sprites/Default");

                if (shader == null)
                {
                    Debug.LogWarning("no usable shader in the player; surfaces will render magenta");
                    return null;
                }

                mat = new Material(shader);
            }
            else
            {
                mat = new Material(mat);
            }

            mat.color = ColourOf(material);

            Materials[material] = mat;

            return mat;
        }

        public static Color ColourOf(string material)
        {
            switch (material)
            {
                case "metal": return new Color(0.62f, 0.64f, 0.68f);
                case "tile": return new Color(0.88f, 0.90f, 0.92f);
                case "wood": return new Color(0.52f, 0.37f, 0.21f);
                case "carpet": return new Color(0.35f, 0.20f, 0.22f);
                default: return new Color(0.58f, 0.57f, 0.54f);
            }
        }

        public static readonly string[] MaterialNames =
        {
            "metal", "tile", "concrete", "glass", "wood", "carpet",
        };
    }
}
