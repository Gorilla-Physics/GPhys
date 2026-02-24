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
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    [Serializable]
    public struct NavCell
    {
        public bool walkable;
        public float height;
        public Vector3 normal;
    }

    [Serializable]
    public class NavData
    {
        public int width;
        public int depth;
        public float cellSize;
        public NavCell[] cells;
    }

    public class NavigationPrinter : Singleton<NavigationPrinter>
    {
        public LayerMask groundLayer = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

        public float cellSize = 1f;
        public int gridWidth = 100;
        public int gridDepth = 100;
        public float maxHeight = 100f;

        private NavData currentData;

        public void Bake(Vector3 origin, bool useSceneBoundsAsParams = false)
        {
            // calculate grid width and depth from scene bounds if requested
            if(useSceneBoundsAsParams)
            {
                Bounds sceneBounds = new Bounds(Vector3.zero, Vector3.zero);
                Renderer[] renderers = FindObjectsOfType<Renderer>();
                foreach (Renderer rend in renderers)
                {
                    sceneBounds.Encapsulate(rend.bounds);
                }
                gridWidth = Mathf.CeilToInt(sceneBounds.size.x / cellSize);
                gridDepth = Mathf.CeilToInt(sceneBounds.size.z / cellSize);
                origin = new Vector3(sceneBounds.min.x, sceneBounds.min.y, sceneBounds.min.z);
            }

            NavData data = new NavData();
            data.width = gridWidth;
            data.depth = gridDepth;
            data.cellSize = cellSize;
            data.cells = new NavCell[gridWidth * gridDepth];

            for (int z = 0; z < gridDepth; z++)
            {
                for (int x = 0; x < gridWidth; x++)
                {
                    int idx = z * gridWidth + x;

                    float worldX = origin.x + x * cellSize;
                    float worldZ = origin.z + z * cellSize;
                    Vector3 rayStart = new Vector3(worldX, origin.y + maxHeight, worldZ);

                    RaycastHit hit;
                    NavCell cell = new NavCell();
                    if (Physics.Raycast(rayStart, Vector3.down, out hit, maxHeight * 2f, groundLayer, QueryTriggerInteraction.Ignore))
                    {
                        cell.walkable = true;
                        cell.height = hit.point.y;
                        cell.normal = hit.normal;
                    }
                    else
                    {
                        cell.walkable = false;
                        cell.height = float.MinValue;
                        cell.normal = Vector3.up;
                    }

                    data.cells[idx] = cell;
                }
            }

            currentData = data;
        }

        public void Save(string path)
        {
            if (currentData == null)
            {
                Debug.LogError("NavigationPrinter: No data to save.");
                return;
            }

            using (BinaryWriter writer = new BinaryWriter(File.Open(path, FileMode.Create)))
            {
                writer.Write(currentData.width);
                writer.Write(currentData.depth);
                writer.Write(currentData.cellSize);

                for (int i = 0; i < currentData.cells.Length; i++)
                {
                    NavCell c = currentData.cells[i];
                    writer.Write(c.walkable);
                    writer.Write(c.height);
                    writer.Write(c.normal.x);
                    writer.Write(c.normal.y);
                    writer.Write(c.normal.z);
                }
            }

            Debug.Log("NavigationPrinter: Saved nav to " + path);
        }

        public void Load(string path)
        {
            if (!File.Exists(path))
            {
                Debug.LogError("NavigationPrinter: File not found: " + path);
                return;
            }

            NavData data = new NavData();

            using (BinaryReader reader = new BinaryReader(File.Open(path, FileMode.Open)))
            {
                data.width = reader.ReadInt32();
                data.depth = reader.ReadInt32();
                data.cellSize = reader.ReadSingle();
                data.cells = new NavCell[data.width * data.depth];

                for (int i = 0; i < data.cells.Length; i++)
                {
                    NavCell c = new NavCell();
                    c.walkable = reader.ReadBoolean();
                    c.height = reader.ReadSingle();
                    c.normal.x = reader.ReadSingle();
                    c.normal.y = reader.ReadSingle();
                    c.normal.z = reader.ReadSingle();
                    data.cells[i] = c;
                }
            }

            currentData = data;
            Debug.Log("NavigationPrinter: Loaded nav from " + path);
        }

        public NavCell GetCell(int x, int z)
        {
            if (currentData == null) throw new InvalidOperationException("Nav data not loaded");
            int idx = z * currentData.width + x;
            return currentData.cells[idx];
        }
    }
}
