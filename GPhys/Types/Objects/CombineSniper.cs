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
using System.Collections;
using System.Collections.Generic;
using GPhys.PhysNetwork;
using GPhys.Types.Studio;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    // hl2/proto_sniper.cpp for the sandbox. SourceSniperIO is the same guy with a map telling him what to do.
    // he stays where you put him and only a bang or a fire right next to him does anything.
    public sealed class CombineSniper : GActor
    {
        private const float Range = SniperRound.Range, Subsequent = .4f, FasterPeriod = 3f, Frustration = 1f, NoShotPaint = .7f;
        private const float InflictorDistance = 180f * HU, DecoyRadius = 256f, ViewCone = .2f;
        private const float PaintSendInterval = .1f, ReplicaLaserHold = .35f;
        private const string Hand = "ValveBiped.Bip01_R_Hand", Rifle = "cit_prop_w_combine_sniper", Attacker = "Combine Sniper";
        private static readonly string[] DangerLines = { "npc_metropolice_vo_shit", "npc_metropolice_vo_lookout", "npc_metropolice_vo_watchit" };

        public static GConsole.ConVar sk_npc_dmg_sniper_round = new("sk_npc_dmg_sniper_round", "100", "sniper bullet damage to npcs");
        public static GConsole.ConVar sk_plr_dmg_sniper_round = new("sk_plr_dmg_sniper_round", "20", "sniper bullet damage to players");

        private readonly SniperLaser laser = new();
        private readonly Collider[] nearby = new Collider[50];
        private readonly HashSet<ScentManager.Scent> heardScents = new();
        private IEnumerator plan;
        private Func<bool> interrupted;
        private Transform enemy, decoy, muzzle;
        private Vector3 cursor, paintStart, decoyAt, frustratedAt, lastKnown, replicaCursor;
        private float waitUntil, lastFired, lastSeen, lastAttackedPlayer = -100f, missedAt = -100f, nextLook, nextPaintSend, replicaLaserUntil;
        private float homeYaw, settledYaw, fallSpeed;
        private Vector3 settledAt;
        private bool painting, loaded = true, sees, canAttack, noShot, canDecoy, frustrated, heard, heardDanger;
        private bool newEnemy, enemyDied, killedPlayer, playerWasAlive = true, placed;

        public override string NpcClass => "Combine";
        public override string FaceName => "CombineSoldierFace";
        public override string LibraryName => "CombineSoldierAnims";
        protected override float HullRadius => 16f * HU;
        protected override float HullHeight => 64f * HU;
        protected override string IdleActivity => "ACT_RANGE_AIM_AR2_LOW";
        protected override string AppearanceToken => "app-sniper";
        protected override Transform ScriptEnemy => enemy;

        public Transform Enemy => enemy;
        public bool Loaded => loaded;
        public bool Aiming => painting;
        public int ShotsFired { get; private set; }
        internal Vector3 Cursor => cursor;
        internal Transform Muzzle => muzzle;

        public override Vector3 EyePosition() => transform.position + Vector3.up * (60f * HU);
        internal Vector3 BulletOrigin => transform.position + Vector3.up * (32f * HU) + transform.forward * (20f * HU);
        private Vector3 LaserStart => muzzle ? muzzle.position : BulletOrigin;
        private Vector3 Home => Quaternion.Euler(0f, homeYaw, 0f) * Vector3.forward;
        private bool Waited => Time.time >= waitUntil;

        protected override void InitializeGNPC()
        {
            maxHealth = 10f;
            isCombine = true;
            isDangerous = true;
            yawSpeed = 60f;
            if (!IsNetworkReplica && GroundBelow(3f, out float floor)) transform.position = new Vector3(transform.position.x, floor, transform.position.z);
            StandAt = transform.position;
            homeYaw = settledYaw = transform.eulerAngles.y;
            settledAt = transform.position;
            base.InitializeGNPC();
            currentHealth = maxHealth;
            cursor = BulletOrigin + transform.forward * (1024f * HU);
            placed = true;
        }

        protected override void OnBodyBuilt()
        {
            base.OnBodyBuilt();
            var hand = Actor.Rig.Bone(Hand);
            var asset = StudioAssets.Face(Rifle);
            if (!hand || asset == null)
            {
                Log.Warn("The sniper has no rifle. Is the gphys bundle old?");
                return;
            }
            var rig = asset.Build(hand);
            var bind = asset.Bones[0].bindPose;
            rig.transform.SetLocalPositionAndRotation(bind.GetColumn(3), bind.rotation);
            foreach (var renderer in rig.Renderers) renderer.localBounds = renderer.sharedMesh.bounds;
            foreach (var child in rig.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = gameObject.layer;
            muzzle = rig.Bone("valvebiped.muzzle");
        }

        protected override void OnDestroy()
        {
            laser.Remove();
            base.OnDestroy();
        }

        private void OnDisable() => LaserOff();

        protected override void Think() { }

        protected override void Update()
        {
            if (placed && !IsNetworkReplica && !isDead) FollowHands();
            base.Update();
            settledAt = transform.position;
            settledYaw = transform.eulerAngles.y;
            if (isDead) return;
            if (IsNetworkReplica)
            {
                if (Time.time > replicaLaserUntil) laser.Hide();
                else
                {
                    cursor = Vector3.Lerp(cursor, replicaCursor, 1f - Mathf.Exp(-Time.deltaTime / .06f));
                    laser.Points(LaserStart, cursor);
                }
                return;
            }
            if (!Actor) return;
            if (NpcPossession.Controls(this))
            {
                PossessedUpdate();
                return;
            }
            if (!canThink)
            {
                if (plan != null) Scrap();
                return;
            }
            Decide();
            if (painting) FaceTowards(cursor);
            else FaceTowards(transform.position + Home);
            SetAim(painting ? cursor - BulletOrigin : transform.forward, painting);
        }

        // somebody picked him up or turned him around. he keeps watching wherever he's pointed now.
        private void FollowHands()
        {
            homeYaw += Mathf.DeltaAngle(settledYaw, transform.eulerAngles.y);
            bool moved = (transform.position - settledAt).sqrMagnitude > 1e-6f;
            if (moved) fallSpeed = 0f;
            else if (GroundBelow(200f, out float floor) && transform.position.y - floor > .02f)
            {
                fallSpeed += 600f * HU * Time.deltaTime;
                Vector3 at = transform.position;
                at.y = Mathf.Max(floor, at.y - fallSpeed * Time.deltaTime);
                transform.position = at;
            }
            else fallSpeed = 0f;
            StandAt = transform.position;
        }

        private bool GroundBelow(float distance, out float floor)
        {
            floor = 0f;
            var hit = Trace(transform.position + Vector3.up * .5f, Vector3.down, distance + .5f);
            if (!hit.collider || AGrunt.HitTarget(hit.collider)) return false;
            floor = hit.point.y;
            return true;
        }

        // --- damage. OnTakeDamage_Alive.

        private bool Hurts(ref float damage, GTHealth.DamageType type)
        {
            if (type is not (GTHealth.DamageType.Blast or GTHealth.DamageType.Burn)) return false;
            if (type == GTHealth.DamageType.Burn) damage = Mathf.Max(damage, currentHealth);
            return damage >= currentHealth;
        }

        public override bool CanTakeDamageOfType(GTHealth.DamageType type) => type == GTHealth.DamageType.Burn ||
            type == GTHealth.DamageType.Blast && !(ExplosionLibrary.LastBlast is var (at, frame) && frame == Time.frameCount &&
                Vector3.Distance(at, transform.position) > InflictorDistance);

        // no type means a fist or a crowbar.
        public override void TakeDamage(float damage) { }

        public override void TakeDamage(float damage, GTHealth.DamageType type)
        {
            if (Hurts(ref damage, type)) base.TakeDamage(damage, type);
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            if (Hurts(ref damage, type)) base.TakeDamage(damage, type, hitPoint, normalHit);
        }

        protected override void OnDie()
        {
            SetState(NpcState.Dead);
            Scrap();
            laser.Remove();
            SniperRound.Play("npc_sniper_die", EyePosition(), 1f, 1f, 2f, 60f);
            Vector3 forward = transform.forward;
            var body = BecomeRagdoll();
            Rigidbody heaviest = null;
            if (body && !fizzleWhenDead)
                foreach (var part in body.GetComponentsInChildren<Rigidbody>())
                    if (!heaviest || part.mass > heaviest.mass) heaviest = part;
            // out of the window you go.
            if (heaviest) heaviest.AddForce((forward * (Random.Range(500f, 700f) * 10f) + Vector3.up * 600f) * HU, ForceMode.Impulse);
            Destroy(gameObject, .05f);
        }

        // --- senses.

        private static bool IsPlayer(Transform target) => CombineTurrets.IsPlayer(target);

        private bool InCone(Transform target)
        {
            Vector3 to = Flat(EyeOf(target) - EyePosition());
            return to.sqrMagnitude < 1e-4f || Vector3.Dot(Home, to.normalized) > ViewCone;
        }

        // both of the player's eyes have to be in the open, peeking around a corner with one is allowed.
        private bool Sees(Transform target)
        {
            if (!InCone(target)) return false;
            if (!IsPlayer(target)) return ClearLine(EyePosition(), EyeOf(target), target) || CanSee(target);
            Vector3 eye = EyeOf(target), side = target.right * (.75f * HU);
            if (Mathf.Abs(transform.position.y - CombineTurrets.BodyTarget(target).y) > 120f * HU) eye += Vector3.down * (5f * HU);
            return ClearLine(EyePosition(), eye + side, target) && ClearLine(EyePosition(), eye - side, target);
        }

        private bool CleanShot(Transform target) => ClearLine(BulletOrigin, BodySpot(target), target) ||
            IsPlayer(target) && ClearLine(BulletOrigin, EyeOf(target), target);

        // aims for the head on zombies and the feet on small stuff.
        private Vector3 BodySpot(Transform target)
        {
            Vector3 spot = CombineTurrets.BodyTarget(target);
            if (IsPlayer(target)) return ClearLine(EyePosition(), spot, target) ? spot : EyeOf(target) + Vector3.up * HU;
            var npc = target.GetComponentInParent<Abstracts.GNPC>();
            switch (npc ? npc.NpcClass : null)
            {
                case "Xen-Headcrab": return target.position + Vector3.up * (4f * HU);
                case "Zombie": return Time.time - missedAt < 4f ? spot : npc.EyePosition();
                case "Xen-AntlionSpecies": return target.position + Vector3.up * (18f * HU);
                default: return npc is Crow or Pigeon or Seagull ? spot : spot + Vector3.up * (8f * HU);
            }
        }

        private Vector3 Lead(Transform target)
        {
            Vector3 spot = BodySpot(target), velocity = VelocityOf(target);
            if (IsPlayer(target)) velocity.y *= .25f;
            return spot + velocity * (Vector3.Distance(spot, BulletOrigin) / (SniperRound.Speed * HU));
        }

        private void Look()
        {
            if (enemy && !CombineTurrets.Hostile(this, enemy))
            {
                enemyDied = !CombineTurrets.IsAlive(enemy);
                enemy = null;
            }
            sees = enemy && Sees(enemy);
            if (!sees)
            {
                Transform best = null;
                float nearest = Mathf.Pow(4f * Range * HU, 2f);
                foreach (var target in CombineTurrets.Candidates(this).ToArray())
                {
                    if (!target || target == enemy || !CombineTurrets.Hostile(this, target)) continue;
                    float distance = (target.position - transform.position).sqrMagnitude;
                    if (distance >= nearest || !Sees(target) || !CleanShot(target)) continue;
                    nearest = distance;
                    best = target;
                }
                if (best)
                {
                    enemy = best;
                    newEnemy = sees = true;
                }
            }

            canAttack = canDecoy = frustrated = false;
            if (sees)
            {
                lastSeen = Time.time;
                lastKnown = enemy.position;
                noShot = !CleanShot(enemy);
                canAttack = !noShot;
            }
            else if (enemy && Time.time - lastSeen > 30f) enemy = null;
            else if (enemy && Time.time - lastFired >= 2f)
            {
                canDecoy = !decoy && FindDecoy();
                frustrated = !canDecoy && Time.time - lastFired >= 2.5f;
            }
            SetState(enemy ? NpcState.Combat : NpcState.Idle);
            Listen();
        }

        private void Listen()
        {
            heardScents.RemoveWhere(scent => !scent);
            foreach (var scent in ScentManager.cachedScents)
            {
                if (!scent || scent.ScentKind != ScentManager.Scents.SmellDanger || scent.Duration <= 0f ||
                    Vector3.Distance(scent.transform.position, transform.position) > Mathf.Max(3f, scent.Strength) || !heardScents.Add(scent)) continue;
                heard = true;
                heardDanger |= ClearLine(EyePosition(), scent.transform.position, null);
            }
        }

        // --- schedules.

        private void Decide()
        {
            bool playerAlive = CombineTurrets.IsAlive(GlobalGorillaTransform);
            if (!playerAlive && playerWasAlive && Time.time - lastAttackedPlayer < FasterPeriod) killedPlayer = true;
            if (playerAlive) killedPlayer = false;
            playerWasAlive = playerAlive;

            newEnemy = enemyDied = false;
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + .1f;
                Look();
            }
            else if (enemy && !CombineTurrets.IsAlive(enemy)) nextLook = 0f;
            if (plan != null && (interrupted() || !enemy && painting && !killedPlayer)) Scrap();
            if (plan == null) Choose();
            if (plan != null && !plan.MoveNext()) Scrap();
        }

        private void Scrap()
        {
            plan = null;
            LaserOff();
        }

        private void Choose()
        {
            if (!loaded) Begin(Reload(), () => false);
            else if (killedPlayer) Begin(Gloat(), () => false);
            else if (heard)
            {
                Glint();
                if (heardDanger) SniperRound.Play(DangerLines[Random.Range(0, DangerLines.Length)], EyePosition(), .8f, 1f, 2f, 40f);
                heard = heardDanger = false;
                Begin(Hold(2f), () => false);
            }
            else if (!enemy) Begin(Hold(1e6f), () => newEnemy || heard);
            else if (frustrated) Begin(Frustrated(), () => newEnemy || enemyDied || canAttack || sees || heard);
            else if (canDecoy) Begin(ShootDecoy(), () => newEnemy || enemyDied || heard || canAttack);
            else if (noShot) Begin(Blocked(), () => newEnemy || enemyDied || canAttack || heard);
            else if (!canAttack) Begin(Hold(1e6f), () => newEnemy || enemyDied || canAttack || canDecoy || frustrated || heard || noShot);
            else Begin(Attack(), () => !sees || enemyDied || heard);
        }

        private void Begin(IEnumerator tasks, Func<bool> stop)
        {
            plan = tasks;
            interrupted = stop;
        }

        private static IEnumerator Hold(float seconds)
        {
            for (float until = Time.time + seconds; Time.time < until;) yield return null;
        }

        private IEnumerator Reload()
        {
            ReloadSound();
            for (float until = Time.time + 1f; Time.time < until;) yield return null;
            loaded = true;
        }

        private void ReloadSound()
        {
            SniperRound.Play("npc_sniper_reload", BulletOrigin, .74f);
            Publish("snreload", Vector3.zero);
        }

        private IEnumerator Attack()
        {
            bool player = IsPlayer(enemy);
            float paint = !player ? 1f + Random.Range(0f, .75f) : Time.time - lastAttackedPlayer <= FasterPeriod ? Subsequent : 1f;
            // start where they can't miss seeing it.
            LaserOn(EyeOf(enemy) + enemy.forward * (300f * HU), 16f);
            Wait(paint);
            if (player) Glint();
            while (!Waited)
            {
                Paint(Lead(enemy), paint);
                yield return null;
            }
            if (player) lastAttackedPlayer = Time.time;
            Shoot(Lead(enemy), true);
        }

        private IEnumerator ShootDecoy()
        {
            LaserOn(decoyAt, 64f);
            Wait(2f);
            while (!Waited)
            {
                Paint(decoyAt, 2f);
                yield return null;
            }
            if (decoy) Shoot(decoyAt, false);
        }

        private IEnumerator Frustrated()
        {
            for (float until = Time.time + 2f; Time.time < until;) yield return null;
            for (int i = 0; i < 3; i++)
            {
                PickSpot();
                float paint = Frustration + Random.Range(0f, Frustration);
                LaserOn(frustratedAt, 0f);
                Wait(paint);
                while (!Waited)
                {
                    Paint(frustratedAt, paint);
                    yield return null;
                }
            }
            Shoot(frustratedAt, false);
        }

        private IEnumerator Blocked()
        {
            for (int i = 0; i < 4; i++)
            {
                PickSpot();
                LaserOn(frustratedAt, 0f);
                Wait(NoShotPaint);
                while (!Waited)
                {
                    Paint(frustratedAt, NoShotPaint);
                    yield return null;
                }
            }
            noShot = false;
        }

        // player's down. wave the laser over the body and whatever's lying around it.
        private IEnumerator Gloat()
        {
            Transform corpse = GlobalGorillaTransform;
            LaserOn(corpse.position, 0f);
            Wait(4f);
            while (killedPlayer && GlobalGorillaTransform)
            {
                if (Waited)
                {
                    corpse = GlobalGorillaTransform;
                    int count = Physics.OverlapSphereNonAlloc(corpse.position, 180f * HU, nearby);
                    if (count > 0 && nearby[Random.Range(0, count)] is var pick && !pick.GetComponentInParent<Abstracts.GNPC>()) corpse = pick.transform;
                    paintStart = cursor;
                    Wait(4f);
                }
                Paint(corpse ? corpse.position : GlobalGorillaTransform.position, 4f);
                yield return null;
            }
        }

        private void Wait(float seconds) => waitUntil = Time.time + seconds;

        private void LaserOn(Vector3 at, float deviance)
        {
            Vector3 aim = deviance == 0f ? cursor : at;
            aim += new Vector3(Random.Range(-deviance, deviance), Random.Range(-deviance, deviance), Random.Range(-deviance, deviance)) * HU;
            painting = true;
            cursor = paintStart = aim;
            nextPaintSend = 0f;
        }

        private void LaserOff()
        {
            laser.Hide();
            if (painting && !isDead) Publish("snoff", Vector3.zero);
            painting = false;
        }

        // slow, quick, slow, with a bit of a wobble in the middle.
        private void Paint(Vector3 at, float seconds)
        {
            Vector3 from = BulletOrigin;
            float raw = Mathf.Clamp01((seconds - (waitUntil - Time.time)) / Mathf.Max(seconds, 1e-6f));
            float p = (1f + Mathf.Sin(Mathf.PI * raw - Mathf.PI / 2f)) / 2f;
            Vector3 start = paintStart - from, end = at - from;
            if (start.sqrMagnitude < 1e-8f || end.sqrMagnitude < 1e-8f) return;
            Vector3 aim = Quaternion.Slerp(Quaternion.LookRotation(start), Quaternion.LookRotation(end), p) * Vector3.forward;
            float noise = p >= .8f ? 1f - 5f * (p - .8f) : p <= .2f ? p / .2f : 1f, t = Time.time * Mathf.PI;
            aim += new Vector3(Mathf.Sin(3f * t), Mathf.Sin(1.5f * t + Mathf.PI), Mathf.Sin(2f * t + Mathf.PI * .5f)) * (noise * .0006f);
            PointLaser(from, aim.normalized);
        }

        private void PointLaser(Vector3 from, Vector3 aim)
        {
            var hit = Trace(from, aim, Range * HU);
            cursor = hit.collider ? hit.point : from + aim * (Range * HU);
            painting = true;
            laser.Points(LaserStart, cursor);
            if (Time.time < nextPaintSend) return;
            nextPaintSend = Time.time + PaintSendInterval;
            Publish("snpaint", cursor);
        }

        private void PickSpot()
        {
            Vector3 from = BulletOrigin;
            for (int i = 0; i < 15; i++)
            {
                Vector3 spot = lastKnown + new Vector3(Random.Range(-64f, 64f), Random.Range(-40f, 40f), Random.Range(-64f, 64f)) * HU;
                if (enemy && i < 14 && !ClearLine(EyeOf(enemy), spot, enemy)) continue;
                Vector3 aim = (spot - from).normalized;
                var hit = Trace(from, aim, Range * HU);
                frustratedAt = hit.collider ? hit.point : from + aim * (Range * HU);
                if (i == 14 || !enemy || ClearLine(EyeOf(enemy), Vector3.MoveTowards(frustratedAt, from, .02f), enemy)) return;
            }
        }

        // something light near the victim to shoot at, it keeps them awake.
        private bool FindDecoy()
        {
            int count = Physics.OverlapBoxNonAlloc(CombineTurrets.BodyTarget(enemy), Vector3.one * (DecoyRadius * HU), nearby, Quaternion.identity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var picks = new List<Collider>();
            for (int i = 0; i < count && picks.Count < 5; i++)
            {
                var body = nearby[i].attachedRigidbody;
                if (body && !body.isKinematic && body.mass <= 200f && !body.GetComponentInParent<Abstracts.GNPC>() &&
                    !AGrunt.HitTarget(nearby[i])) picks.Add(nearby[i]);
            }
            for (int i = 0; i < 4 && picks.Count > 0; i++)
            {
                var pick = picks[Random.Range(0, picks.Count)];
                var bounds = pick.bounds;
                Vector3 at = bounds.min + Vector3.Scale(bounds.size, new Vector3(Random.Range(.1f, .6f), Random.Range(.1f, .6f), Random.Range(.1f, .6f)));
                if (!ClearLine(BulletOrigin, at, pick.attachedRigidbody.transform)) continue;
                decoy = pick.transform;
                decoyAt = at;
                return true;
            }
            return false;
        }

        // --- bang.

        private void Shoot(Vector3 at, bool direct)
        {
            Vector3 from = BulletOrigin, direction = (at - from).normalized;
            var round = SniperRound.Fire(from, direction, transform, Attacker, sk_npc_dmg_sniper_round.GetFloat(), sk_plr_dmg_sniper_round.GetFloat());
            if (direct) round.Missed = () => missedAt = Time.time;
            ShotEffects(from);
            Publish("snfire", direction, new Vector3(NpcPossession.Controls(this) ? 1f : 0f, 0f, 0f));
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gunfire, from, 1f, .3f, true);
            ShotsFired++;
            loaded = false;
            lastFired = Time.time;
            cursor = at;
            decoy = null;
        }

        private void ShotEffects(Vector3 from)
        {
            SniperRound.Play("npc_sniper_fire", from, .95f, Random.Range(.97f, 1.04f), 12f, 400f);
            Flash("muzzleflash1", muzzle ? muzzle.position : from, .3f, .1f);
            int gesture = Anim ? Anim.SelectWeightedSequence("ACT_GESTURE_RANGE_ATTACK_AR2") : -1;
            if (gesture >= 0) Anim.AddGesture(gesture, blendIn: .025f, blendOut: .1f).looping = false;
        }

        private void Glint()
        {
            Flash("light_glow03", EyePosition() + transform.forward * (12f * HU), .3f, .25f);
            Publish("snglint", Vector3.zero);
        }

        private void Flash(string sprite, Vector3 at, float scale, float time)
        {
            var glow = TurretGlow.Create("SniperFlash", transform, "Icons/sprites/" + sprite, 128f);
            if (!glow) return;
            glow.transform.position = at;
            glow.SetScale(scale);
            glow.SetBrightness(255f);
            glow.SetBrightness(0f, time);
            Destroy(glow.gameObject, time + .05f);
        }

        private void Publish(string effect, Vector3 vector, Vector3 extra = default)
        {
            if (!IsNetworkReplica) PhysNetworking.PublishNpcEffect(this, effect, BulletOrigin, vector, extra);
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            switch (effect)
            {
                case "snpaint":
                    replicaCursor = direction;
                    if (Time.time > replicaLaserUntil) cursor = direction;
                    replicaLaserUntil = Time.time + ReplicaLaserHold;
                    return;
                case "snoff": replicaLaserUntil = 0f; return;
                case "snreload": SniperRound.Play("npc_sniper_reload", point, .74f); return;
                case "snglint": Flash("light_glow03", EyePosition() + transform.forward * (12f * HU), .3f, .25f); return;
                case "snfire":
                    if (direction.sqrMagnitude < .5f) return;
                    replicaLaserUntil = 0f;
                    SniperRound.Fire(point, direction, transform, Attacker, 0f, sk_plr_dmg_sniper_round.GetFloat(), cosmetic: true, silentImpact: extra.x > .5f);
                    ShotEffects(point);
                    return;
            }
            base.ReplayNpcEffect(effect, point, direction, extra);
        }

        // --- somebody else is driving.

        private void PossessedUpdate()
        {
            plan = null;
            Vector3 aim = NpcPossession.Active.AimPoint(NpcPossession.Active.PrimaryAimDirection, Range * HU) - BulletOrigin;
            if (aim.sqrMagnitude < 1e-4f) return;
            float yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, Mathf.MoveTowardsAngle(transform.eulerAngles.y, yaw, 240f * Time.deltaTime), 0f);
            PointLaser(BulletOrigin, aim.normalized);
            SetAim(aim, true);
            if (loaded || Time.time < lastFired + .35f) return;
            if (waitUntil < lastFired) { ReloadSound(); Wait(1f); }
            else if (Waited) loaded = true;
        }

        protected internal override float PossessedAttackInterval => .2f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !loaded || isDead || !Actor) return false;
            Shoot(NpcPossession.Active.AimPoint(aim, Range * HU), true);
            return true;
        }
    }
}
