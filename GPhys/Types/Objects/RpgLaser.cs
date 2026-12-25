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
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    // the rpg's guiding laser, for you and for npcs. CLaserDot and CWeaponRPG::UpdateLaserEffects.
    // the new launcher's prefab came without one, but the sprites never left the bundle.
    internal sealed class RpgLaser : MonoBehaviour
    {
        private const float HU = HL2Props.HU, BeamWidth = 1.5f, LaserThink = .05f;
        private const string BeamSprite = "Icons/sprites/rocketlaser", GlowSprite = "Icons/sprites/redglow1", CoreSprite = "Icons/sprites/laserdot";
        // hl2 adds these up in gamma space. we don't, so the soft edges come out dim and it all needs to be a bit bigger.
        private const float GlowSize = 256f, CoreSize = 32f;
        // any thinner than this and it's between the pixels by the time it gets to the wall.
        private const float ThinnestPerMeter = .0025f;

        private Transform visuals;
        private LineRenderer beam;
        private TurretGlow muzzle, dot, core;
        private Vector3 goal, normal;
        private float until, nextThink, catchUp;

        /// <summary>Where the dot is, whether or not there's a wall there.</summary>
        internal Vector3 Point { get; private set; }
        internal Vector3 Start => transform.position;
        internal LineRenderer BeamLine => beam;
        internal bool Lit { get; private set; }

        internal static RpgLaser Create(Transform emitter)
        {
            var go = new GameObject("RpgLaser");
            go.transform.SetParent(emitter, false);
            return go.AddComponent<RpgLaser>();
        }

        // stays lit until nobody has aimed it for a bit. npcs only think ten times a second, so theirs slides over.
        internal void Aim(Vector3 point, Vector3 surface, float hold = .1f, float slide = 0f)
        {
            if (!Lit || slide <= 0f) Point = point;
            (goal, normal, until, catchUp, Lit) = (point, surface, Time.time + hold, slide, true);
        }

        internal void Hide()
        {
            Lit = false;
            Show(false);
        }

        private void OnDisable() => Hide();

        private void OnDestroy()
        {
            if (visuals) Destroy(visuals.gameObject);
        }

        private bool Build()
        {
            if (beam) return true;
            // same additive materials the turrets use. not there until the hl2 effects have loaded.
            var material = CombineTurrets.SpriteMaterial(BeamSprite, "bluelaser1");
            if (!material) return false;
            // not under the gun, or everything that measures whoever's holding it thinks they reach all the way to the dot.
            visuals = new GameObject("RpgLaserVisuals").transform;
            beam = visuals.gameObject.AddComponent<LineRenderer>();
            beam.sharedMaterial = material;
            beam.useWorldSpace = true;
            beam.positionCount = 2;
            beam.textureMode = LineTextureMode.Stretch;
            beam.shadowCastingMode = ShadowCastingMode.Off;
            beam.receiveShadows = false;
            muzzle = TurretGlow.Create("RpgLaserMuzzle", visuals, GlowSprite, GlowSize);
            dot = TurretGlow.Create("RpgLaserDot", visuals, GlowSprite, GlowSize);
            core = TurretGlow.Create("RpgLaserCore", visuals, CoreSprite, CoreSize);
            return true;
        }

        private void LateUpdate()
        {
            if (Lit && Time.time > until) Hide();
            if (!Lit || !Build()) return;
            if (catchUp > 0f) Point = Vector3.Lerp(Point, goal, 1f - Mathf.Exp(-Time.deltaTime / catchUp));
            beam.SetPosition(0, Start);
            beam.SetPosition(1, Point);
            beam.startWidth = Width(Start);
            beam.endWidth = Width(Point);
            // off the wall a little, or half of it is in there.
            if (muzzle) muzzle.transform.position = Start;
            if (dot) dot.transform.position = Point + normal * HU;
            if (core) core.transform.position = Point + normal * HU;
            if (Time.time >= nextThink)
            {
                nextThink = Time.time + LaserThink;
                float bright = (240 + Random.Range(-15, 16)) / 255f;
                beam.startColor = beam.endColor = new Color(1f, 0f, 0f, bright);
                if (muzzle) muzzle.SetScale(.1f + Random.Range(-.025f, .025f));
                float scale = DotScale(Vector3.Distance(Start, Point) / HU, Random.Range(-.25f, .25f));
                if (dot) dot.SetScale(scale);
                if (core) core.SetScale(scale);
            }
            Show(true);
        }

        private static float Width(Vector3 at)
        {
            float thin = Camera.main ? Vector3.Distance(Eye(at), at) * ThinnestPerMeter : 0f;
            return Mathf.Max(BeamWidth * HU, thin);
        }

        // it grows with distance so you can still see it over there.
        internal static float DotScale(float away, float wobble)
        {
            float scale = Mathf.LerpUnclamped(.01f, .5f, (away - 32f) / (1024f - 32f));
            return Mathf.Clamp(scale + scale * wobble, .1f, 32f);
        }

        private void Show(bool on)
        {
            if (beam) beam.enabled = on;
            Glow(muzzle, on);
            Glow(dot, on);
            Glow(core, on);
        }

        // these draw over everything, so walls have to be asked about. kRenderGlow does the same.
        private static void Glow(TurretGlow glow, bool on)
        {
            if (!glow) return;
            on = on && Seen(glow.transform.position);
            if (glow.Brightness > 0f != on) glow.SetBrightness(on ? 255f : 0f);
        }

        private static Vector3 Eye(Vector3 fallback) =>
            PlayerAnims.HEVThirdPerson.Outside?.position ?? (Camera.main ? Camera.main.transform.position : fallback);

        private static bool Seen(Vector3 at)
        {
            var eye = Eye(at);
            Vector3 to = at - eye;
            float far = to.magnitude - .08f;
            return far <= 0f || !Physics.Raycast(eye, to, far, LayerMask.GetMask("Gorilla Object", "Default", "NoMirror"), QueryTriggerInteraction.Ignore);
        }
    }
}
