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
using UnityEngine;

namespace GPhys.Types
{
    public class ScentManager
    {
        public enum Scents
        {
            None = 0,
            Meat, Garbage, HumanBlood, AlienBlood, Sweat, DeadBody, Fear,
            SmellFood, SmellCover, SmellEnemy, SmellDanger, SmellSnark, SmellCombine,
            Baby, Toxic, Acid, BloodHuman, BloodAlien, Thumper, DogPheromone,
            Rollermine, Antlion, Zombie, Headcrab, Barnacle, Xen, Gunfire, Explosion, Gib, Spore
        }

        public enum ScentType
        {
            Position,
            Area
        }

        public static List<Scent> cachedScents = new List<Scent>();

        public static void GetScentFromPosition(Vector3 position, float checkRadius, out Scent scent)
        {
            scent = null;

            if (cachedScents == null || cachedScents.Count == 0)
                return;

            float maxStrength = float.MinValue;
            float checkRadiusSqr = checkRadius * checkRadius;

            for (int i = 0; i < cachedScents.Count; i++)
            {
                Scent s = cachedScents[i];
                if (s == null)
                {
                    cachedScents.RemoveAt(i--);
                    continue;
                }

                float sqrDistance;

                if (s is ScentArea area)
                {
                    Vector3 min = area.transform.position - area.Size * 0.5f;
                    Vector3 max = area.transform.position + area.Size * 0.5f;
                    Vector3 closestPoint = Vector3.Max(min, Vector3.Min(position, max));
                    sqrDistance = (closestPoint - position).sqrMagnitude;
                }
                else
                {
                    sqrDistance = (s.transform.position - position).sqrMagnitude;
                }

                if (sqrDistance <= checkRadiusSqr && s.Strength > maxStrength)
                {
                    maxStrength = s.Strength;
                    scent = s;
                }
            }
        }

        public static Scent CreateScent(ScentType type, Scents scent, Vector3 position, float strength, float duration, bool destroyOnExpire, Transform parent = null)
        {
            if (strength <= 0 || duration <= 0)
                throw new ArgumentException("Strength and Duration must be greater than zero.");

            GameObject obj = new GameObject($"Scent_{scent}_{position.x}_{position.y}_{position.z}");

            Scent scentObject = type switch
            {
                ScentType.Position => obj.AddComponent<ScentPosition>(),
                ScentType.Area => obj.AddComponent<ScentArea>(),
                _ => throw new ArgumentException("Invalid ScentType specified.")
            };

            if (parent != null)
                obj.transform.SetParent(parent);

            if (obj.transform.parent == null)
                obj.transform.position = position;

            scentObject.Init(scent, strength, duration, destroyOnExpire);
            cachedScents.Add(scentObject);

            return scentObject;
        }

        public abstract class Scent : MonoBehaviour
        {
            public Scents ScentKind { get; private set; }
            public float Strength { get; private set; }
            public float Duration { get; private set; }
            public bool DestroyOnExpire { get; private set; }

            public void Init(Scents scentKind, float strength, float duration, bool destroyOnExpire)
            {
                ScentKind = scentKind;
                Strength = strength;
                Duration = duration;
                DestroyOnExpire = destroyOnExpire;

                if (DestroyOnExpire)
                    Destroy(gameObject, duration);
            }

            protected virtual void Update()
            {
                Duration -= Time.deltaTime;
                if (Duration <= 0)
                {
                    ScentKind = Scents.None;
                    cachedScents.Remove(this);
                    if (!DestroyOnExpire)
                        Destroy(gameObject);
                }
            }
        }

        public class ScentPosition : Scent
        {
            public void SetPosition(Vector3 position)
            {
                transform.position = position;
            }
        }

        public class ScentArea : Scent
        {
            public Vector3 Size { get; private set; }

            public void SetSize(Vector3 size)
            {
                Size = size;
                transform.localScale = size;
            }
        }
    }
}
