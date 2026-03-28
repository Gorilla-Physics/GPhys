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
using System.Text;
using UnityEngine;
using Random = System.Random;

namespace GPhys.Types
{
    public class AudioList
    {
        private struct Entry
        {
            public AudioClip Clip;
            public float Weight;

            public Entry(AudioClip clip, float weight)
            {
                Clip = clip;
                Weight = weight;
            }
        }

        private Entry[] entries;
        private int count;
        private float totalWeight;
        private Random rng;

        public int Count => count;

        public AudioList(int capacity = 4)
        {
            if (capacity < 1) capacity = 1;
            entries = new Entry[capacity];
            count = 0;
            totalWeight = 0f;
            rng = new Random();
        }

        private void Grow()
        {
            int newSize = entries.Length << 1;
            Entry[] newArr = new Entry[newSize];
            Array.Copy(entries, newArr, entries.Length);
            entries = newArr;
        }

        public void Add(AudioClip clip, float weight = 1f)
        {
            if (clip == null) return;
            if (weight <= 0f) weight = 0.0001f;

            if (count >= entries.Length)
                Grow();

            entries[count] = new Entry(clip, weight);
            totalWeight += weight;
            count++;
        }

        public void RemoveAt(int index)
        {
            if (index < 0 || index >= count)
                return;

            totalWeight -= entries[index].Weight;

            int last = count - 1;
            entries[index] = entries[last];
            entries[last] = default;

            count--;
        }

        public void Clear()
        {
            Array.Clear(entries, 0, entries.Length);
            count = 0;
            totalWeight = 0f;
        }

        public AudioClip GetRandom()
        {
            if (count == 0)
                return null;

            float r = (float)(rng.NextDouble() * totalWeight);
            float accum = 0f;

            for (int i = 0; i < count; i++)
            {
                accum += entries[i].Weight;
                if (r <= accum)
                    return entries[i].Clip;
            }

            return entries[count - 1].Clip;
        }

        public AudioClip this[int index]
        {
            get
            {
                if (index < 0 || index >= count)
                    return null;

                return entries[index].Clip;
            }
        }
    }
}
