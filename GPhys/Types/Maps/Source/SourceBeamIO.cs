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
using System.Collections.Generic;
using System.Globalization;
using GPhys.Abstracts;
using UnityEngine;
using UnityEngine.Rendering;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        // shared/beam_shared.h:24-36
        private const uint BeamStartOn = 0x1, BeamToggle = 0x2, BeamRandom = 0x4, BeamRing = 0x8,
            BeamSparkStart = 0x10, BeamSparkEnd = 0x20, BeamDecals = 0x40, BeamShadeIn = 0x80,
            BeamShadeOut = 0x100, BeamTaperOut = 0x200;
        private const float MaxBeamNoise = 64f;

        internal sealed class BeamFx
        {
            internal Objects.Beam Visual;
            internal LineRenderer Line;
            internal Transform EndAnchor;
            internal Material Material;
            internal string StartName = "", EndName = "", TargetName = "";
            internal Color Color = Color.white;
            internal float Width = 2f, EndWidth = 2f, Noise, Scroll, Life, Restrike, Radius, Damage;
            internal float NextStrike = -1f, FireTime;
            internal int FrameStart, FrameRate, Strikes, Touches;
            internal bool Active, Laser;
            internal uint Flags;
            internal Vector3 StartPoint, EndPoint;
            internal bool ServerSide => Life == 0f && (Flags & BeamRing) == 0;
        }

        private readonly List<Actor> beams = new();

        // server/EnvBeam.cpp:115-194 CEnvBeam::Spawn and server/EnvLaser.cpp:35-90 CEnvLaser::Spawn
        private void InitBeam(Actor actor)
        {
            var entity = actor.Entity;
            var keys = entity.Keys;
            bool laser = entity.Kind == "env_laser";
            string texture = keys.Get("texture");
            if (texture.Length == 0)
            {
                // EnvBeam.cpp:118-122 and EnvLaser.cpp:38-42: without a sprite the entity removes itself.
                actor.Removed = true;
                return;
            }
            keys.TryGetVector("rendercolor", out var rgb);
            var beam = new BeamFx
            {
                Laser = laser,
                StartName = laser ? "" : keys.Get("LightningStart"),
                EndName = laser ? keys.Get("LaserTarget") : keys.Get("LightningEnd"),
                TargetName = keys.Get("targetname"),
                Width = laser ? keys.Number("width", 2f) : keys.Number("BoltWidth", 2f),
                Noise = Mathf.Clamp(keys.Number("NoiseAmplitude"), 0f, MaxBeamNoise),
                Scroll = keys.Number("TextureScroll"),
                Life = laser ? 0f : keys.Number("life"),
                Restrike = keys.Number("StrikeTime"),
                Radius = keys.Number("Radius"),
                Damage = keys.Number("damage"),
                FrameStart = (int)keys.Number("framestart"),
                FrameRate = (int)keys.Number("framerate"),
                Flags = entity.SpawnFlags,
                Color = new Color(rgb.x / 255f, rgb.y / 255f, rgb.z / 255f,
                    Mathf.Clamp01(keys.Number("renderamt", 255f) / 255f))
            };
            // EnvBeam.cpp:130-139: TAPEROUT ends at zero width, otherwise EndWidth matches the bolt.
            beam.EndWidth = (beam.Flags & BeamTaperOut) != 0 ? 0f : beam.Width;
            actor.Beam = beam;
            beams.Add(actor);
            if (laser)
                beam.Active = beam.TargetName.Length == 0 || (beam.Flags & BeamStartOn) != 0; // EnvLaser.cpp:85-92
            else if (beam.ServerSide)
                beam.Active = beam.TargetName.Length == 0 || (beam.Flags & BeamStartOn) != 0; // EnvBeam.cpp:150-171
            else if (beam.TargetName.Length == 0 || (beam.Flags & BeamStartOn) != 0)
                beam.NextStrike = Time.time + 1f; // EnvBeam.cpp:172-191
        }

        // EnvBeam.cpp:541-585 and EnvLaser.cpp:92-122: the beam uses the authored sprite on a noisy line.
        private void BindBeamVisual(Actor actor)
        {
            var beam = actor.Beam;
            if (beam == null || actor.Removed || visualGeometry == null || !actor.Object || beam.Visual != null) return;
            string name = actor.Entity.Keys.Get("texture");
            if (name.EndsWith(".spr", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 4);
            var material = visualGeometry.BeamVisual(name);
            if (!material) return;
            material.SetFloat("_SourceUnlit", 1);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_Opacity", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0);
            material.renderQueue = (int)RenderQueue.Transparent;
            beam.Material = material;
            var obj = new GameObject(beam.Laser ? "source laser" : "source beam");
            obj.SetActive(false);
            obj.transform.SetParent(actor.Object.transform, false);
            beam.Line = obj.AddComponent<LineRenderer>();
            var visual = obj.AddComponent<Objects.Beam>();
            beam.Visual = visual;
            if (beam.Laser)
            {
                var anchor = new GameObject("laser end marker");
                anchor.transform.SetParent(actor.Object.transform, false);
                beam.EndAnchor = anchor.transform;
            }
            Vector3 here = actor.Object.transform.position;
            visual.beamInfo = new Objects.Beam.BeamInfo_t
            {
                m_nType = Objects.Beam.BeamInfo_t.BeamType.TE_BEAMSPLINE,
                m_pStartEnt = actor.Object.transform,
                m_pEndEnt = null,
                m_vecStart = here,
                m_vecEnd = here,
                m_nModel = material,
                m_flLife = 0f,
                m_flWidth = beam.Width * SourceBsp.Units,
                m_flEndWidth = beam.EndWidth * SourceBsp.Units,
                m_flFadeLength = 0f,
                m_flAmplitude = beam.Noise * SourceBsp.Units,
                m_flSpeed = Mathf.Max(0f, beam.Scroll),
                m_flDamping = 1f,
                m_flPitch = 0f,
                m_flYaw = 0f,
                m_flRoll = 0f,
                m_flScale = 1f,
                m_flRotation = 0f,
                m_flRotationX = 0f,
                m_flRotationY = 0f,
                m_flRotationZ = 0f,
                m_Color = beam.Color
            };
            obj.SetActive(true);
            if (beam.Active) BeamTurnOn(actor, false);
            else visual.Stop();
        }

        internal void UpdateBeams()
        {
            float now = Time.time;
            foreach (var actor in beams)
            {
                var beam = actor.Beam;
                if (beam == null || actor.Removed || actor.TemplateOnly || !actor.Object) continue;
                if (beam.Laser)
                {
                    if (beam.Active) BeamLaserStrike(actor, now);
                    continue;
                }
                if (beam.ServerSide)
                {
                    if (beam.Active) BeamUpdateThink(actor, now);
                    continue;
                }
                if (beam.NextStrike >= 0f && now >= beam.NextStrike) BeamStrikeThink(actor, now);
            }
        }

        // server/EnvBeam.cpp:224-276 inputs; StrikeOnce ignores the refire interval.
        private bool BeamInput(Actor actor, string input)
        {
            var beam = actor.Beam;
            if (beam == null) return false;
            switch (input)
            {
                case "turnon":
                    if (!beam.Active) BeamTurnOn(actor, true);
                    return true;
                case "turnoff":
                    if (beam.Active) BeamTurnOff(actor);
                    return true;
                case "toggle":
                    if (beam.Active) BeamTurnOff(actor);
                    else BeamTurnOn(actor, true);
                    return true;
                case "strikeonce":
                    // EnvBeam.cpp:278-287 InputStrikeOnce only calls Strike and leaves refire state alone.
                    if (!beam.Laser) BeamStrike(actor, Time.time);
                    return true;
                default:
                    return false;
            }
        }

        // server/EnvBeam.cpp:300-322 CEnvBeam::TurnOn
        private void BeamTurnOn(Actor actor, bool sparks)
        {
            var beam = actor.Beam;
            beam.Active = true;
            beam.FireTime = Time.time;
            if (beam.Laser)
            {
                BeamLaserStrike(actor, Time.time);
                if (beam.Visual)
                {
                    beam.Visual.beamInfo.m_flLife = 0f;
                    beam.Visual.Activate(beam.Visual.beamInfo);
                }
                beam.NextStrike = -1f;
                return;
            }
            if (beam.ServerSide)
            {
                if (BeamResolveEnds(actor, out var start, out var end))
                {
                    BeamUpdateEnds(actor, start, end);
                    if (beam.Visual)
                    {
                        beam.Visual.beamInfo.m_flLife = 0f;
                        beam.Visual.Activate(beam.Visual.beamInfo);
                    }
                }
                else if (beam.Line) beam.Line.enabled = false;
                if (sparks) BeamDoSparks(actor, beam.StartPoint, beam.EndPoint);
            }
            else
            {
                beam.NextStrike = sparks ? Time.time : beam.NextStrike;
                if (!sparks && !beam.Visual) BeamStrikeNow(actor, Time.time);
            }
        }

        // server/EnvBeam.cpp:325-337 CEnvBeam::TurnOff
        private void BeamTurnOff(Actor actor)
        {
            var beam = actor.Beam;
            beam.Active = false;
            beam.NextStrike = -1f;
            if (!beam.Visual) return;
            beam.Visual.Stop();
            if (beam.Line) beam.Line.enabled = false;
        }

        // server/EnvBeam.cpp:355-445 CEnvBeam::StrikeThink
        private void BeamStrikeThink(Actor actor, float now)
        {
            var beam = actor.Beam;
            if (beam.Life != 0f)
                beam.NextStrike = now + beam.Life + ((beam.Flags & BeamRandom) != 0 ?
                    UnityEngine.Random.Range(0f, beam.Restrike) : beam.Restrike);
            else beam.NextStrike = -1f;
            beam.Active = true;
            if (beam.Laser) BeamLaserStrike(actor, now);
            else BeamStrike(actor, now);
        }

        private void BeamStrikeNow(Actor actor, float now)
        {
            var beam = actor.Beam;
            if (beam.Life != 0f)
                beam.NextStrike = now + beam.Life + ((beam.Flags & BeamRandom) != 0 ?
                    UnityEngine.Random.Range(0f, beam.Restrike) : beam.Restrike);
            beam.Active = true;
            if (beam.Laser) BeamLaserStrike(actor, now);
            else BeamStrike(actor, now);
        }

        // server/EnvBeam.cpp:448-531 CEnvBeam::Strike
        private void BeamStrike(Actor actor, float now)
        {
            var beam = actor.Beam;
            beam.Strikes++;
            if (beam.EndName.Length > 0)
            {
                if (!BeamResolveEnds(actor, out var start, out var end)) return;
                BeamUpdateEnds(actor, start, end);
                if (beam.Visual)
                {
                    beam.Visual.beamInfo.m_flLife = beam.Life;
                    beam.Visual.Activate(beam.Visual.beamInfo);
                }
                BeamDoSparks(actor, start, end);
                if (beam.Damage > 0f && BeamTraceWorld(start, end, actor, out var hit))
                    BeamDamageHit(actor, hit, beam.Damage);
            }
            else if (beam.StartName.Length > 0)
            {
                if (!BeamResolveStart(actor, out _, out var start)) return;
                BeamZapRandom(actor, start, beam.Radius * SourceBsp.Units);
            }
            else BeamZapRandomArea(actor, beam.Radius * SourceBsp.Units);
        }

        // server/EnvBeam.cpp:696-710 ClearMultiDamage-style instant damage.
        private void BeamDamageInstant(Actor actor, float damage)
        {
            var beam = actor.Beam;
            if (BeamTraceWorld(beam.StartPoint, beam.EndPoint, actor, out var hit)) BeamDamageHit(actor, hit, damage);
        }

        // server/EnvBeam.cpp:581-625 CEnvBeam::UpdateThink
        private void BeamUpdateThink(Actor actor, float now)
        {
            var beam = actor.Beam;
            if (!BeamResolveEnds(actor, out var start, out var end))
            {
                if (beam.Line) beam.Line.enabled = false;
                return;
            }
            BeamUpdateEnds(actor, start, end);
            if (beam.Line && beam.Visual) beam.Line.enabled = true;
            if (beam.Damage > 0f && now >= beam.FireTime + .1f)
            {
                float dealt = beam.Damage * (now - beam.FireTime);
                if (dealt > 0f && BeamTraceWorld(start, end, actor, out var hit)) BeamDamageHit(actor, hit, dealt);
                beam.FireTime = now;
            }
            int touchType = (int)actor.Entity.Keys.Number("TouchType");
            if (touchType == 0) return;
            if (!BeamTouchTrace(actor, start, end, touchType, out var touched)) return;
            var other = actors.Find(candidate => candidate.Object == touched ||
                candidate.Npc && candidate.Npc.gameObject == touched);
            var filter = Find(actor.Entity.Keys.Get("filtername"));
            bool player = IsLocalPlayer(touched);
            if (filter != null && !MatchesFilter(filter, touched, other, player)) return;
            beam.Touches++;
            Fire(actor, "OnTouchedByEntity", touched, "", actor.Object);
        }

        // server/EnvBeam.cpp:568-579 CEnvBeam::PassesTouchFilters and trace.
        private bool BeamTouchTrace(Actor actor, Vector3 start, Vector3 end, int touchType, out GameObject touched)
        {
            touched = null;
            Vector3 delta = end - start;
            float length = delta.magnitude;
            if (length < 1e-4f) return false;
            var hits = Physics.RaycastAll(start, delta / length, length, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (!hit.collider || hit.collider.transform.IsChildOf(actor.Object.transform)) continue;
                var npc = hit.collider.GetComponentInParent<GNPC>();
                bool player = currentPlayer && (hit.collider.gameObject == currentPlayer ||
                    hit.collider.transform.IsChildOf(currentPlayer.transform));
                bool isNpc = npc && !npc.IsDead;
                bool isProp = !npc && !player && hit.collider.attachedRigidbody;
                if (player && touchType is 1 or 3 or 4) { touched = currentPlayer; return true; }
                if (isNpc && touchType is 2 or 3 or 4) { touched = npc.gameObject; return true; }
                if (isProp && touchType == 4) { touched = hit.collider.attachedRigidbody.gameObject; return true; }
            }
            return false;
        }

        // shared/beam_shared.cpp:747-763 CBeam::DoSparks checks the START and END spark flags.
        private void BeamDoSparks(Actor actor, Vector3 start, Vector3 end)
        {
            var beam = actor.Beam;
            if (beam == null || !HL2FXLibrary.Ready) return;
            if ((beam.Flags & BeamSparkStart) != 0) HL2FXLibrary.Instance.Sparks(start, 1, 8, Vector3.zero);
            if ((beam.Flags & BeamSparkEnd) != 0) HL2FXLibrary.Instance.Sparks(end, 1, 8, Vector3.zero);
        }

        private static bool BeamTraceWorld(Vector3 start, Vector3 end, Actor owner, out RaycastHit hit)
        {
            Vector3 delta = end - start;
            float length = delta.magnitude;
            if (length < 1e-4f) { hit = default; return false; }
            if (!Physics.Raycast(start, delta / length, out hit, length, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)) return false;
            return !owner.Object || !hit.collider.transform.IsChildOf(owner.Object.transform);
        }

        // shared/beam_shared.cpp:769-807 CBeam::BeamDamage
        private void BeamDamageHit(Actor source, RaycastHit hit, float damage)
        {
            if (damage <= 0f || !hit.collider) return;
            var npc = hit.collider.GetComponentInParent<GNPC>();
            if (npc && !npc.IsDead)
            {
                npc.TakeDamage(damage, GTHealth.DamageType.EnergyBeam, "Beam");
                return;
            }
            if (currentPlayer && (hit.collider.gameObject == currentPlayer ||
                    hit.collider.transform.IsChildOf(currentPlayer.transform)))
            {
                if (GTHealth.Instance) GTHealth.Instance.Damage(damage, GTHealth.DamageType.EnergyBeam, "Beam");
                return;
            }
            foreach (var actor in actors)
            {
                if (actor == source || actor.Removed || actor.TemplateOnly || actor.Npc != null || !actor.Object) continue;
                if (!hit.collider.transform.IsChildOf(actor.Object.transform) &&
                    !(hit.collider.attachedRigidbody && actor.Object.TryGetComponent<Rigidbody>(out var body) &&
                      body == hit.collider.attachedRigidbody)) continue;
                string kind = actor.Entity.Kind;
                if (!IsBreakableKind(kind)) return;
                var keys = actor.Entity.Keys;
                float health = keys.Number("health", 0f);
                bool prop = kind.StartsWith("prop_", StringComparison.Ordinal);
                bool triggerOnly = !prop && actor.Entity.HasFlag(BreakTriggerOnly);
                if (health <= 0f || triggerOnly) return;
                if (damage < keys.Number("minhealthdmg", 0f)) return;
                if (actor.BreakHealth < 0f) actor.BreakHealth = health;
                actor.BreakHealth -= damage;
                if (actor.BreakHealth <= 0f)
                    Input(actor, "Break", damage.ToString(CultureInfo.InvariantCulture), source.Object);
                return;
            }
        }

        private bool BeamResolveStart(Actor actor, out Transform transform, out Vector3 point)
        {
            return ResolveBeamPoint(actor, actor.Beam.StartName, out transform, out point);
        }

        private bool BeamResolveEnds(Actor actor, out Vector3 start, out Vector3 end)
        {
            var beam = actor.Beam;
            end = actor.Object.transform.position;
            bool started = ResolveBeamPoint(actor, beam.StartName, out _, out start);
            bool ended = beam.EndName.Length > 0 && ResolveBeamPoint(actor, beam.EndName, out _, out end);
            return started && ended;
        }

        private bool ResolveBeamPoint(Actor actor, string name, out Transform transform, out Vector3 point)
        {
            transform = actor.Object.transform;
            point = actor.Object.transform.position;
            if (name.Length == 0 || name.Equals(actor.Entity.Keys.Get("targetname"), StringComparison.OrdinalIgnoreCase)) return true;
            var found = Find(name);
            if (found?.Object == null) return false;
            transform = found.Object.transform;
            point = transform.position;
            return true;
        }

        private void BeamUpdateEnds(Actor actor, Vector3 start, Vector3 end)
        {
            var beam = actor.Beam;
            beam.StartPoint = start;
            beam.EndPoint = end;
            if (!beam.Visual) return;
            if (beam.Laser)
            {
                if (beam.EndAnchor) beam.EndAnchor.position = end;
                beam.Visual.beamInfo.m_pStartEnt = actor.Object.transform;
                beam.Visual.beamInfo.m_pEndEnt = beam.EndAnchor;
                beam.Visual.beamInfo.m_vecStart = start;
                beam.Visual.beamInfo.m_vecEnd = end;
                return;
            }
            if (beam.StartName.Length > 0 && BeamResolveStart(actor, out var startTr, out _))
                beam.Visual.beamInfo.m_pStartEnt = startTr;
            if (beam.EndName.Length > 0 && ResolveBeamPoint(actor, beam.EndName, out var endTr, out _))
            {
                beam.Visual.beamInfo.m_pEndEnt = endTr;
                beam.Visual.beamInfo.m_vecEnd = end;
            }
            beam.Visual.beamInfo.m_vecStart = start;
        }

        // server/EnvBeam.cpp:712-742 CEnvBeam::Zap with random points inside the Radius.
        private void BeamZapRandom(Actor actor, Vector3 start, float radius)
        {
            var beam = actor.Beam;
            if (radius <= 0f) return;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                Vector3 dir = UnityEngine.Random.onUnitSphere;
                if (!Physics.Raycast(start, dir, out var hit, radius, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore)) continue;
                if (hit.distance < radius * .1f) continue;
                BeamZap(actor, start, hit.point);
                return;
            }
            BeamZap(actor, start, start + Vector3.forward * (radius * .1f));
        }

        // server/EnvBeam.cpp:648-693 CEnvBeam::RandomArea
        private void BeamZapRandomArea(Actor actor, float radius)
        {
            if (radius <= 0f) return;
            Vector3 origin = actor.Object.transform.position;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                if (!Physics.Raycast(origin, UnityEngine.Random.onUnitSphere, out var first, radius,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (first.distance < radius * .1f) continue;
                Vector3 dir = UnityEngine.Random.onUnitSphere;
                if (!Physics.Raycast(origin, dir, out var second, radius, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore)) continue;
                if (Vector3.Distance(first.point, second.point) < radius * .1f) continue;
                if (Physics.Linecast(first.point, second.point, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore)) continue;
                BeamZap(actor, first.point, second.point);
                return;
            }
        }

        private void BeamZap(Actor actor, Vector3 start, Vector3 end)
        {
            var beam = actor.Beam;
            beam.StartPoint = start;
            beam.EndPoint = end;
            if (beam.Visual)
            {
                beam.Visual.beamInfo.m_pStartEnt = null;
                beam.Visual.beamInfo.m_pEndEnt = null;
                beam.Visual.beamInfo.m_vecStart = start;
                beam.Visual.beamInfo.m_vecEnd = end;
                beam.Visual.beamInfo.m_flLife = beam.Life;
                beam.Visual.Activate(beam.Visual.beamInfo);
            }
            BeamDoSparks(actor, start, end);
        }

        // server/EnvLaser.cpp:145-190 CEnvLaser::FireAtPoint and StrikeThink
        private void BeamLaserStrike(Actor actor, float now)
        {
            var beam = actor.Beam;
            Vector3 start = actor.Object.transform.position;
            Vector3 target = beam.EndPoint;
            var targetActor = beam.EndName.Length > 0 ? Find(beam.EndName) : null;
            if (targetActor?.Object) target = targetActor.Object.transform.position;
            else if (!beam.Active && beam.Strikes == 0) target = start;
            Vector3 dir = target - start;
            float distance = dir.magnitude;
            RaycastHit hit = default;
            bool blocked = distance > 1e-4f && Physics.Raycast(start, dir / distance, out hit, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !hit.collider.transform.IsChildOf(actor.Object.transform);
            if (blocked) target = hit.point;
            if (now >= beam.FireTime + .1f)
            {
                if (blocked)
                {
                    float dealt = beam.Damage * (now - beam.FireTime);
                    if (dealt > 0f) BeamDamageHit(actor, hit, dealt);
                }
                BeamDoSparks(actor, start, target);
                beam.FireTime = now;
            }
            beam.Strikes++;
            beam.StartPoint = start;
            beam.EndPoint = target;
            BeamUpdateEnds(actor, start, target);
            if (beam.Visual)
            {
                beam.Visual.beamInfo.m_flLife = 0f;
                if (beam.Visual.beamInfo.m_pEndEnt == null) beam.Visual.Activate(beam.Visual.beamInfo);
            }
            beam.Active = true;
        }
    }
}
