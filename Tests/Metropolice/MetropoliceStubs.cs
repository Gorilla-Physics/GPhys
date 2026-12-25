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

using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types
{
    public static class ModdingLockedMeasures
    {
        public static bool isInModdedLobby => false;
    }

    public class SentencesSystem : MonoBehaviour
    {
        public static SentencesSystem Instance { get; private set; }
        public bool PlayRandomSentence(string group, AudioSource source, int maxVariants = 24) => false;
    }
}

namespace GPhys.Types.Objects
{
    public class GravGun : MonoBehaviour
    {
        public void ForceRelease() { }
    }

    public class Zombie : GNPC { }
    public class Vortigaunt : GNPC { }
    public class BarneyCalhoun : GNPC { }
    public class AlyxVance : GNPC { }
    public class Antlion : GNPC { }
    public class AntlionGuard : GNPC { }
    public class Barnacle : GNPC { }
    public class Gonarch : GNPC { }
}

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class ManHack : GNPC
    {
        public Transform currentTarget;
        public bool m_bDoSwarmBehavior, m_bHeld;
        public Rigidbody rb;
        public override string NpcClass => "Combine";
        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            visual.name = "Manhack visual";
            visual.transform.SetParent(transform, false);
            visual.transform.localPosition = new Vector3(0, .55f, 0);
            visual.transform.localScale = new Vector3(.28f, .28f, .28f);
            var col = visual.GetComponent<Collider>();
            if (col) Destroy(col);
            var shader = Shader.Find("Sprites/Default");
            if (shader)
            {
                var mat = new Material(shader);
                mat.color = new Color(.35f, .7f, .95f, 1f);
                visual.GetComponent<Renderer>().sharedMaterial = mat;
            }
        }
    }

    public class ClassicAntlion : GNPC { }
    public class ClassicAntlionGuard : GNPC { }
}
