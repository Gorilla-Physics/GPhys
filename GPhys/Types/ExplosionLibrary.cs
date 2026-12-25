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
using GPhys.PhysNetwork;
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
        public enum HL2Visual
        {
            Auto,
            None,
            Explosion,
            AR2Explosion,
            CombineBall,
            MegaBomb,
        }

        [Serializable]
        public class ExplosionData
        {
            public string Name;
            public GameObject ParticlePrefab;
            // one of valve's, by name. the prefab covers for it while the bundle hasn't got the pack.
            public string SourceEffect;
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
            public bool Scorch = true;
            public HL2Visual HL2Effect = HL2Visual.Auto;

            public void Modify(Action<ExplosionData> modifier)
            {
                modifier?.Invoke(this);
            }

            internal ExplosionData WithDamage(float damage)
            {
                var copy = (ExplosionData)MemberwiseClone();
                copy.DamageAmount = damage;
                return copy;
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
                Log.Error($"ExplosionLibrary: Explosion type '{explosionName}' not found.");
                return;
            }
            ExplodeInternal(data, position);
        }

        public void Explode(string explosionName, Transform transform)
        {
            Explode(explosionName, transform.position);
        }

        public void ExplodeVisualOnly(string explosionName, Vector3 position)
        {
            var data = GetExplosionData(explosionName);
            if (data == null)
            {
                Log.Error($"ExplosionLibrary: Explosion type '{explosionName}' not found.");
                return;
            }
            ExplodeInternal(data, position, null, false);
        }

        public void Explode(ExplosionData data, Vector3 position) => Explode(data, position, null);

        internal void Explode(ExplosionData data, Vector3 position, GNPC shooter, bool authoritative = true)
        {
            if (data == null)
            {
                Log.Error("ExplosionLibrary: ExplosionData is null.");
                return;
            }
            ExplodeInternal(data, position, shooter, authoritative);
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

        private void BlastGhosts(ExplosionData data, Vector3 origin)
        {
            float tearRadius = data.ExplosionRadius * .45f;
            foreach (var ghost in Networking.GhostPlayers.All)
            {
                var rig = ghost.Rig;
                if (!ghost.CanTakeDamage || !rig.headMesh) continue;
                var targets = new[] { rig.transform };
                bool Exposed(Vector3 point) => CanExplosionAffectTarget(origin, point, targets);
                var hitPoint = rig.headMesh.transform.position;
                var existingBody = Gore.GorillaGibber.Get(rig, false);
                bool headExposed = (hitPoint - origin).sqrMagnitude < data.ExplosionRadius * data.ExplosionRadius && Exposed(hitPoint);
                if (!headExposed && (data.DamageAmount < 40f || !existingBody ||
                    !existingBody.TryExposedBlastLimb(origin, tearRadius, Exposed, out hitPoint))) continue;

                float falloff = 1f - Vector3.Distance(hitPoint, origin) / data.ExplosionRadius;
                Networking.GhostPlayers.Damage(ghost, data.DamageAmount * falloff, "Explosion", lethal =>
                {
                    if (!lethal && data.DamageAmount < 40f) return;
                    var body = existingBody ? existingBody : Gore.GorillaGibber.Get(rig, true);
                    if (body) body.Blast(origin, tearRadius, lethal, Exposed);
                });
            }
        }

        // the sniper only minds a bang in his own window, and TakeDamage doesn't say where it came from.
        internal static (Vector3 at, int frame) LastBlast { get; private set; } = (default, -1);

        // MASK_SOLID_BRUSHONLY, more or less. props, npcs, players and whatever just blew up don't count as ground.
        private static bool IsWorld(Collider collider)
        {
            if (collider.attachedRigidbody || collider.GetComponentInParent<GNPC>() || collider.GetComponentInParent<VRRig>() ||
                collider.GetComponentInParent<ExplosiveObject>()) return false;
            var tagger = GorillaTagger.Instance;
            return !tagger || collider.transform.root != tagger.transform.root;
        }

        private static bool TraceGround(Vector3 start, float distance, List<Collider> ignore, out RaycastHit ground)
        {
            ground = default;
            bool found = false;
            foreach (var hit in Physics.RaycastAll(start, Vector3.down, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (found && hit.distance >= ground.distance || ignore?.Contains(hit.collider) == true || !IsWorld(hit.collider)) continue;
                ground = hit;
                found = true;
            }
            return found;
        }

        private void ExplodeInternal(ExplosionData data, Vector3 pos, GNPC shooter = null, bool authoritative = true)
        {
            LastBlast = (pos, Time.frameCount);
            // explode.cpp CEnvExplosion::InputExplode: from 8 units up, 40 down. too high off the floor means no scorch.
            // the size is just scorch1.vtf, 128 units whatever the blast radius.
            const float HU = HL2FXLibrary.HU;
            if (data.Scorch && TraceGround(pos + Vector3.up * (8f * HU), 40f * HU, data.IgnoreColliders, out var scorched))
                DecalSystem.ProjectScorch(scorched, 128f * HU, IsWorld);

            var chain = new List<ExplosiveObject>();
            if (data.doWeDamageAtAllOrAreWeVisible)
            {
                Maps.Source.SourceEntityIO.WeaponBlast(pos, data.ExplosionRadius * .6f,
                    data.IsLethal ? Mathf.Max(150f, data.DamageAmount) : data.DamageAmount, shooter ? shooter.transform : null);
                Collider[] hits = Physics.OverlapSphere(pos, data.ExplosionRadius * 0.6f);
                if (authoritative)
                {
                    var damagedNpcs = new HashSet<GNPC>();
                    var chainedExplosives = new HashSet<ExplosiveObject>();
                    foreach (var hit in hits)
                    {
                        if (data.IgnoreColliders?.Contains(hit) == true ||
                            !CanExplosionAffectTarget(pos, hit.ClosestPoint(pos), new[] { hit.transform })) continue;

                        var npc = hit.GetComponentInParent<GNPC>();
                        if (npc && damagedNpcs.Add(npc) && !GNPC.AreFriendlyAllies(shooter, npc))
                        {
                            if (!data.IsLethal)
                                npc.TakeDamage(data.DamageAmount, GTHealth.DamageType.Blast, "Explosion");
                            else if (npc is Tentacle || npc.maxHealth > 120 || npc.IsCombine || npc.isMachineryOrPowerful)
                            {
                                if (npc is not ClassicApache) npc.TakeDamage(120f, GTHealth.DamageType.Blast, "Exploded");
                            }
                            else if (!PhysNetworking.RouteDamageToPossession(npc, 120f, GTHealth.DamageType.Blast, "Explosion", "gib"))
                            {
                                if (npc is ClassicScientist) AchievementsManager.Instance.AddProgress("ach_troublemaker", 1);
                                npc.Gib();
                            }
                        }

                        var explosive = hit.GetComponentInParent<ExplosiveObject>();
                        if (explosive && !explosive.hasExploded && chainedExplosives.Add(explosive)) chain.Add(explosive);
                    }
                }
                var affectedBodies = new HashSet<Rigidbody>();
                void BlastBodies(Collider[] nearby, bool ragdollsOnly)
                {
                    var playerRoot = GorillaTagger.Instance?.transform.root;
                    foreach (var hit in nearby)
                    {
                        var body = hit.attachedRigidbody;
                        if (!body || body.isKinematic || body.transform.root == playerRoot ||
                            data.IgnoreColliders?.Contains(hit) == true || body.GetComponentInParent<GNPC>()) continue;
                        var owner = body.GetComponentInParent<NetworkedObject>();
                        var gib = body.GetComponentInParent<Gore.GibPiece>();
                        if ((owner && !owner.isMine) || (gib && !gib.NetLocal) ||
                            (ragdollsOnly && !body.GetComponentInParent<Ragdoll>()) || !affectedBodies.Add(body)) continue;
                        body.AddExplosionForce(data.ExplosionForce * (ragdollsOnly ? .7f : 1f), pos, data.ExplosionRadius);
                    }
                }

                BlastBodies(hits, false);
                this.DelayedActionFrames(3, () => BlastBodies(Physics.OverlapSphere(pos, data.ExplosionRadius * .6f), true));
            }
            
            foreach (var eo in chain)
            {
                if (eo.ownerNpc == null) eo.ownerNpc = shooter;
                if (!eo.catchOnFire)
                {
                    eo.TryExplode();
                }
                else
                {
                    eo.CatchOnFire();
                }
            }

            if (authoritative && data.doWeDamageAtAllOrAreWeVisible && data.DamagePlayer && shooter && shooter.isBeingMindControlled)
            {
                foreach (var head in GPhys.Types.Objects.RetroPlayerTargets.RemoteHeads())
                {
                    if (head.GetComponentInParent<VRRig>()?.Creator is Networking.GhostNetPlayer) continue;
                    float distance = Vector3.Distance(pos, head.position);
                    if (distance >= data.ExplosionRadius ||
                        !CanExplosionAffectTarget(pos, head.position, new[] { head })) continue;
                    float damage = data.DamageAmount * (1f - distance / data.ExplosionRadius);
                    GPhys.Types.Objects.RetroPlayerTargets.DamageRemote(head, damage, shooter.name, shooter, GTHealth.DamageType.Blast);
                }
            }

            if (data.doWeDamageAtAllOrAreWeVisible && data.DamageAmount >= 40f && data.ExplosionRadius > 0f)
                Gore.GorillaGibber.BlastPieces(pos, data.ExplosionRadius * .45f,
                    (piece, point) => CanExplosionAffectTarget(pos, point, new[] { piece.transform }));

            if (authoritative && data.doWeDamageAtAllOrAreWeVisible && data.DamagePlayer && data.DamageAmount > 0f && data.ExplosionRadius > 0f)
                BlastGhosts(data, pos);

            var blastHead = Gore.GorillaGibber.LocalBlastHead ?? GTPlayer.Instance?.headCollider?.transform;
            if (data.doWeDamageAtAllOrAreWeVisible && data.DamagePlayer && blastHead && GTHealth.Instance && data.ExplosionRadius > 0f)
            {
                var targets = new[] { blastHead };
                float tearRadius = data.ExplosionRadius * .45f;
                bool Exposed(Vector3 point) => CanExplosionAffectTarget(pos, point, targets);
                var hitPoint = blastHead.position;
                if (data.DamageAmount > 0f &&
                    ((hitPoint - pos).sqrMagnitude < data.ExplosionRadius * data.ExplosionRadius && Exposed(hitPoint) ||
                    data.DamageAmount >= 40f && Gore.GorillaGibber.TryExposedLocalBlastLimb(pos, tearRadius, Exposed, out hitPoint)))
                {
                    float falloff = 1f - Vector3.Distance(hitPoint, pos) / data.ExplosionRadius;
                    GTHealth.Instance.Damage(data.DamageAmount * falloff, GTHealth.DamageType.Blast, "Explosion", lethal =>
                    {
                        if (!lethal && data.DamageAmount < 40f) return;
                        Gore.GorillaGibber.BlastLocal(pos, tearRadius, lethal, Exposed);
                    });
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
                Log.Error("ExplosionLibrary: BoomSFX is not assigned.");
            }
            else
            {
                //data.BoomSFX.PlayClipsAtPoint(pos, 1f);
                // make a new audio source, play the clip, and destroy it after the clip is done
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

            var hl2 = data.HL2Effect;
            if (hl2 == HL2Visual.Auto)
                hl2 = data.ParticlePrefab != null && data.ParticlePrefab.name == "ExplosionEffect" ? HL2Visual.Explosion : HL2Visual.None;
            if (hl2 != HL2Visual.None && !HL2FXLibrary.Ready)
                hl2 = HL2Visual.None;
            if (data.SourceEffect != null && SourceEffects.Play(data.SourceEffect, pos, Quaternion.identity) != null)
            {
            }
            else if (hl2 == HL2Visual.Explosion && WaterEffects.Inside(pos, out float waterTop))
            {
                HL2FXLibrary.Instance.WaterExplosion(pos, waterTop, data.DamageAmount > 0f ? data.DamageAmount : 100f);
            }
            else if (hl2 == HL2Visual.MegaBomb)
            {
                HL2FXLibrary.Instance.MegaBomb(pos);
            }
            else if (hl2 == HL2Visual.Explosion)
            {
                HL2FXLibrary.Instance.Explosion(pos, data.DamageAmount > 0f ? data.DamageAmount : 100f);
            }
            else if (hl2 == HL2Visual.CombineBall)
            {
                HL2FXLibrary.Instance.CombineBallExplosion(pos);
                GlobalEffects.ScreenEffects.Instance?.INTERN_SCREENSHAKE(pos, 20f, 150f, 1f, 1250f * HU, false);
            }
            else if (hl2 == HL2Visual.AR2Explosion)
            {
                const float radiusHU = 256f;
                if (TraceGround(pos + Vector3.up * (8f * HU), (radiusHU + 8f) * HU, data.IgnoreColliders, out var ground))
                    HL2FXLibrary.Instance.AR2Explosion(ground.point, ground.normal, radiusHU);
                else
                    HL2FXLibrary.Instance.AR2Explosion(pos, Vector3.up, radiusHU);
            }
            else if (data.ParticlePrefab != null)
            {
                var effect = GameObject.Instantiate(data.ParticlePrefab, pos, Quaternion.identity);
                effect.transform.localScale *= data.EffectScale;
                var ps = effect.GetComponent<ParticleSystem>();
                if (ps != null)
                    ps.Play();
            }

            if (authoritative) ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Explosion, pos, 13f, 900f, true);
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

            if (authoritative) data.OnExplode?.Invoke();
        }
    }
}
