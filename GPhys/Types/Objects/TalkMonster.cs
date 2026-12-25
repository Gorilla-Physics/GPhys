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

namespace GPhys.Types.Objects
{
    internal interface IAllyTalker
    {
        bool CanTradeLines { get; }
        void AnswerAlly(Transform speaker);
    }

    public class TalkMonster : MonoBehaviour
    {
        internal static float RoomVoiceReady { get; set; }

        internal static GNPC FindChatPartner(GNPC speaker)
        {
            foreach (var candidate in Plugin.SpawnedGNPCs_GNPCType)
                if (candidate != null && candidate != speaker && candidate is IAllyTalker talker && talker.CanTradeLines &&
                    (candidate.transform.position - speaker.transform.position).sqrMagnitude < 16f && speaker.CanSee(candidate.transform))
                    return candidate;
            return null;
        }

        internal static void ReserveReply(GNPC speaker, GNPC recipient, float lineDuration)
        {
            float replyDelay = lineDuration + .5f;
            float reservedUntil = Time.time + replyDelay + .3f;
            RoomVoiceReady = reservedUntil;
            recipient.ScheduleTaskPublic(() => {
                if (RoomVoiceReady != reservedUntil || speaker == null || speaker.IsDead ||
                    recipient is not IAllyTalker talker || !talker.CanTradeLines) return;
                RoomVoiceReady = Time.time;
                talker.AnswerAlly(speaker.transform);
            }, replyDelay);
        }

        public Transform jawBone;
        public float maxRotation = 20f;
        public float threshold = 0.01f;
        public float volumeScale = 15f;
        public float openScale = 30f;
        public AudioSource audioSource;
        private AudioSource scriptedVoice;
        internal bool HasScriptedVoice => scriptedVoice;
        private AudioSource ActiveVoice => scriptedVoice ? scriptedVoice : audioSource;

        internal void StartScriptedVoice(AudioSource source)
        {
            if (audioSource) audioSource.Stop();
            scriptedVoice = source;
        }

        internal void StopScriptedVoice(AudioSource source)
        {
            if (ReferenceEquals(scriptedVoice, source)) scriptedVoice = null;
        }

        private readonly float[] samples = new float[1024];
        private Quaternion initialRotation;
        private bool useAnimatedPose;
        private Vector3 openingAxis;
        private Quaternion animatedJawRotation;
        private bool jawOffsetApplied;
        private float animatedOpening;

        public void Init()
        {
            if (jawBone == null)
            {
                Log.Error("[TalkMonster] jawBone is not assigned.");
                enabled = false;
                return;
            }

            if (audioSource == null)
            {
                Log.Error("[TalkMonster] audioSource is not assigned.");
                enabled = false;
                return;
            }

            initialRotation = jawBone.localRotation;
            Log.Info("[TalkMonster] Initial jawBone rotation stored.");
        }

        internal void InitAnimatedJaw(Vector3 localOpeningAxis)
        {
            Init();
            openingAxis = localOpeningAxis.normalized;
            useAnimatedPose = true;
        }

        internal void RestoreAnimatedJaw()
        {
            if (!jawOffsetApplied) return;
            if (jawBone != null) jawBone.localRotation = animatedJawRotation;
            jawOffsetApplied = false;
        }

        internal void ApplyAnimatedJaw()
        {
            var source = ActiveVoice;
            if (!enabled || !useAnimatedPose || !jawBone || !source) return;
            float target = source.isPlaying ? MeasureJawOpening(source) : 0f;
            animatedOpening = Mathf.MoveTowards(animatedOpening, target, 320f * Time.deltaTime);
            if (animatedOpening <= .01f) return;

            animatedJawRotation = jawBone.localRotation;
            jawBone.localRotation = animatedJawRotation * Quaternion.AngleAxis(animatedOpening, openingAxis);
            jawOffsetApplied = true;
        }

        private float GetRMSVolume(float[] data)
        {
            float sum = 0f;
            for (int i = 0; i < data.Length; i++)
                sum += data[i] * data[i];

            return Mathf.Sqrt(sum / data.Length);
        }

        private void Update()
        {
            if (useAnimatedPose) return;
            var source = ActiveVoice;
            if (!jawBone || !source) return;
            float angle = source.isPlaying ? MeasureJawOpening(source) : 0f;
            jawBone.localRotation = initialRotation * Quaternion.Euler(0f, 0f, -angle);
        }

        private float MeasureJawOpening(AudioSource source)
        {
            source.GetOutputData(samples, 0);
            float peak = GetRMSVolume(samples) * volumeScale;
            float openAmount = (peak > threshold) ? Mathf.Clamp01((peak - threshold) * openScale) : 0f;
            return openAmount * maxRotation;
        }
    }
}
