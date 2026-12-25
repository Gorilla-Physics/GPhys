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
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.Types
{
    // one of the two holes a portal gun owns. all the going through is Portal's problem.
    internal sealed class GunPortal : MonoBehaviour
    {
        private Portal portal;
        private MirrorReflection[] eyes;
        private AudioSource hum;
        private Vector3 size;
        private float opened;

        internal PortalGun.Placement Where { get; private set; }
        internal Portal Portal => portal;

        internal static GunPortal Create(bool orange)
        {
            var made = Plugin.Instance.SpawnGunPortal(orange);
            if (!made) return null;
            var gun = made.AddComponent<GunPortal>();
            gun.portal = made.GetComponentInChildren<Portal>(true);
            gun.eyes = made.GetComponents<MirrorReflection>();
            gun.size = made.transform.localScale;
            gun.hum = made.AddComponent<AudioSource>();
            gun.hum.clip = GSounds.Get("portal_ambient_loop1");
            gun.hum.loop = true;
            gun.hum.pitch = 1.1f;
            gun.hum.volume = .35f;
            gun.hum.spatialBlend = 1f;
            gun.hum.maxDistance = 8f;
            gun.hum.rolloffMode = AudioRolloffMode.Linear;
            gun.hum.Play();
            return gun;
        }

        internal void Place(Vector3 point, Vector3 normal, Vector3 up, bool loud)
        {
            if (loud && opened > 0f) Sound("portal_fizzle2", .35f);
            Where = new PortalGun.Placement(name.StartsWith("PortalGunOrange"), true, point, normal, up);
            transform.SetPositionAndRotation(point + normal * .02f, Quaternion.LookRotation(-normal, up));
            portal.Moved();
            opened = Time.time;
            Grow();
            if (loud) Sound(Where.orange ? Random.value < .5f ? "portal_open2" : "portal_open3" : "portal_open1", .6f);
        }

        internal static void Link(GunPortal blue, GunPortal orange)
        {
            if (blue) blue.LinkTo(orange);
            if (orange) orange.LinkTo(blue);
        }

        private void LinkTo(GunPortal other)
        {
            for (int i = 0; i < eyes.Length; i++) eyes[i].linkedPortal = other ? other.eyes[i] : null;
            portal.OtherPortal = other ? other.portal : null;
        }

        internal void Remove(bool loud)
        {
            if (loud) Sound(Where.orange ? "portal_close2" : "portal_close1", .6f);
            foreach (var eye in eyes)
                if (eye && eye.linkedPortal) eye.linkedPortal.linkedPortal = null;
            if (portal.OtherPortal) portal.OtherPortal.OtherPortal = null;
            Destroy(gameObject);
        }

        private void Update() => Grow();

        // pops open rather than just being there.
        private void Grow()
        {
            float t = Mathf.Clamp01((Time.time - opened) / .18f);
            t = 1f - (1f - t) * (1f - t);
            transform.localScale = new Vector3(size.x * Mathf.Max(.05f, t), size.y * Mathf.Max(.05f, t), size.z);
        }

        private void Sound(string clip, float volume)
        {
            var sound = GSounds.Get(clip);
            if (sound) AudioSource.PlayClipAtPoint(sound, transform.position, volume);
        }
    }
}
