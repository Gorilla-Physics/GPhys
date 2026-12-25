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
using System.Linq;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using UnityEngine;

namespace GPhys.Types
{
    internal sealed class PropertyState : MonoBehaviour, IGPhysObservable
    {
        internal const string Key = "ctxprops";
        // what the key looks like once EncodeObservables is done with it.
        internal static readonly string EncodedKey = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(Key)) + ".";

        internal const float MinScale = .1f, MaxScale = 10f;

        internal bool GravityOff { get; private set; }
        internal bool CollisionsOff { get; private set; }
        internal bool Upright { get; private set; }
        internal float Size { get; private set; } = 1f;

        //ragdolls and brains only live with whoever made them.
        internal bool God, Statue;
        internal float mortalHealth;

        private readonly HashSet<string> flippedGroups = new();
        private readonly List<Joint> welds = new();
        private string skin = "";
        private int doused;
        private Vector3 baseScale, uprightAxis;
        private float shown = 1f, growFrom = 1f, growTime = 1f;
        private NoCollide noCollide;

        private void Awake() => baseScale = transform.localScale;

        internal static PropertyState Of(GameObject obj) => obj.TryGetComponent<PropertyState>(out var state) ? state : obj.AddComponent<PropertyState>();
        internal static PropertyState Peek(GameObject obj) => obj && obj.TryGetComponent<PropertyState>(out var state) ? state : null;

        private bool Mine => !TryGetComponent<NetworkedObject>(out var net) || net.isMine;

        internal void SetGravity(bool on)
        {
            GravityOff = !on;
            foreach (var body in new PropertyTarget(gameObject).Bodies)
            {
                body.useGravity = on;
                if (!body.isKinematic) body.WakeUp();
            }
        }

        internal void SetCollisions(bool on)
        {
            if (CollisionsOff == !on) return;
            CollisionsOff = !on;
            if (on)
            {
                noCollide?.Dispose();
                noCollide = null;
            }
            else noCollide = new NoCollide(gameObject);
        }

        // constraint.Keepupright: whichever way is up now stays up, it can still spin.
        internal void SetUpright(bool on)
        {
            Upright = on;
            uprightAxis = Quaternion.Inverse(transform.rotation) * Vector3.up;
        }

        // SetModelScale takes a second to get there.
        internal void Resize(float by)
        {
            growFrom = shown;
            growTime = 0f;
            Size = Mathf.Clamp(Size * by, MinScale, MaxScale);
        }

        internal bool GroupIsFlipped(string name) => flippedGroups.Contains(name);

        internal void FlipGroup(string name)
        {
            if (!TryGetComponent<GNPC>(out var npc) || !npc.BodyGroups.TryGetValue(name, out var group)) return;
            npc.SetBodyGroup(name, !IsOn(group));
            if (!flippedGroups.Remove(name)) flippedGroups.Add(name);
        }

        internal static bool IsOn(GNPC.BodyGroup group) => group.Renderers.Length > 0 ? group.Renderers[0] && group.Renderers[0].enabled : group.Colliders.Length > 0 && group.Colliders[0] && group.Colliders[0].enabled;

        internal void SetSkin(string name)
        {
            if (!TryGetComponent<GNPC>(out var npc)) return;
            var wanted = npc.GetAvailableSkins().FirstOrDefault(s => s.Name == name);
            if (wanted == null) return;
            skin = name;
            npc.GetCurrentSkin()?.RemoveFrom(gameObject);
            npc.ApplySkin(wanted);
        }

        internal void Douse()
        {
            doused++;
            PutOut(gameObject);
        }

        internal static void PutOut(GameObject obj)
        {
            foreach (var part in Burnable(obj)) FlameManager.ExtinguishEntity(part);
        }

        // fire sticks to whichever object got lit, and that isn't always the root.
        internal static IEnumerable<GameObject> Burnable(GameObject obj)
        {
            yield return obj;
            if (obj.GetComponentInChildren<Objects.ExplosiveObject>() is { } explosive && explosive.gameObject != obj) yield return explosive.gameObject;
            if (obj.GetComponentInChildren<GNPC>() is { } npc && npc.gameObject != obj) yield return npc.gameObject;
        }

        // the statue property, weld every bone to the first one.
        internal void SetStatue(Rigidbody[] bones, bool on)
        {
            Statue = on;
            foreach (var weld in welds) if (weld) Destroy(weld);
            welds.Clear();
            if (!on || bones.Length < 2) return;
            for (int i = 1; i < bones.Length; i++)
            {
                var weld = bones[i].gameObject.AddComponent<FixedJoint>();
                weld.connectedBody = bones[0];
                welds.Add(weld);
            }
        }

        internal void CopyTo(GameObject other)
        {
            Of(other).Read(Write());
        }

        private void Update()
        {
            if (growTime >= 1f) return;
            growTime = Mathf.Min(1f, growTime + Time.deltaTime);
            shown = Mathf.Lerp(growFrom, Size, growTime);
            transform.localScale = baseScale * shown;
        }

        private void FixedUpdate()
        {
            if (!Upright || !Mine || !TryGetComponent<Rigidbody>(out var body) || body.isKinematic) return;
            body.angularVelocity = Righting(body.rotation, uprightAxis, body.angularVelocity, Time.fixedDeltaTime);
        }

        // turn the axis back up over a few steps and leave the spin around it alone.
        internal static Vector3 Righting(Quaternion rotation, Vector3 axis, Vector3 spin, float dt)
        {
            Vector3 up = rotation * axis, tip = Vector3.Cross(up, Vector3.up);
            float angle = Mathf.Atan2(tip.magnitude, Vector3.Dot(up, Vector3.up));
            // exactly upside down there's no shortest way round, so pick one.
            if (tip.sqrMagnitude < 1e-8f) tip = angle > 1f ? Vector3.right : Vector3.zero;
            return tip.normalized * (angle * .25f / dt) + Vector3.Project(spin, Vector3.up);
        }

        private void OnDestroy() => noCollide?.Dispose();

        public void OnGPhysSerializeView(Dictionary<string, object> data) => data[Key] = Write();

        public void OnGPhysDeserializeView(Dictionary<string, object> data) { }

        internal static void Receive(GameObject obj, Dictionary<string, object> data)
        {
            if (data.TryGetValue(Key, out var value) && value is string text && text.Length <= 1024) Of(obj).Read(text);
        }

        // no ; : or [/] in here, the update packet is already using those.
        internal string Write() => string.Join("|", (GravityOff ? "g" : "") + (CollisionsOff ? "c" : "") + (Upright ? "u" : ""),
            Size.ToString("R", CultureInfo.InvariantCulture), doused.ToString(CultureInfo.InvariantCulture), Uri.EscapeDataString(skin),
            string.Join(",", flippedGroups.OrderBy(g => g, StringComparer.Ordinal).Select(Uri.EscapeDataString)));

        internal void Read(string text)
        {
            if (text == Write()) return;
            var f = text.Split('|');
            if (f.Length != 5 || !float.TryParse(f[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float size) || !float.IsFinite(size) ||
                !int.TryParse(f[2], NumberStyles.None, CultureInfo.InvariantCulture, out int douses)) return;
            if (GravityOff != f[0].Contains('g')) SetGravity(GravityOff);
            SetCollisions(!f[0].Contains('c'));
            if (Upright != f[0].Contains('u')) SetUpright(!Upright);
            size = Mathf.Clamp(size, MinScale, MaxScale);
            if (!Mathf.Approximately(size, Size)) Resize(size / Size);
            if (douses != doused)
            {
                doused = douses;
                PutOut(gameObject);
            }
            string newSkin = Uri.UnescapeDataString(f[3]);
            if (newSkin.Length != 0 && newSkin != skin) SetSkin(newSkin);
            var wanted = new HashSet<string>(f[4].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString));
            foreach (string group in flippedGroups.Union(wanted).ToArray())
                if (flippedGroups.Contains(group) != wanted.Contains(group)) FlipGroup(group);
        }
    }

    // COLLISION_GROUP_WORLD: it lands on the ground and goes through everything else.
    internal sealed class NoCollide : IDisposable
    {
        // something npcs outside modded lobbies already use so you can't climb them.
        private const int PassThroughLayer = 18;

        // physics asks from its own threads, so this only ever gets swapped for a new one.
        private static volatile HashSet<int> ghosts = new();
        private static bool listening;

        private readonly List<(Collider collider, int layer, LayerMask include, bool modifiable)> before = new();

        internal NoCollide(GameObject obj)
        {
            if (!listening)
            {
                listening = true;
                Physics.ContactModifyEvent += Skip;
                Physics.ContactModifyEventCCD += Skip;
            }
            LayerMask world = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
            var next = new HashSet<int>(ghosts);
            foreach (var c in obj.GetComponentsInChildren<Collider>(true))
            {
                before.Add((c, c.gameObject.layer, c.includeLayers, c.hasModifiableContacts));
                next.Add(c.GetInstanceID());
                c.includeLayers |= world;
                c.hasModifiableContacts = true;
            }
            foreach (var (c, _, _, _) in before) c.gameObject.layer = PassThroughLayer;
            ghosts = next;
        }

        public void Dispose()
        {
            var next = new HashSet<int>(ghosts);
            foreach (var (c, layer, include, modifiable) in before)
            {
                if (ReferenceEquals(c, null)) continue;
                next.Remove(c.GetInstanceID());
                if (!c) continue;
                c.gameObject.layer = layer;
                c.includeLayers = include;
                c.hasModifiableContacts = modifiable;
            }
            ghosts = next;
            before.Clear();
        }

        // the world is whatever hasn't got a rigidbody.
        private static void Skip(PhysicsScene scene, Unity.Collections.NativeArray<ModifiableContactPair> pairs)
        {
            var mine = ghosts;
            for (int i = 0; i < pairs.Length; i++)
            {
                var pair = pairs[i];
                bool a = mine.Contains(pair.colliderInstanceID), b = mine.Contains(pair.otherColliderInstanceID);
                if (!(a && pair.otherBodyInstanceID != 0) && !(b && pair.bodyInstanceID != 0)) continue;
                for (int c = 0; c < pair.contactCount; c++) pair.IgnoreContact(c);
            }
        }
    }
}
