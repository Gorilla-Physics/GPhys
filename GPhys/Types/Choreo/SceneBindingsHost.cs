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
using UnityEngine;

namespace GPhys.Types.Choreo
{
    public sealed class SceneBindingsHost : MonoBehaviour, IChoreoActorResolver, ISceneSoundResolver, ISceneLibrary
    {
        [Serializable]
        public struct Sound
        {
            public string name;
            public AudioClip clip;
            public SentenceAsset sentence;
        }
        [Serializable]
        public struct ExpressionSetting
        {
            public string file, name;
            public ControllerValue[] values;
        }
        [Serializable] public struct SubSceneBinding { public string name; public ChoreoSceneAsset asset; }

        public ActorBinding self, player;
        public ActorBinding[] targets = new ActorBinding[8], actors = Array.Empty<ActorBinding>();
        public Sound[] sounds = Array.Empty<Sound>();
        public ExpressionSetting[] expressions = Array.Empty<ExpressionSetting>();
        public SubSceneBinding[] scenes = Array.Empty<SubSceneBinding>();

        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        public ActorBinding Resolve(string name, ActorBinding current)
        {
            if (Same(name, "!self")) return current ?? self;
            if (Same(name, "!player") || Same(name, "player")) return player;
            if (name.Length == 8 && name.StartsWith("!target", StringComparison.OrdinalIgnoreCase))
            {
                int slot = name[7] - '1';
                if (slot >= 0 && slot < targets.Length) return targets[slot];
            }
            foreach (var a in actors) if (a != null && Same(a.name, name)) return a;
            return null;
        }
        public bool Resolve(string name, out AudioClip clip, out SentenceData data)
        {
            foreach (var sound in sounds)
                if (Same(sound.name, name))
                {
                    clip = sound.clip;
                    data = sound.sentence ? sound.sentence.Data : null;
                    return clip;
                }
            clip = null; data = null; return false;
        }
        public ControllerValue[] Expression(string file, string name)
        {
            foreach (var e in expressions) if (Same(e.file, file) && Same(e.name, name)) return e.values;
            return null;
        }
        public ChoreoSceneAsset SubScene(string name)
        {
            foreach (var s in scenes) if (Same(s.name, name)) return s.asset;
            return null;
        }
    }

    public interface ISceneSoundResolver
    {
        bool Resolve(string soundName, out AudioClip clip, out SentenceData sentence);
    }
    public interface IChoreoActorResolver
    {
        ActorBinding Resolve(string name, ActorBinding self);
    }
    public interface IChoreoAnimationDriver
    {
        void Begin(ChoreoEvent source);
        void Sample(ChoreoEvent source, float cycle, float weight);
        void End(ChoreoEvent source);
    }
    public interface ISceneLibrary
    {
        ChoreoSceneAsset SubScene(string name);
        ControllerValue[] Expression(string file, string setting);
    }
    [Serializable]
    public struct ControllerValue
    {
        public string name;
        public float value, influence;
    }
    [Serializable]
    public sealed class ActorBinding
    {
        public string name;
        public Transform target;
        public Vector3 sourcePosition;
        public FlexLipSync lip;
        public MonoBehaviour animationDriver, boneDriver;
        [NonSerialized] public IFlexBoneDriver bones;
        [NonSerialized] public IChoreoAnimationDriver animation;
        public Vector3 Position => target ? target.position : SourceSpace.Point(sourcePosition);

        public void Bind()
        {
            if (animationDriver) animation = animationDriver as IChoreoAnimationDriver;
            if (boneDriver) bones = boneDriver as IFlexBoneDriver;
            if (lip)
            {
                if (bones == null) bones = lip.Bones;
                else lip.Bones = bones;
            }
        }
    }
    public static class SourceSpace
    {
        public const float Scale = .019f;
        public static Vector3 Point(Vector3 p) => new Vector3(-p.y, p.z, p.x) * Scale;
    }
}
