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
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Maps.Source;
using UnityEngine;

namespace GPhys.Types.Objects
{
    // weapon_crowbar.cpp and basebludgeonweapon.cpp from the source sdk. same names so they can be read side by side.
    // in vr there's no button, your arm does the swinging and only the hooked end counts.
    public sealed class Crowbar : MonoBehaviour
    {
        private const float HU = .019f;
        private const float CROWBAR_RANGE = 75f * HU;
        private const float CROWBAR_REFIRE = .4f;
        private const float BLUDGEON_HULL_DIM = 16f * HU;
        private const float FacingDot = .70721f;
        // CalculateMeleeDamageForce: enough to push a 75kg man 4 in/sec per point of damage.
        private const float ManMass = 75f, ForcePerDamage = ManMass * 4f * HU;

        internal static readonly GConsole.ConVar phys_pushscale = new("phys_pushscale", "1", "How hard fists and crowbars push things");
        internal static readonly GConsole.ConVar sk_plr_dmg_crowbar = new("sk_plr_dmg_crowbar", "10", "How much a whack with the crowbar hurts");

        public AudioSource audioSource;
        public bool wasInHandBefore = false;

        private static readonly RaycastHit[] hits = new RaycastHit[64];
        private GPhysHoldable holdable;
        private float nextPrimaryAttack;

        // for the player animations: goes up once a swing.
        internal int Swings { get; private set; }

        private void Awake()
        {
            if (!audioSource) audioSource = GetComponent<AudioSource>();
            if (!audioSource) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;
            audioSource.minDistance = 1.5f;
            audioSource.maxDistance = 25f;
            // nothing plays on it, and its idle turns the hook sideways.
            foreach (var idle in GetComponentsInChildren<Animator>(true)) idle.enabled = false;
        }

        // up out of the fist on the thumb side, leaning forward a bit, hook towards whatever's about to get hit.
        private const float Lean = 20f;
        private static readonly Vector3 Fist = new Vector3(.045f, .075f, 0f), Grip = new Vector3(0f, -.24f, 0f);

        private void OnEnable()
        {
            tracking = false;
            holdable = GetComponent<GPhysHoldable>();
            Transform hand = transform.parent;
            if (!holdable || !holdable.isHeld || !hand) return;
            RemovePhysics();
            transform.localRotation = Quaternion.Euler(-Lean, 0f, 0f) * Quaternion.LookRotation(Vector3.up, Vector3.forward);
            transform.position += hand.TransformPoint(Fist) - transform.TransformPoint(Grip);
        }

        // a held crowbar is only ever traces. one lying on the floor still gets to lie on the floor.
        private void RemovePhysics()
        {
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false;
                Destroy(c);
            }
            foreach (var body in GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.detectCollisions = false;
                Destroy(body);
            }
        }

        private bool Mine => holdable && holdable.isHeld && holdable.isMine &&
            (!TryGetComponent<NetworkedObject>(out var owner) || owner.isMine);

        private void Update()
        {
            if (!Mine) return;
            if (!wasInHandBefore)
            {
                Achievements.AchievementsManager.Instance?.UnlockAchievement("ach_resonance_breaker");
                wasInHandBefore = true;
            }
            // ItemPostFrame. SecondaryAttack is just a return.
            if (HEVSuit.IsDesktop && DesktopMouse.Attack && Time.time >= nextPrimaryAttack) Swing();
        }

        private void LateUpdate()
        {
            if (Mine && !HEVSuit.IsDesktop) VrSwing();
            else tracking = false;
        }

        internal void Swing()
        {
            var view = GorillaTagger.Instance && GorillaTagger.Instance.mainCamera ? GorillaTagger.Instance.mainCamera.transform : null;
            if (!view) return;
            Vector3 swingStart = view.position, forward = view.forward;
            Vector3 swingEnd = swingStart + forward * CROWBAR_RANGE;
            bool landed = TraceLine(swingStart, swingEnd, out var traceHit);
            // back off by hull "radius"
            if (!landed) landed = TraceHull(swingStart, forward, CROWBAR_RANGE - 1.732f * BLUDGEON_HULL_DIM, out traceHit);

            if (landed)
            {
                ViewPunch.Add(Random.Range(1f, 2f), Random.Range(-2f, -1f));
                Hit(traceHit, swingStart, forward);
            }
            else ImpactWater(swingStart, swingEnd);

            nextPrimaryAttack = Time.time + CROWBAR_REFIRE;
            StartSwing();
        }

        private void StartSwing()
        {
            Swings++;
            PlaySwing();
            PhysNetworking.SendWeaponAction(holdable, "swing");
        }

        private static bool TraceLine(Vector3 from, Vector3 to, out RaycastHit best)
        {
            Vector3 path = to - from;
            int n = Physics.RaycastNonAlloc(from, path.normalized, hits, path.magnitude, Layers, QueryTriggerInteraction.Collide);
            best = default;
            for (int i = 0; i < n; i++)
                if (Solid(hits[i].collider) && (!best.collider || hits[i].distance < best.distance)) best = hits[i];
            return best.collider;
        }

        private static bool TraceHull(Vector3 from, Vector3 forward, float reach, out RaycastHit best)
        {
            int n = Physics.BoxCastNonAlloc(from, Vector3.one * BLUDGEON_HULL_DIM, forward, hits, Quaternion.identity, reach, Layers, QueryTriggerInteraction.Collide);
            best = default;
            for (int i = 0; i < n; i++)
            {
                var hit = hits[i];
                if (!Solid(hit.collider) || best.collider && hit.distance >= best.distance) continue;
                // make sure they are sort of facing the guy at least. walls haven't got a middle, they get checked below.
                var entity = Entity(hit.collider);
                if (entity ? Vector3.Dot((entity.position - from).normalized, forward) < FacingDot : hit.distance <= 0f) continue;
                best = hit;
            }
            if (!best.collider) return false;
            bool world = !Entity(best.collider);
            if (best.distance <= 0f)
            {
                // started inside it, and unity says that happened at the middle of the map.
                best.point = best.collider is MeshCollider { convex: false } or TerrainCollider ? best.collider.ClosestPointOnBounds(from) : best.collider.ClosestPoint(from);
                best.normal = -forward;
            }
            ChooseIntersectionPoint(from, from + forward * (best.distance * 2f), ref best);
            return !world || Vector3.Dot((best.point - from).normalized, forward) >= FacingDot;
        }

        private static void ChooseIntersectionPoint(Vector3 from, Vector3 hullEnd, ref RaycastHit hitTrace)
        {
            if (TraceLine(from, hullEnd, out var middle))
            {
                hitTrace = middle;
                return;
            }
            float distance = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f) * BLUDGEON_HULL_DIM;
                if (!TraceLine(from, hullEnd + corner, out var trace) || trace.distance >= distance) continue;
                hitTrace = trace;
                distance = trace.distance;
            }
        }

        private static int Layers => SourceCollision.Active ? Physics.AllLayers : Physics.DefaultRaycastLayers;

        // other players are triggers in this game.
        private static bool Solid(Collider c) => c && !IsMe(c.transform) && SourceCollision.Shot(c) && RetroPlayerTargets.IsAttackCollider(c);

        private static bool IsMe(Transform t)
        {
            var tagger = GorillaTagger.Instance;
            return GTPlayer.Instance && t.IsChildOf(GTPlayer.Instance.transform) ||
                tagger && (t.IsChildOf(tagger.transform) || tagger.offlineVRRig && t.IsChildOf(tagger.offlineVRRig.transform));
        }

        private static Transform Entity(Collider c)
        {
            var npc = c.GetComponentInParent<GNPC>();
            if (npc) return npc.transform;
            var rig = c.GetComponentInParent<VRRig>();
            if (rig) return rig.transform;
            return c.attachedRigidbody ? c.attachedRigidbody.transform : null;
        }

        private void Hit(in RaycastHit traceHit, Vector3 swingStart, Vector3 hitDirection)
        {
            var struck = traceHit.collider;
            var rig = struck.GetComponentInParent<VRRig>();
            var npc = struck.GetComponentInParent<GNPC>();
            if (!npc) npc = PhysNetworking.ResolvePossessionTarget(rig);
            bool bleeds = npc ? BulletDecals.CanBleed(npc) : rig;
            var surface = bleeds ? ImpactSoundManager.SurfaceType.Flesh : BulletDecals.GetSurface(struck);
            bool metal = !bleeds && (npc || surface == ImpactSoundManager.SurfaceType.Metal || IsMetal(struck));

            // before the damage, the thing might not be there after it.
            if (!ImpactWater(swingStart, traceHit.point)) ImpactEffect(traceHit, hitDirection, npc, bleeds, metal, surface);
            SourceEntityIO.WeaponNoise(traceHit.point, transform, true);

            float damage = sk_plr_dmg_crowbar.GetFloat();
            Vector3 force = hitDirection * (damage * ForcePerDamage * phys_pushscale.GetFloat());
            var body = traceHit.rigidbody;
            if (body && !body.isKinematic) body.AddForceAtPosition(force, traceHit.point, ForceMode.Impulse);

            SourceEntityIO.WeaponHit(struck, damage, traceHit.point, transform);
            if (GoldSrcActor.ApplyHit(struck, damage, gameObject)) return;
            if (npc) Hurt(npc, damage, force, traceHit, hitDirection);
            else if (rig) PhysNetworking.DamagePlayerFromShot(null, transform, rig, damage);
            else
            {
                var explosive = struck.GetComponentInParent<ExplosiveObject>();
                if (explosive) explosive.TryExplode();
            }
        }

        private static void Hurt(GNPC npc, float damage, Vector3 force, in RaycastHit tr, Vector3 direction)
        {
            if (npc.IsDead) return;
            Vector3 point = tr.point, velocity = force / ManMass;
            System.Action<GameObject> fling = ragdoll => Ragdoll.ApplyHitImpulse(ragdoll, velocity, point);
            npc.RagdollClaim += fling;
            // DMG_CLUB. these two don't get a second chance.
            if (npc is Headcrab headcrab) headcrab.TakeClubDamage(damage);
            else if (npc is Barnacle barnacle) barnacle.TakeDamageClub(damage);
            else npc.TakeDamage(Headshots.Scale(npc, damage, point, direction, false), GTHealth.DamageType.Normal, point, tr.normal, LocalNickname());
            if (npc && !npc.IsDead) npc.RagdollClaim -= fling;
        }

        private void ImpactEffect(in RaycastHit traceHit, Vector3 direction, GNPC npc, bool bleeds, bool metal, ImpactSoundManager.SurfaceType surface)
        {
            DecalSystem.CreateBulletHole(traceHit, direction);
            if (bleeds)
            {
                if (npc) npc.OnBleedEffect(traceHit.point);
                else BloodSystem.SplashBlood(traceHit.point);
            }
            var clip = ImpactSoundManager.Instance ? ImpactSoundManager.Instance.GetRandomSound(metal ? ImpactSoundManager.SurfaceType.Metal : surface, ImpactSoundManager.ImpactType.ImpactBullet) : null;
            if (clip) ComponentExtensions.PlayClipAtPoint(clip, traceHit.point);
            if (!metal) return;
            SpawnRic(traceHit.point, Quaternion.LookRotation(traceHit.normal));
            PhysNetworking.SendWeaponAction(holdable, "swingric", Networking.WeaponNetworkMessage.FormatVector(traceHit.point));
        }

        private static bool IsMetal(Collider c) => c.sharedMaterial && c.sharedMaterial.name.ToLowerInvariant().Contains("metal");

        private static bool ImpactWater(Vector3 start, Vector3 end)
        {
            var volumes = Plugin.Instance ? Plugin.Instance.allWaterVolumes : null;
            if (volumes == null) return false;
            foreach (var volume in volumes)
            {
                if (!volume || !volume.water || !volume.water.TryGetComponent<Collider>(out var c)) continue;
                var bounds = c.bounds;
                if (bounds.Contains(start) || !bounds.Contains(end)) continue;
                if (start.y > bounds.max.y)
                    WaterEffects.Splash(Vector3.Lerp(start, end, Mathf.InverseLerp(start.y, end.y, bounds.max.y)), 8f);
                return true;
            }
            return false;
        }

        private void PlaySwing()
        {
            var clip = GSounds.Get("iceaxe_swing1");
            if (!clip) clip = GSounds.Get("machete_slash");
            if (!clip) return;
            audioSource.pitch = Random.Range(.95f, 1f);
            audioSource.PlayOneShot(clip, .55f);
        }

        internal void ReplaySwing() => PlaySwing();

        internal void ReplayRic(string payload)
        {
            if (!Networking.WeaponNetworkMessage.TryReadVector(payload, out var point)) return;
            Vector3 back = transform.position - point;
            if (back.sqrMagnitude < 9f) SpawnRic(point, Quaternion.LookRotation(back.sqrMagnitude > .0001f ? back : Vector3.up));
        }

        // the last bit of the bar and then along the hook, measured off vr_crowbar.
        private static readonly Vector3[] Tip = { new(0f, .23f, 0f), new(0f, .3f, 0f), new(0f, .34f, .04f), new(0f, .31f, .1f) };
        private const float TipRadius = .022f;
        private const float VrHitSpeed = 2.2f, VrSwooshSpeed = 4f, VrRestSpeed = 1.2f, VrRefire = .2f;
        // faster than that and it was the tracking, further than that and it was a teleport.
        private const float VrGlitchSpeed = 40f, VrJump = 1.5f;

        private readonly Vector3[] lastTip = new Vector3[4];
        private bool tracking, spent, swooshed;
        private Vector3 lastHand, tipVelocity, spentDirection;
        private Quaternion lastTurn;

        private void VrSwing()
        {
            var player = GTPlayer.Instance;
            if (!player || Time.deltaTime <= 0f) return;
            bool left = holdable.InLeftHand;
            // the real hand, seen from the body. running past a wall with it isn't swinging it.
            var hand = left ? player.LeftHand.controllerTransform : player.RightHand.controllerTransform;
            if (!hand) hand = transform.parent;
            if (!hand) return;
            Vector3 at = player.transform.InverseTransformPoint(hand.position);
            Quaternion turn = Quaternion.Inverse(player.transform.rotation) * hand.rotation;
            Vector3 reach = transform.TransformPoint(Tip[2]) - transform.parent.position;

            bool usable = tracking;
            if (usable)
            {
                (turn * Quaternion.Inverse(lastTurn)).ToAngleAxis(out float angle, out var axis);
                if (angle > 180f) angle -= 360f;
                Vector3 spin = Mathf.Abs(angle) < .01f ? Vector3.zero : player.transform.TransformDirection(axis) * (angle * Mathf.Deg2Rad);
                Vector3 moved = player.transform.TransformVector(at - lastHand) + Vector3.Cross(spin, reach);
                Vector3 velocity = moved / Time.deltaTime;
                usable = velocity.magnitude < VrGlitchSpeed && (transform.TransformPoint(Tip[2]) - lastTip[2]).magnitude < VrJump;
                tipVelocity = usable ? Vector3.Lerp(tipVelocity, velocity, .5f) : Vector3.zero;
            }
            else
            {
                tipVelocity = Vector3.zero;
                spent = swooshed = false;
            }
            lastHand = at;
            lastTurn = turn;
            tracking = true;

            float speed = tipVelocity.magnitude;
            // one swing is one hit. stop or go back the other way to get another.
            if (speed < VrRestSpeed) spent = swooshed = false;
            else if (spent && Vector3.Dot(tipVelocity, spentDirection) < 0f) spent = swooshed = false;

            if (usable && !swooshed && speed >= VrSwooshSpeed)
            {
                swooshed = true;
                StartSwing();
                GorillaTagger.Instance?.StartVibration(left, .15f, .05f);
            }
            if (usable && !spent && speed >= VrHitSpeed && Time.time >= nextPrimaryAttack && TraceTip(tipVelocity / speed, out var hit))
            {
                spent = true;
                spentDirection = tipVelocity;
                nextPrimaryAttack = Time.time + VrRefire;
                Hit(hit, hit.point - tipVelocity / speed * .1f, tipVelocity / speed);
                GorillaTagger.Instance?.StartVibration(left, Mathf.Clamp(speed / 8f, .4f, 1f), .08f);
            }
            for (int i = 0; i < Tip.Length; i++) lastTip[i] = transform.TransformPoint(Tip[i]);
        }

        // where the hook went since last frame. whatever it was already inside of doesn't count, that's just resting on it.
        private bool TraceTip(Vector3 direction, out RaycastHit best)
        {
            best = default;
            float nearest = float.MaxValue;
            for (int i = 0; i < Tip.Length; i++)
            {
                Vector3 path = transform.TransformPoint(Tip[i]) - lastTip[i];
                float length = path.magnitude;
                if (length < .0001f) continue;
                int n = Physics.SphereCastNonAlloc(lastTip[i], TipRadius, path / length, hits, length, Layers, QueryTriggerInteraction.Collide);
                for (int j = 0; j < n; j++)
                {
                    var hit = hits[j];
                    float along = hit.distance / length;
                    // sliding it along the floor isn't hitting the floor.
                    if (hit.distance <= 0f || along >= nearest || !Solid(hit.collider) || !Entity(hit.collider) && Vector3.Dot(direction, hit.normal) > -.3f) continue;
                    best = hit;
                    nearest = along;
                }
            }
            return best.collider;
        }
    }

    // CBasePlayer::ViewPunch and DecayPunchAngle. HEVSuit adds it to the mouse, and it always puts back what it took.
    internal static class ViewPunch
    {
        private const float PUNCH_DAMPING = 9f, PUNCH_SPRING_CONSTANT = 65f, Tick = .015f;
        private static Vector2 angle, velocity, given;
        private static float owed, lastStep;

        // pitch down and yaw left, like a QAngle.
        internal static void Add(float pitch, float yaw)
        {
            // nobody's looking around right now, don't save the kicks up for when they do.
            if (Time.time - lastStep > .25f) velocity = Vector2.zero;
            velocity += new Vector2(pitch, yaw) * 20f;
        }

        // how far to turn this frame, x right and y up like the mouse.
        internal static Vector2 Step(float seconds)
        {
            lastStep = Time.time;
            owed = Mathf.Min(owed + seconds, .25f);
            for (; owed >= Tick; owed -= Tick)
            {
                if (angle.sqrMagnitude <= .001f && velocity.sqrMagnitude <= .001f)
                {
                    angle = velocity = Vector2.zero;
                    continue;
                }
                angle += velocity * Tick;
                velocity *= 1f - PUNCH_DAMPING * Tick;
                velocity -= angle * (PUNCH_SPRING_CONSTANT * Tick);
            }
            Vector2 change = angle - given;
            given = angle;
            return new Vector2(-change.y, -change.x);
        }
    }
}
