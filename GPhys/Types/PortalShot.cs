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

namespace GPhys.Types
{
    // the blob between the gun and the wall. the portal waits for it.
    internal sealed class PortalShot : MonoBehaviour
    {
        private Vector3 from, to;
        private float started, time;
        private Action<PortalShot> arrive;
        private Transform ball;
        private ParticleSystem burst;

        internal static void Launch(Transform template, Vector3 from, Vector3 to, Color colour, float time, Action<PortalShot> arrive)
        {
            var made = Instantiate(template.gameObject, from, Quaternion.identity);
            made.name = "Portal shot";
            var shot = made.AddComponent<PortalShot>();
            shot.from = from;
            shot.to = to;
            shot.time = Mathf.Max(.01f, time);
            shot.started = Time.time;
            shot.arrive = arrive;
            shot.ball = made.transform.Find("Ball");
            shot.burst = made.transform.Find("Burst").GetComponent<ParticleSystem>();
            var main = shot.burst.main;
            main.startColor = colour;
            var trail = made.GetComponent<TrailRenderer>();
            trail.startColor = colour;
            trail.endColor = new Color(colour.r, colour.g, colour.b, 0f);
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", colour);
            shot.ball.GetComponent<Renderer>().SetPropertyBlock(block);
            made.SetActive(true);
        }

        private void Update()
        {
            if (arrive == null) return;
            float t = (Time.time - started) / time;
            transform.position = Vector3.Lerp(from, to, t);
            if (t < 1f) return;
            var landed = arrive;
            arrive = null;
            ball.gameObject.SetActive(false);
            landed(this);
            Destroy(gameObject, 1.5f);
        }

        internal void Fizzle(Vector3 normal)
        {
            transform.rotation = Quaternion.LookRotation(normal);
            burst.Play();
            var sound = GSounds.Get("portal_invalid_surface3");
            if (sound) AudioSource.PlayClipAtPoint(sound, transform.position, .5f);
        }
    }
}
