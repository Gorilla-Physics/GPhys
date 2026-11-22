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

using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Types.Achievements;
using GPhys.Types.Objects;
using Photon.Voice;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace GPhys.Types
{
    public class ExplosionLibrary : Singleton<ExplosionLibrary>
    {
        [Serializable]
        public class ExplosionData
        {
            public string Name;
            public GameObject ParticlePrefab;
            public AudioClip[] BoomSFX;
            public float ExplosionForce = 19000f;
            public float ExplosionRadius = 12f;
            public float ExplosionDelay = 3f;
            public float EffectScale = 1f;
            public float AudioDistanceMultiplier = 1f;
            public float AudioVolume = 1f;
            public bool IsLethal = true;
            public float DamageAmount = 90f;
            public bool DamagePlayer = true;
            public bool doWeDamageAtAllOrAreWeVisible = true;
            public List<Collider> IgnoreColliders = new List<Collider>();
            public Action OnExplode;
            public AudioRolloffMode RolloffMode = AudioRolloffMode.Logarithmic;
            public bool earRing = true;

            public void Modify(Action<ExplosionData> modifier)
            {
                modifier?.Invoke(this);
            }
        }

        private Dictionary<string, ExplosionData> explosionTypes = new Dictionary<string, ExplosionData>();

        public ExplosionData GetExplosionData(string name)
        {
            explosionTypes.TryGetValue(name, out var data);
            return data;
        }

        public void RegisterExplosionType(string name, ExplosionData data)
        {
            if (!explosionTypes.ContainsKey(name))
                explosionTypes.Add(name, data);
            else
                explosionTypes[name] = data;
        }

        public IEnumerable<string> GetExplosionNames()
        {
            return explosionTypes.Keys;
        }

        public void Explode(string explosionName, Vector3 position)
        {
            var data = GetExplosionData(explosionName);
            if (data == null)
            {
                Debug.LogError($"ExplosionLibrary: Explosion type '{explosionName}' not found.");
                return;
            }
            ExplodeInternal(data, position);
        }

        public void Explode(string explosionName, Transform transform)
        {
            Explode(explosionName, transform.position);
        }

        public void Explode(ExplosionData data, Vector3 position)
        {
            if (data == null)
            {
                Debug.LogError("ExplosionLibrary: ExplosionData is null.");
                return;
            }
            ExplodeInternal(data, position);
        }
        public void Explode(ExplosionData data, Transform transform)
        {
            Explode(data, transform.position);
        }

        public bool CanExplosionAffectTarget(Vector3 position, Vector3 target, Transform[] targets)
        {
            // traceline
            Vector3 direction = target - position;
            if(!TraceLine(position, target, out RaycastHit hit, LayerMask.GetMask("Gorilla Object", "Default", "NoMirror")))
            {
                // we chill brah
                return true;
            }
            // we hit something, check if it's the player or not
            if (hit.transform.root == GorillaTagger.Instance.transform.root)
            {
                // we hit the player, we good
                return true;
            }
            for (int i = 0; i < targets.Length; i++)
            {
                if (hit.transform == targets[i])
                {
                    // we hit one of the targets, we good
                    return true;
                }
                if(hit.transform.root == targets[i].root)
                {
                    // we hit the root of one of the targets, we good
                    return true;
                }
            }
            return false;
        }

        private void ExplodeInternal(ExplosionData data, Vector3 pos)
        {
            // explosion decal down
            if(Physics.Raycast(pos, Vector3.down, out RaycastHit casthitt, int.MaxValue))
            {
                DecalSystem.Project(casthitt, "scorch" + RandomInt(1, 3), (data.ExplosionRadius / 12) * 3f);
            }

            var chain = new List<ExplosiveObject>();
            if (data.doWeDamageAtAllOrAreWeVisible)
            {
                Collider[] hits = Physics.OverlapSphere(pos, data.ExplosionRadius * 0.6f);
                var damagedTentacles = new HashSet<Tentacle>();

                for(int i = 0; i < hits.Length; i++)
                {
                    Collider hit = hits[i];
                    var tentacle = hit.GetComponentInParent<Tentacle>();
                    if (tentacle != null)
                    {
                        if ((data.IgnoreColliders == null || !data.IgnoreColliders.Contains(hit)) &&
                            !damagedTentacles.Contains(tentacle) &&
                            CanExplosionAffectTarget(pos, hit.ClosestPoint(pos), new[] { hit.transform }))
                        {
                            damagedTentacles.Add(tentacle);
                            tentacle.TakeDamage(data.IsLethal ? 120f : data.DamageAmount, GTHealth.DamageType.Blast, "Explosion");
                        }
                        continue;
                    }

                    // if we can see
                    if (CanExplosionAffectTarget(pos, hit.transform.position, new Transform[] { hit.transform }))
                    {
                        if (data.IsLethal)
                        {
                            if (hit.TryGetComponent(out GNPC npc))
                            {
                                if (npc.maxHealth > 120 || npc.IsCombine || npc.isMachineryOrPowerful)
                                {
                                    if (npc.GetType() == typeof(ClassicApache))
                                        continue;
                                    npc.TakeDamage(120, GTHealth.DamageType.Blast, "Exploded");
                                }
                                else
                                {
                                    if (npc.GetType() == typeof(ClassicScientist))
                                        AchievementsManager.Instance.AddProgress("ach_troublemaker", 1);
                                    npc.Gib();
                                }
                            }
                        }
                        else
                        { 
                            if (hit.TryGetComponent(out GNPC npc))
                            {
                                npc.TakeDamage(data.DamageAmount,GTHealth.DamageType.Blast, "Explosion");
                            }
                        }

                        if (hit.TryGetComponent(out ExplosiveObject eo) && !eo.hasExploded)
                            chain.Add(eo);
                    }
                }
                // another foreach
                for (int i = 0; i < hits.Length; i++)
                {
                    Collider hit = hits[i];
                    Rigidbody otherRb = hit.attachedRigidbody;
                    if (otherRb != null && (data.IgnoreColliders == null || !data.IgnoreColliders.Contains(hit)))
                    {
                        if (otherRb.transform.root == GorillaTagger.Instance.transform.root)
                            continue;

                        if (otherRb.transform.root.GetComponent<GNPC>() == null && otherRb.GetComponent<GNPC>() == null)
                            otherRb.AddExplosionForce(data.ExplosionForce, pos, data.ExplosionRadius);
                    }
                }
                // one more for ragdolls
                this.DelayedActionFrames(3, () =>
                {
                    hits = Physics.OverlapSphere(pos, data.ExplosionRadius * 0.6f);
                    for (int i = 0; i < hits.Length; i++)
                    {
                        Collider hit = hits[i];
                        Rigidbody otherRb = hit.attachedRigidbody;
                        if (otherRb != null && (data.IgnoreColliders == null || !data.IgnoreColliders.Contains(hit)))
                        {
                            if (otherRb.transform.root == GorillaTagger.Instance.transform.root)
                                continue;
                            if(otherRb.transform.root.GetComponent<Ragdoll>() != null)
                            {
                                otherRb.AddExplosionForce(data.ExplosionForce * 0.7f, pos, data.ExplosionRadius);
                            }
                        }
                    }
                });
            }
            
            foreach (var eo in chain)
            {
                if (!eo.catchOnFire)
                {
                    eo.TryExplode();
                }
                else
                {
                    eo.CatchOnFire();
                }
            }

            if(GTPlayer.Instance.headCollider.transform.position.isCloseTo(pos, data.ExplosionRadius) && CanExplosionAffectTarget(pos, GTPlayer.Instance.headCollider.transform.position, new Transform[] { GTPlayer.Instance.headCollider.transform }))
            {
                float distance = Vector3.Distance(GTPlayer.Instance.headCollider.transform.position, pos);
                float damageMultiplier = 1f - (distance / data.ExplosionRadius);
                if (damageMultiplier > 0f)
                {
                    float finalDamage = data.DamageAmount * damageMultiplier;
                    GTHealth.Instance.Damage(finalDamage, GTHealth.DamageType.Blast, "Explosion");
                }
            }

            if (data.doWeDamageAtAllOrAreWeVisible && CanExplosionAffectTarget(pos, GTPlayer.Instance.headCollider.transform.position, new Transform[] { GTPlayer.Instance.headCollider.transform }))
            {
                if (Vector3.Distance(GTPlayer.Instance.transform.position, pos) < data.ExplosionRadius)
                {
                    if (ModdingLockedMeasures.isInModdedLobby)
                        GorillaTagger.Instance.rigidbody.AddExplosionForce(data.ExplosionForce * 15, pos, data.ExplosionRadius);

                    EZBHaptic.GPhysHaptics.PlayEnvironmentalHaptic("explosion_shockwave");
                }
            }

            if (data.BoomSFX == null)
            {
                Debug.LogError("ExplosionLibrary: BoomSFX is not assigned.");
            }
            else
            {
                //data.BoomSFX.PlayClipsAtPoint(pos, 1f);
                // make a new audio source, play the clip, and destroy it after the clip is done
                // make sure the EffectScale is taken into account for the max distance of the sound
                AudioClip clip = data.BoomSFX[UnityEngine.Random.Range(0, data.BoomSFX.Length)];
                var audioSource = new GameObject("ExplosionAudio").AddComponent<AudioSource>();
                audioSource.outputAudioMixerGroup = Plugin.Instance.mainMixer.FindMatchingGroups("Sounds")[0];
                GlobalEffects.AudioEffects.Instance.HandleNewAudioSourcePlayOneShot(audioSource, clip, 1f);
                audioSource.transform.position = pos;
                audioSource.clip = clip;
                audioSource.spatialBlend = 1f;
                audioSource.maxDistance = 50f * data.AudioDistanceMultiplier;
                audioSource.volume = data.AudioVolume;
                audioSource.rolloffMode = data.RolloffMode;
                audioSource.Play();
                GameObject.Destroy(audioSource.gameObject, audioSource.clip.length + 0.1f);
            }

            if (data.ParticlePrefab == null)
            {
                Debug.LogError("ExplosionLibrary: ParticlePrefab is not assigned.");
            }
            else
            {
                var effect = GameObject.Instantiate(data.ParticlePrefab, pos, Quaternion.identity);
                effect.transform.localScale *= data.EffectScale;
                var ps = effect.GetComponent<ParticleSystem>();
                if (ps != null)
                    ps.Play();
            }

            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Explosion, pos, 13f, 900f, true);
            VRGUI.Instance.ShowCaptionsText("Explosion", Color.white, data.BoomSFX != null ? data.BoomSFX[0].length + 0.02f : 1f);
            if (data.doWeDamageAtAllOrAreWeVisible)
            {
                if (Vector3.Distance(GTPlayer.Instance.transform.position, pos) < data.ExplosionRadius && CanExplosionAffectTarget(pos, GTPlayer.Instance.headCollider.transform.position, new Transform[] { GTPlayer.Instance.headCollider.transform }))
                {
                    VibrationManager.ExplosionVibration(pos, data.ExplosionForce);
                    if (data.earRing && GTHealth.godMode.GetInt() == 0)
                    {
                        GlobalEffects.AudioEffects.Instance.PlayEffect(GlobalEffects.AudioEffects.EffectType.EarRing);
                    }
                }
            }

            data.OnExplode?.Invoke();
        }
    }
}
