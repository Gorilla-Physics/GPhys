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

using UnityEngine;
using System;

namespace GPhys.Types.Choreo
{
    public static class ChoreoAssets
    {
        static AssetBundle bundle;
        static SceneBank bank;
        public static void Install(AssetBundle assets)
        {
            bundle = assets;
            bank = null;
        }

        public static SceneBank Bank
        {
            get
            {
                if (bank != null || !bundle) return bank;
                var data = bundle.LoadAsset<TextAsset>("SourceScenes");
                if (!data) return null;
                bank = new SceneBank(data.bytes, id => bundle.LoadAsset<AudioClip>(id));
                return bank;
            }
        }

        public static GameObject Male01(Transform parent, bool addDriver = true)
        {
            var prefab = bundle ? bundle.LoadAsset<GameObject>("SourceMale01") : null;
            if (!prefab) return null;
            var actor = UnityEngine.Object.Instantiate(prefab, parent, false);

            var root = new GameObject("male_01");
            root.transform.SetParent(parent, false);
            actor.transform.SetParent(root.transform, false);
            actor.transform.localRotation = Quaternion.Euler(0, -90, 0);
            if (!addDriver) return root;
            var lip = root.AddComponent<FlexLipSync>();
            lip.audioSource = root.AddComponent<AudioSource>();
            lip.audioSource.spatialBlend = 1;
            lip.audioSource.maxDistance = 22;
            return root;
        }

        public static ChoreoPlayer Play(GameObject actor, string scene, Transform viewer)
        {
            var asset = Bank?.SubScene(scene);
            if (!asset || !actor) return null;
            var lip = actor.GetComponent<FlexLipSync>() ?? actor.AddComponent<FlexLipSync>();
            if (!lip.audioSource) lip.audioSource = actor.AddComponent<AudioSource>();
            lip.gazeTarget = viewer;
            var bindings = actor.GetComponent<SceneBindingsHost>() ?? actor.AddComponent<SceneBindingsHost>();
            bindings.targets[0] = bindings.self = new ActorBinding { target = actor.transform, lip = lip };
            bindings.player = new ActorBinding { target = viewer };
            var player = actor.GetComponent<ChoreoPlayer>() ?? actor.AddComponent<ChoreoPlayer>();
            player.Actors = bindings;
            player.Sounds = Bank;
            player.Library = Bank;
            player.Play(asset);
            return player;
        }
    }
}
