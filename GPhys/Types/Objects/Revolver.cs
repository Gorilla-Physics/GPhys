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

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace GPhys.Types.Objects
{
    public class Revolver : HLVRWeaponBase
    {
        private enum Round { Empty, Live, Spent }

        private static AudioClip[] _ShotClips;
        private static AudioClip[] ShotClips => _ShotClips ??= new AudioClip[]
        {
            GSounds.Get("357_fire2"), GSounds.Get("357_fire3"),
        };

        private readonly Round[] chambers = { Round.Live, Round.Live, Round.Live, Round.Live, Round.Live, Round.Live };
        private readonly Transform[] bulletBones = new Transform[6];
        private readonly Vector3[] bulletScales = new Vector3[6];
        private Transform shellsBone;
        private Vector3 shellsScale;
        private int hammer;
        private bool open;
        private bool triggerWasDown;
        private float openedAt, flickedAt = -1f;
        private float roll;
        private Quaternion lastRotation;
        private bool hasLastRotation;
        private Mesh[] roundMeshes;
        private Material[] roundMaterials;
        private const float FlickRate = 8f;

        public override HLVRAmmoKind PocketKind => HLVRAmmoKind.Magnum;
        protected override Vector3 GunMove => new Vector3(-4.7f, -4.9f, -1.6f);
        protected override Vector3 GunTurn => new Vector3(15.2f, 0f, 0f);
        protected override HandRest SupportRest => new HandRest(GripStyle.Cup, null, new Vector3(.031f, -.014f, -.002f), new FingerCurl(1f, .75f, .576f));
        protected override int ClipSize => 6;
        protected override int StartingReserve => 12;
        protected override string PocketPartName => "Bullets";
        protected override string[] PocketGrabSounds => new[] { "357_AmmoGrab_DAv01" };
        protected override float SocketRadius => .08f;

        protected override int LoadedRounds
        {
            get
            {
                int n = 0;
                foreach (var c in chambers) if (c == Round.Live) n++;
                return n;
            }
        }

        private void Start()
        {
            CacheParts();
            for (int i = 0; i < 6; i++)
            {
                bulletBones[i] = FindDeep(transform, $"v_357.bullet00{i + 1}");
                if (bulletBones[i]) bulletScales[i] = bulletBones[i].localScale;
            }
            shellsBone = FindDeep(transform, "v_357.shells");
            if (shellsBone) shellsScale = shellsBone.localScale;
            fireCooldown = 0.5f;
            damage = 40f;
            if (shootSounds == null || shootSounds.Length == 0) shootSounds = ShotClips;
            if (emptyClickSounds == null || emptyClickSounds.Length == 0)
                emptyClickSounds = new[] { GSounds.Get("357_cock1") };
            PlayState("idle");
        }

        private void Update()
        {
            if (!HeldByMe())
            {
                triggerWasDown = false;
                return;
            }
            if (!canShoot && Time.time - lastShotTime >= fireCooldown) canShoot = true;
            HandleReloadInput();
            TrackRoll();

            bool settled = Time.time - flickedAt > .3f;
            if (InVR && !open && settled && roll > FlickRate)
            {
                flickedAt = Time.time;
                OnReleaseButton();
            }
            else if (InVR && open && settled && Time.time - openedAt > .3f && roll < -FlickRate)
            {
                flickedAt = Time.time;
                Close(true);
            }
            if (InVR && open && Vector3.Dot(AimForward.normalized, Vector3.up) > .7f) Dump();

            bool trigger = TriggerHeld(false);
            if (trigger && !triggerWasDown && canShoot)
            {
                if (open) PlayState("open_dryfire");
                else Shoot(false);
            }
            triggerWasDown = trigger;
        }

        public override void Shoot(bool leftHand)
        {
            if (open || !canShoot) return;
            canShoot = false;
            lastShotTime = Time.time;
            int i = hammer;
            hammer = (hammer + 1) % 6;
            if (chambers[i] != Round.Live)
            {
                PlayRandomClip(emptyClickSounds);
                PlayState("dryfire");
                return;
            }
            chambers[i] = Round.Spent;
            GPhys.PhysNetwork.PhysNetworking.SendWeaponAction(devHoldable, "shoot");
            VibrationManager.GunshotVibration(leftHand);
            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("357", "recoil");
            PlayState("fire");
            PlayNetworkShotEffects();
            FireScent();
            FireBullet(BulletType.Pistol, leftHand);
        }

        internal override void PlayNetworkShotEffects()
        {
            shootEffect?.Play();
            MuzzleFlash(HL2FXLibrary.PlayerMuzzle.Magnum357);
            PlayRandomClip(shootSounds);
        }

        protected override void OnReleaseButton()
        {
            if (open)
            {
                Close(false);
                return;
            }
            open = true;
            openedAt = Time.time;
            Step("open");
            if (!InVR) Dump();
        }

        private void TrackRoll()
        {
            Quaternion now = transform.rotation;
            if (hasLastRotation && Time.deltaTime > 1e-4f)
            {
                (now * Quaternion.Inverse(lastRotation)).ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180f) angle -= 360f;
                float rate = float.IsNaN(axis.x) ? 0f : Vector3.Dot(axis, AimForward.normalized) * angle * Mathf.Deg2Rad / Time.deltaTime;
                roll = Mathf.Lerp(roll, -rate * CylinderSide(), .5f);
            }
            lastRotation = now;
            hasLastRotation = true;
        }

        private float CylinderSide()
        {
            Vector3 f = AimForward.normalized, r = Vector3.Cross(AimUp.normalized, f);
            return Vector3.Dot(SocketPosition - transform.position, r) >= 0f ? 1f : -1f;
        }

        private void Dump()
        {
            bool any = false;
            var dropped = new bool[6];
            for (int i = 0; i < 6; i++)
            {
                if (chambers[i] == Round.Empty) continue;
                chambers[i] = Round.Empty;
                dropped[i] = true;
                any = true;
            }
            if (!any) return;
            DropRounds(dropped);
            Step("dump");
        }

        private void DropRounds(bool[] which)
        {
            if (!BuildRoundMeshes()) return;
            Vector3 gunVelocity = GorillaLocomotion.GTPlayer.Instance ? GorillaLocomotion.GTPlayer.Instance.RigidbodyVelocity : Vector3.zero;
            var gunColliders = GetComponentsInChildren<Collider>();
            for (int i = 0; i < 6; i++)
            {
                if (!which[i] || roundMeshes[i] == null || !bulletBones[i]) continue;
                var go = new GameObject("357_Round");
                var mesh = roundMeshes[i];
                go.transform.SetPositionAndRotation(bulletBones[i].position, transform.rotation);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = roundMaterials;
                var box = go.AddComponent<BoxCollider>();
                box.center = mesh.bounds.center;
                box.size = Vector3.Max(mesh.bounds.size, Vector3.one * .006f);
                foreach (var c in gunColliders) if (c) Physics.IgnoreCollision(box, c);
                var body = go.AddComponent<Rigidbody>();
                body.mass = .015f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.velocity = gunVelocity - AimForward.normalized * .35f + Random.insideUnitSphere * .15f;
                body.angularVelocity = Random.insideUnitSphere * 8f;
                Destroy(go, 30f);
            }
        }

        private bool BuildRoundMeshes()
        {
            if (roundMeshes != null) return true;
            SkinnedMeshRenderer bullets = null;
            foreach (var sk in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (sk.name == PocketPartName) bullets = sk;
            if (!bullets || !bullets.sharedMesh) return false;
            var saved = new Vector3[6];
            for (int i = 0; i < 6; i++)
                if (bulletBones[i])
                {
                    saved[i] = bulletBones[i].localScale;
                    bulletBones[i].localScale = bulletScales[i];
                }
            var baked = new Mesh();
            bullets.BakeMesh(baked, true);
            for (int i = 0; i < 6; i++) if (bulletBones[i]) bulletBones[i].localScale = saved[i];

            var verts = baked.vertices;
            var normals = baked.normals;
            var uvs = baked.uv;
            var world = new Vector3[verts.Length];
            for (int v = 0; v < verts.Length; v++) world[v] = bullets.transform.position + bullets.transform.rotation * verts[v];
            var tris = baked.triangles;
            var weld = new Dictionary<Vector3Int, int>();
            var root = new int[verts.Length];
            for (int v = 0; v < verts.Length; v++)
            {
                var key = Vector3Int.RoundToInt(world[v] * 2000f);
                if (!weld.TryGetValue(key, out int first)) weld[key] = first = v;
                root[v] = first;
            }
            int Find(int v) { while (root[v] != v) v = root[v] = root[root[v]]; return v; }
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = Find(tris[t]), b = Find(tris[t + 1]), c = Find(tris[t + 2]);
                root[b] = a;
                root[Find(c)] = a;
            }
            var pieces = new Dictionary<int, List<int>>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                int piece = Find(tris[t]);
                if (!pieces.TryGetValue(piece, out var list)) pieces[piece] = list = new List<int>();
                list.Add(tris[t]); list.Add(tris[t + 1]); list.Add(tris[t + 2]);
            }
            Quaternion intoGun = Quaternion.Inverse(transform.rotation);
            var pieceList = new List<List<int>>(pieces.Values);
            var boxes = new List<Bounds>();
            foreach (var piece in pieceList)
            {
                var box = new Bounds(intoGun * world[piece[0]], Vector3.zero);
                foreach (int index in piece) box.Encapsulate(intoGun * world[index]);
                box.Expand(.001f);
                boxes.Add(box);
            }
            var group = new int[pieceList.Count];
            for (int i = 0; i < group.Length; i++) group[i] = i;
            int Group(int i) { while (group[i] != i) i = group[i] = group[group[i]]; return i; }
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                    if (boxes[i].Intersects(boxes[j])) group[Group(j)] = Group(i);
            var rounds = new Dictionary<int, List<int>>();
            for (int i = 0; i < pieceList.Count; i++)
            {
                int g = Group(i);
                if (!rounds.TryGetValue(g, out var list)) rounds[g] = list = new List<int>();
                list.AddRange(pieceList[i]);
            }
            var lists = new List<int>[6];
            var taken = new HashSet<List<int>>();
            for (int i = 0; i < 6; i++)
            {
                lists[i] = new List<int>();
                if (!bulletBones[i]) continue;
                List<int> best = null;
                float bestD = float.MaxValue;
                foreach (var round in rounds.Values)
                {
                    if (taken.Contains(round)) continue;
                    Vector3 c = Vector3.zero;
                    foreach (int index in round) c += world[index];
                    float d = (bulletBones[i].position - c / round.Count).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = round; }
                }
                if (best == null) continue;
                taken.Add(best);
                lists[i] = best;
            }
            Quaternion toGun = Quaternion.Inverse(transform.rotation);
            roundMeshes = new Mesh[6];
            for (int i = 0; i < 6; i++)
            {
                if (lists[i].Count == 0 || !bulletBones[i]) continue;
                var map = new Dictionary<int, int>();
                var mv = new List<Vector3>();
                var mn = new List<Vector3>();
                var mu = new List<Vector2>();
                var mt = new List<int>();
                foreach (int index in lists[i])
                {
                    if (!map.TryGetValue(index, out int at))
                    {
                        at = mv.Count;
                        map[index] = at;
                        mv.Add(toGun * (world[index] - bulletBones[i].position));
                        mn.Add(normals.Length > index ? toGun * (bullets.transform.rotation * normals[index]) : Vector3.up);
                        mu.Add(uvs.Length > index ? uvs[index] : Vector2.zero);
                    }
                    mt.Add(at);
                }
                Vector3 bore = (toGun * AimForward).normalized;
                Vector3 middle = Vector3.zero;
                foreach (var p in mv) middle += p;
                middle /= Mathf.Max(1, mv.Count);
                float rear = float.MaxValue, front = float.MinValue, width = 0f;
                foreach (var p in mv)
                {
                    float a = Vector3.Dot(p, bore);
                    rear = Mathf.Min(rear, a);
                    front = Mathf.Max(front, a);
                    width = Mathf.Max(width, Vector3.ProjectOnPlane(p - middle, bore).magnitude);
                }
                float length = front - rear;
                if (length > 1e-4f && width > 1e-4f)
                {
                    float stretch = Mathf.Max(1f, 4.2f * 2f * width / length);
                    for (int k = 0; k < mv.Count; k++)
                    {
                        float a = Vector3.Dot(mv[k], bore);
                        mv[k] += bore * ((a - rear) * (stretch - 1f));
                    }
                }
                var mesh = new Mesh { name = "357_Round" + i };
                mesh.SetVertices(mv);
                mesh.SetNormals(mn);
                mesh.SetUVs(0, mu);
                mesh.SetTriangles(mt, 0);
                mesh.RecalculateBounds();
                roundMeshes[i] = mesh;
            }
            Destroy(baked);
            Mesh any = null;
            foreach (var m in roundMeshes) if (m) any = m;
            for (int i = 0; i < 6; i++) if (!roundMeshes[i]) roundMeshes[i] = any;
            roundMaterials = new[] { bullets.sharedMaterial };
            return true;
        }

        private void Close(bool flicked)
        {
            if (!open) return;
            open = false;
            Step(flicked ? "flick" : "close");
        }

        protected override bool WantsQuickReload => open || LoadedRounds < ClipSize && Reserve > 0;

        protected override IEnumerator QuickReload()
        {
            if (!open)
            {
                KeepInHand(LoadedRounds);
                OnReleaseButton();
                yield return new WaitForSeconds(.5f);
            }
            int room = -LeftInHand;
            foreach (var c in chambers) if (c == Round.Empty) room++;
            if (room > 0 && Reserve > 0) TakeInHand(room);
            yield return new WaitForSeconds(.45f);
            LoadFromHand();
            yield return new WaitForSeconds(.3f);
            Close(false);
        }

        protected override bool CanAccept()
        {
            if (!open) return false;
            foreach (var c in chambers) if (c == Round.Empty) return true;
            return false;
        }

        protected override bool Accept(ref int rounds)
        {
            bool any = false;
            for (int i = 0; i < 6 && rounds > 0; i++)
            {
                if (chambers[i] != Round.Empty) continue;
                chambers[i] = Round.Live;
                rounds--;
                any = true;
            }
            if (any) Step("load");
            return any;
        }

        protected override void ApplyStep(string step)
        {
            switch (step)
            {
                case "open": PlaySound("357_CylinderRelease_DAv01"); PlayState("idle_open"); break;
                case "dump":
                    PlaySound("357_reload4");
                    PlayState("shell_eject");
                    if (devHoldable != null && !devHoldable.isMine) DropRounds(new[] { true, true, true, true, true, true });
                    break;
                case "load": PlaySound("357_reload3"); break;
                case "close": PlaySound("357_AmmoInsert+CylinderClose_DAv01"); PlayState("cyl_close"); break;
                case "flick":
                    PlaySound("357_AmmoInsert+CylinderClose_DAv01");
                    PlaySound("357_spin1");
                    PlayState("cyl_close");
                    break;
            }
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (devHoldable != null && !devHoldable.isMine) return;
            bool anyRound = false;
            for (int i = 0; i < 6; i++)
            {
                if (bulletBones[i]) bulletBones[i].localScale = chambers[i] == Round.Empty ? Vector3.zero : bulletScales[i];
                anyRound |= chambers[i] != Round.Empty;
            }
            if (shellsBone) shellsBone.localScale = anyRound ? shellsScale : Vector3.zero;
        }
    }
}
