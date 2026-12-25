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
using GPhys.Types.Blobulator;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys
{
    public partial class Plugin
    {
        private GameObject gelSprayerTemplate;

        public GameObject GelSprayerTemplate
        {
            get
            {
                if (gelSprayerTemplate == null) gelSprayerTemplate = LoadAsset<GameObject>("Template");
                return gelSprayerTemplate;
            }
        }

        public GameObject SpawnGelSprayer(Vector3 position, Quaternion rotation, PaintPowerType gelType = PaintPowerType.Bounce)
        {
            if (GelSprayerTemplate == null)
            {
                Log.Error("Template prefab is null. Cannot spawn a gel sprayer.");
                return null;
            }
            GameObject sprayer = Instantiate(GelSprayerTemplate, position, rotation);
            if (sprayer == null)
            {
                Log.Error("Failed to instantiate the gel sprayer.");
                return null;
            }
            sprayer.AddComponent<GelSprayer>().GelType = gelType;
            createdObjects.Add(sprayer);
            return sprayer;
        }

        public GameObject SpawnGelEraser(Vector3 position, Quaternion rotation, float eraseRadius = 1.5f)
        {
            if (GelSprayerTemplate == null)
            {
                Log.Error("Template prefab is null. Cannot spawn a gel eraser.");
                return null;
            }
            GameObject eraser = Instantiate(GelSprayerTemplate, position, rotation);
            if (eraser == null)
            {
                Log.Error("Failed to instantiate the gel eraser.");
                return null;
            }
            eraser.AddComponent<GelEraser>().EraseRadius = eraseRadius;
            createdObjects.Add(eraser);
            return eraser;
        }

        private GameObject ep3BlobTemplate;

        public GameObject Ep3BlobTemplate
        {
            get
            {
                if (ep3BlobTemplate == null)
                {
                    ep3BlobTemplate = new GameObject("Ep3Blob_P");
                    ep3BlobTemplate.SetActive(false);
                    DontDestroyOnLoad(ep3BlobTemplate);
                }
                return ep3BlobTemplate;
            }
        }

        public GNPC SpawnEp3Blob(Vector3 position, Quaternion rotation, int particles = Ep3Blob.DefaultParticles)
        {
            Vector3 ground = Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 6f,
                LayerMask.GetMask("Gorilla Object", "Default", "NoMirror"), QueryTriggerInteraction.Ignore) ? hit.point : position;
            Ep3Blob blob = Ep3Blob.Create(ground, particles);
            createdObjects.Add(blob.gameObject);
            return blob;
        }

    }
}