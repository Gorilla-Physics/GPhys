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
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys
{
    public partial class Plugin
    {
        public GameObject SpawnPortalGun(Transform parent = null)
        {
            if (!PortalGunPrefab) { Log.Error("no portal gun in the bundle, it needs a newer one."); return null; }
            GameObject obj = Instantiate(PortalGunPrefab);
            var comp = obj.AddComponent<PortalGun>();
            comp.audioSource = obj.AddEmitter();
            comp.audioSource.playOnAwake = false;
            comp.devHoldable = obj.AddComponent<GPhysHoldable>();
            comp.Prepare();
            comp.devHoldable.Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() { point = obj.transform.FindBone("HoldPoint") }
            }, parent);
            Log.Info("Spawned Portal Gun");
            return obj;
        }

        // everything that turns the prefab into a portal, minus deciding who it goes to.
        private MirrorReflection OpenPortal(GameObject portal, out MirrorReflection rightEye)
        {
            MirrorReflection leftEye = portal.AddComponent<MirrorReflection>();
            rightEye = portal.AddComponent<MirrorReflection>();
            leftEye.reflectionType = MirrorReflection.ReflectionType.leftEye;
            rightEye.reflectionType = MirrorReflection.ReflectionType.rightEye;
            leftEye.otherEye = rightEye;
            rightEye.otherEye = leftEye;
            leftEye.LocalRig = rightEye.LocalRig = () => GorillaTagger.Instance && GorillaTagger.Instance.offlineVRRig
                ? GorillaTagger.Instance.offlineVRRig.gameObject : null;
            if (ErrorMaterial) leftEye.NullTexture = rightEye.NullTexture = ErrorMaterial.mainTexture as Texture2D;
            leftEye.tuffrender = portal.transform.FindBone("View").gameObject.GetComponent<MeshRenderer>();
            rightEye.tuffrender = portal.transform.FindBone("View").gameObject.GetComponent<MeshRenderer>();

            // "View" needs to know about Portal
            Portal sex = portal.transform.FindBone("View").AddComponent<Portal>();
            sex.IsPlaced = true;
            sex.mirrorReflection = leftEye;
            leftEye.Init();
            rightEye.Init();
            return leftEye;
        }

        internal GameObject SpawnGunPortal(bool orange)
        {
            var prefab = Prefabs.Get(orange ? "PortalGunOrange_P" : "PortalGunBlue_P");
            if (!prefab) { Log.Error("no portals for the portal gun, the gphys bundle is older than the dll."); return null; }
            var portal = Instantiate(prefab);
            OpenPortal(portal, out var rightEye).fromGun = true;
            rightEye.fromGun = true;
            return portal;
        }
    }
}
