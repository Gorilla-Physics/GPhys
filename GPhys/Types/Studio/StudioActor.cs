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
using GPhys.Types.Choreo;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Studio
{
    [DefaultExecutionOrder(-60)]
    public sealed class StudioActor : MonoBehaviour
    {
        public const float HU = StudioAnimLibrary.HU;
        const float MinLookTargetDist = 1 * HU, MaxFullLookTargetDist = 10 * HU;
        const float HeadDebounce = .3f;

        public StudioAnimator Animator { get; private set; }
        public StudioRig Rig { get; private set; }
        public FlexLipSync Lip { get; private set; }
        public StudioChoreoDriver Driver { get; private set; }
        public ChoreoPlayer Speech { get; private set; }
        public ChoreoPlayer Expression { get; private set; }
        public SceneBindingsHost Bindings { get; private set; }
        public AudioSource Voice { get; private set; }
        public bool Female { get; private set; }
        public string FaceKey { get; private set; }

        public Transform Enemy;
        public bool EnemyVisible, InCombat, InScript;
        public Func<Vector3?> PointAlongPath;
        public Func<IEnumerable<Transform>> Nearby;
        public Func<Transform, bool> IsPlayer, IsMoving, Visible;
        public Func<Transform, Vector3> EyeOf = t => t.position;
        public Func<Transform, Vector3> VelocityOf;
        public float MinLookTime = 1.5f, MaxLookTime = 2.5f;

        public sealed class InterestTarget
        {
            public Transform Target;
            public Vector3 Position;
            public bool HasTarget;
            public float Importance, Start, End, Ramp;

            public bool IsThis(Transform t) => HasTarget && Target == t;
            public Vector3 GetPosition(Func<Transform, Vector3> eye) => HasTarget && Target ? eye(Target) : Position;

            public float Interest(float now)
            {
                float t = (now - Start) / (End - Start);
                if (t < 0 || t > 1) return 0;
                if (Ramp != 0 && t < 1 - Ramp) t = 1 - ExponentialDecay(.2f, Ramp, t);
                else if (t > 1 - Ramp)
                {
                    t = (1 - t) / Ramp;
                    t = 3 * t * t - 2 * t * t * t;
                }
                else t = 1;
                return t * Importance;
            }

            static float ExponentialDecay(float decayTo, float decayTime, float dt) => Mathf.Exp(Mathf.Log(decayTo) / decayTime * dt);
        }

        public sealed class InterestQueue : List<InterestTarget>
        {
            public void Add(Transform target, float importance, float duration, float ramp)
            {
                for (int i = 0; i < Count; i++)
                    if (this[i].IsThis(target) && ramp == 0) { RemoveAt(i); break; }
                Push(new InterestTarget { Target = target, HasTarget = true, Importance = importance }, duration, ramp);
            }

            public void Add(Vector3 position, float importance, float duration, float ramp)
            {
                for (int i = 0; i < Count; i++)
                    if (!this[i].HasTarget && this[i].Position == position) { RemoveAt(i); break; }
                Push(new InterestTarget { Position = position, Importance = importance }, duration, ramp);
            }

            void Push(InterestTarget target, float duration, float ramp)
            {
                target.Start = Time.time;
                target.End = Time.time + duration;
                target.Ramp = duration > 0 ? Mathf.Clamp01(ramp / duration) : 0;
                Add(target);
            }

            public void Cleanup()
            {
                float now = Time.time;
                RemoveAll(t => t.End <= now || t.HasTarget && !t.Target);
            }

            public bool Contains(Transform t) => Exists(i => i.IsThis(t));
        }

        public readonly InterestQueue LookQueue = new(), RandomLookQueue = new(), SyntheticLookQueue = new();

        int headYaw = -1, headPitch = -1, headRoll = -1, bodyYaw = -1, spineYaw = -1, neckTrans = -1;
        int flexHeadRL = -1, flexHeadUD = -1, flexHeadTilt = -1, flexBodyRL = -1, flexChestRL = -1, flexHeadFB = -1, flexBlink = -1;
        Vector3 goalHeadCorrection, goalHeadDirection = Vector3.forward;
        float goalHeadInfluence, nextRandomLookTime, blinkTime, blinkStart = -1;
        public float GoalBodyYaw, GoalSpineYaw;
        public Transform LookTarget { get; private set; }
        public Vector3 ViewTarget { get; private set; }
        public Vector3? BodyLookPoint { get; private set; }
        public float HeadYawLimit
        {
            get
            {
                if (headYaw < 0) return 45;
                var p = Animator.Library.PoseParams[headYaw];
                return p.start < p.end ? Mathf.Max(1, Mathf.Max(Mathf.Abs(p.start), Mathf.Abs(p.end)) - 5) : 45;
            }
        }
        public Vector3 HeadInfluenceDirection => goalHeadDirection;
        public float HeadInfluence => goalHeadInfluence;
        public int Blinks { get; private set; }

        string expressionScene;
        public string CurrentExpression => expressionScene;
        public float NextRandomExpressionTime;
        public Func<string> SelectRandomExpression;
        public string IdleExpression, AlertExpression, CombatExpression;

        sealed class GenderedSounds : ISceneSoundResolver
        {
            public StudioActor Actor;
            public SceneBank Bank;
            public bool Female;
            public bool Resolve(string name, out AudioClip clip, out SentenceData sentence)
            {
                clip = null; sentence = null;
                if (Bank != null && Bank.Resolve(name, Female, out clip, out sentence)) return true;
                if (Actor && Actor.FallbackSound != null)
                {
                    var fallback = Actor.FallbackSound(name);
                    clip = fallback.clip; sentence = fallback.sentence;
                    return clip != null;
                }
                return false;
            }
        }
        public Func<string, (AudioClip clip, SentenceData sentence)> FallbackSound;
        readonly GenderedSounds sounds = new();

        public static StudioActor Create(GameObject host, string face, string library)
        {
            var model = StudioAssets.Face(face);
            var lib = StudioAssets.Library(library);
            if (model == null || lib == null)
            {
                Log.Warn($"StudioActor: missing {(model == null ? face : library)}, no body for {host.name}.");
                return null;
            }
            if (StudioAssets.MapAnims != null) lib = StudioAssets.MapAnims.Extend(library, lib);
            var actor = host.AddComponent<StudioActor>();
            actor.Build(model, lib);
            return actor;
        }

        internal void RemoveFallbackBody()
        {
            enabled = false;
            Rig.gameObject.SetActive(false);
            Destroy(Rig.gameObject);
            Destroy(Expression.gameObject);
            Destroy(Speech);
            Destroy(Bindings);
            Destroy(Driver);
            Destroy(Lip);
            Destroy(Voice);
            Destroy(this);
        }

        void Build(StudioFace face, StudioAnimLibrary library)
        {
            FaceKey = face.Key;
            Female = face.Female;
            var modelRoot = new GameObject("model").transform;
            modelRoot.SetParent(transform, false);
            Rig = face.Build(modelRoot);
            Animator = Rig.gameObject.AddComponent<StudioAnimator>();
            Animator.Init(library, Rig);
            Animator.IgnoreGround = c => c && c.transform.IsChildOf(transform);

            Voice = gameObject.AddEmitter();
            Voice.spatialBlend = 1;
            Voice.rolloffMode = AudioRolloffMode.Linear;
            Voice.maxDistance = 22;
            Voice.playOnAwake = false;
            Lip = gameObject.AddComponent<FlexLipSync>();
            Lip.audioSource = Voice;
            if (Lip.Rig != Rig)
            {
                Lip.Rig = Rig;
                Lip.Rebind();
            }
            Driver = gameObject.AddComponent<StudioChoreoDriver>();
            Driver.Animator = Animator;
            Driver.OnAim = (target, face2, weight) =>
            {
                if (weight <= 0) return;
                if (face2)
                {
                    Vector3 local = transform.InverseTransformPoint(target);
                    GoalBodyYaw = Mathf.Lerp(GoalBodyYaw, -Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, weight);
                }
                else SyntheticLookQueue.Add(target, weight, .2f, 0);
            };

            var bank = ChoreoAssets.Bank;
            sounds.Actor = this;
            sounds.Bank = bank;
            sounds.Female = Female;
            Bindings = gameObject.AddComponent<SceneBindingsHost>();
            Bindings.self = new ActorBinding { name = "!self", target = transform, lip = Lip, animationDriver = Driver, boneDriver = Driver };
            Bindings.self.Bind();
            Bindings.targets[0] = Bindings.self;
            Bindings.player = new ActorBinding { name = "!player" };
            Speech = gameObject.AddComponent<ChoreoPlayer>();
            Speech.enabled = false;
            Speech.Actors = Bindings;
            Speech.Sounds = sounds;
            Speech.Library = bank;
            var exprHost = new GameObject("expression");
            exprHost.transform.SetParent(transform, false);
            Expression = exprHost.AddComponent<ChoreoPlayer>();
            Expression.enabled = false;
            Expression.Actors = Bindings;
            Expression.Sounds = sounds;
            Expression.Library = bank;

            headYaw = Animator.LookupPoseParameter("head_yaw");
            headPitch = Animator.LookupPoseParameter("head_pitch");
            headRoll = Animator.LookupPoseParameter("head_roll");
            bodyYaw = Animator.LookupPoseParameter("body_yaw");
            spineYaw = Animator.LookupPoseParameter("spine_yaw");
            neckTrans = Animator.LookupPoseParameter("neck_trans");
            flexHeadRL = Controller("head_rightleft");
            flexHeadUD = Controller("head_updown");
            flexHeadTilt = Controller("head_tilt");
            flexBodyRL = Controller("body_rightleft");
            flexChestRL = Controller("chest_rightleft");
            flexHeadFB = Controller("head_forwardback");
            flexBlink = Controller("blink");
            blinkTime = Time.time + Random.Range(1.5f, 4.5f);
            ViewTarget = EyePosition() + transform.forward * 128 * HU;
        }

        static int Controller(string name)
        {
            var c = SourceTables.Controllers;
            for (int i = 0; i < c.Length; i++)
                if (string.Equals(c[i].Name, name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        float Flex(int index) => index >= 0 && Lip ? Lip.Mixed[index] : 0;


        public Vector3 EyePosition() => Rig && Rig.Attachment("eyes", out var p, out _) ? p : transform.position + Vector3.up * 64 * HU;

        public Vector3 HeadDirection3D() => Rig && Rig.Attachment("eyes", out _, out var r) ? r * Vector3.forward : transform.forward;

        public Vector3 BodyDirection3D() => transform.forward;

        Vector3 ForwardDirection() => Rig && Rig.Attachment("forward", out _, out var r) ? r * Vector3.forward : BodyDirection3D();

        public bool ValidEyeTarget(Vector3 position)
        {
            Vector3 dir = position - EyePosition();
            float dist = dir.magnitude;
            return dist >= MinLookTargetDist && Vector3.Dot(dir / dist, HeadDirection3D()) > .259f;
        }

        public bool ValidHeadTarget(Vector3 position)
        {
            Vector3 dir = position - EyePosition();
            float dist = dir.magnitude;
            if (dist < MinLookTargetDist) return false;
            dir /= dist;
            return Vector3.Dot(dir, BodyDirection3D()) > 0 && Mathf.Abs(dir.y) < .7f;
        }

        public float HeadTargetValidity(Vector3 position)
        {
            Vector3 facing = ForwardDirection();
            Vector3 dir = position - EyePosition();
            float dist = new Vector2(dir.x, dir.z).magnitude;
            dir.Normalize();
            if (dist <= MinLookTargetDist) return 0;
            float interest = Mathf.Clamp01(3.4142f + 3.4142f * Vector3.Dot(dir, facing));
            if (dist < MaxFullLookTargetDist)
                interest *= (dist - MinLookTargetDist) / (MaxFullLookTargetDist - MinLookTargetDist);
            return interest;
        }


        public void AddLookTarget(Transform target, float importance, float duration, float ramp = 0) =>
            LookQueue.Add(target, importance, duration, ramp);

        public void AddLookTarget(Vector3 position, float importance, float duration, float ramp = 0) =>
            LookQueue.Add(position, importance, duration, ramp);

        struct LookArgs
        {
            public Transform target;
            public Vector3? position;
            public float duration, influence, ramp;
            public bool excludePlayers;
            public InterestQueue queue;
        }

        float PickLookTarget(InterestQueue queue, bool excludePlayers, float minTime, float maxTime)
        {
            var args = new LookArgs
            {
                duration = Random.Range(minTime, maxTime),
                influence = Random.Range(.3f, .5f),
                ramp = Random.Range(.2f, .4f),
                excludePlayers = excludePlayers,
                queue = queue,
            };
            if (!PickTacticalLookTarget(ref args) && !PickRandomLookTarget(ref args))
                MakeRandomLookTarget(ref args, minTime, maxTime);
            if (args.target) queue.Add(args.target, args.influence, args.duration, args.ramp);
            else queue.Add(args.position ?? EyePosition() + transform.forward * 128 * HU, args.influence, args.duration, args.ramp);
            return args.duration;
        }

        bool PickTacticalLookTarget(ref LookArgs args)
        {
            if (!Enemy) return false;
            if ((EnemyVisible || Random.Range(0, 4) == 0) && ValidHeadTarget(EyeOf(Enemy)))
            {
                args.target = Enemy;
                args.influence = Random.Range(.7f, 1f);
                args.ramp = 0;
                return true;
            }
            args.duration = Random.Range(.5f, .8f);
            args.ramp = .2f;
            return false;
        }

        bool PickRandomLookTarget(ref LookArgs args)
        {
            var along = PointAlongPath?.Invoke();
            if (along.HasValue && Random.Range(1, 11) <= 3 && (along.Value - transform.position).magnitude > 8 * 12 * HU)
            {
                if (Random.Range(1, 11) <= 5)
                {
                    args.position = along.Value;
                    args.duration = Random.Range(.2f, .4f);
                }
                else
                {
                    args.target = transform;
                    args.duration = Random.Range(1f, 2f);
                }
                args.ramp = .2f;
                return true;
            }
            if (InCombat && Random.Range(1, 11) <= 8)
            {
                args.target = transform;
                return true;
            }

            Transform best = null;
            int highest = 0, considered = 0;
            float range = 30 * 12 * HU;
            Vector3 eye = EyePosition();
            if (Nearby != null)
                foreach (var entity in Nearby())
                {
                    if (!entity || entity == transform || entity.IsChildOf(transform)) continue;
                    bool player = IsPlayer != null && IsPlayer(entity);
                    if (args.excludePlayers && player) continue;
                    if ((entity.position - transform.position).sqrMagnitude > range * range) continue;
                    if (args.queue.Contains(entity)) continue;
                    considered++;
                    bool moving = IsMoving != null && IsMoving(entity);
                    Vector3 entityEye = EyeOf(entity);
                    bool visible = Visible == null || Visible(entity);
                    if (player && (moving || Random.Range(0, 3) == 0) && visible && ValidHeadTarget(entityEye))
                    {
                        args.duration = Random.Range(1f, 4f);
                        best = entity;
                        break;
                    }
                    int importance = Random.Range(1, 101);
                    if (!player)
                    {
                        importance *= 10;
                        if (moving) importance *= 10;
                    }
                    if (importance > highest && visible && ValidHeadTarget(entityEye))
                    {
                        highest = importance;
                        best = entity;
                    }
                }
            if (considered < Random.Range(0, 6)) best = null;
            if (!best) return false;
            args.target = best;
            return true;
        }

        void MakeRandomLookTarget(ref LookArgs args, float minTime, float maxTime)
        {
            args.position = EyePosition() + transform.forward * 128 * HU + transform.right * Random.Range(-32f, 32f) * HU +
                transform.up * Random.Range(-16f, 16f) * HU;
            args.duration = Random.Range(minTime, maxTime);
            args.influence = .01f;
            args.ramp = Random.Range(.8f, 2.8f);
        }

        internal Vector3? GazeOverride;

        public void MaintainLookTargets(float dt)
        {
            if (!Rig) return;
            float now = Time.time;
            float decay = Mathf.Pow(.8f, dt / .1f);
            GoalSpineYaw *= decay;
            GoalBodyYaw *= decay;
            goalHeadCorrection *= decay;
            UpdateBodyControl();

            Vector3 eye = EyePosition();
            Vector3 head = HeadDirection3D();
            float influence = 0;
            LookQueue.Cleanup();
            RandomLookQueue.Cleanup();
            SyntheticLookQueue.Cleanup();
            if (LookQueue.Count != 0 || SyntheticLookQueue.Count != 0)
            {
                foreach (var r in RandomLookQueue)
                {
                    float ramp = r.Ramp * (r.End - r.Start);
                    if (now < r.End - ramp - .2f) r.End = now + ramp + .2f;
                }
                nextRandomLookTime = now + 1;
            }
            else if (now >= nextRandomLookTime && !InScript)
                nextRandomLookTime = now + PickLookTarget(RandomLookQueue, false, MinLookTime, MaxLookTime) - .4f;

            if (NextRandomExpressionTime > 0 && now > NextRandomExpressionTime)
            {
                ClearExpression();
                PlayExpression(null);
            }

            var active = new List<InterestTarget>(RandomLookQueue.Count + LookQueue.Count + SyntheticLookQueue.Count);
            active.AddRange(RandomLookQueue);
            active.AddRange(LookQueue);
            active.AddRange(SyntheticLookQueue);

            // whoever is driving picks what to look at.
            if (GazeOverride is { } gaze)
            {
                active.Clear();
                BodyLookPoint = null;
                Vector3 toward = (gaze - eye).normalized;
                UpdateHeadControl(eye + toward * 100 * HU, 1f, dt);
                goalHeadDirection = toward;
                goalHeadInfluence = 1f;
                LookTarget = null;
                ViewTarget = gaze;
                if (blinkTime < now)
                {
                    Blink();
                    blinkTime = now + Random.Range(1.5f, 4.5f);
                }
                if (Lip) Lip.GazePoint = ViewTarget;
                return;
            }

            BodyLookPoint = null;
            bool valid = false;
            foreach (var target in active)
            {
                Vector3 dir;
                float interest = target.Interest(now);
                if (target.IsThis(transform)) dir = ForwardDirection();
                else
                {
                    Vector3 position = target.GetPosition(EyeOf);
                    dir = (position - eye).normalized;
                    interest *= HeadTargetValidity(position);
                    if (interest > .1f) BodyLookPoint = position;
                }
                if (interest <= 0) continue;
                if (influence == 0)
                {
                    head = dir;
                    influence = interest;
                }
                else
                {
                    influence = influence * (1 - interest) + interest;
                    float w = interest / influence;
                    head = head * (1 - w) + dir * w;
                }
                valid = true;
            }
            if (valid)
            {
                UpdateHeadControl(eye + head * 100 * HU, influence, dt);
                goalHeadDirection = head;
                goalHeadInfluence = influence;
            }
            else
            {
                goalHeadDirection = (goalHeadDirection * decay + head * (1 - decay)).normalized;
                goalHeadInfluence = Mathf.Max(goalHeadInfluence - .2f * dt / .1f, 0);
                UpdateHeadControl(eye + goalHeadDirection * 100 * HU, goalHeadInfluence, dt);
            }

            bool found = false;
            Transform lookTarget = null;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (active[i].IsThis(transform))
                {
                    found = true;
                    lookTarget = transform;
                    ViewTarget = eye + HeadDirection3D() * 100 * HU;
                    break;
                }
                Vector3 position = active[i].GetPosition(EyeOf);
                if (ValidEyeTarget(position))
                {
                    found = true;
                    lookTarget = active[i].HasTarget ? active[i].Target : null;
                    ViewTarget = position;
                    break;
                }
            }
            if (LookTarget != lookTarget)
            {
                blinkTime -= .5f;
                LookTarget = lookTarget;
            }
            if (!found && !ValidEyeTarget(ViewTarget))
            {
                Vector3 h = HeadDirection3D();
                Vector3 right = Vector3.Cross(Vector3.up, h).normalized;
                Vector3 up = Vector3.Cross(h, right);
                ViewTarget = eye + h * 128 * HU + right * Random.Range(-32f, 32f) * HU + up * Random.Range(-16f, 16f) * HU;
            }
            if (LookTarget && LookTarget != transform && VelocityOf != null)
            {
                Vector3 v = VelocityOf(LookTarget);
                if (v != Vector3.zero) ViewTarget += v * dt;
            }
            if (blinkTime < now)
            {
                Blink();
                blinkTime = now + Random.Range(1.5f, 4.5f);
            }
            if (Lip) Lip.GazePoint = ViewTarget;
        }

        internal void HoldBlink(float seconds) => blinkTime = Mathf.Max(blinkTime, Time.time + seconds);

        internal float SceneRandomLook(float longest) => Mathf.Min(PickLookTarget(SyntheticLookQueue, true, MinLookTime, MaxLookTime), Mathf.Max(.5f, longest));

        public void Blink()
        {
            blinkStart = Time.time;
            Blinks++;
        }

        void UpdateBlink()
        {
            if (flexBlink < 0 || !Lip) return;
            const float duration = .2f;
            float until = blinkStart + duration;
            float w = 0;
            if (blinkStart >= 0 && until > Time.time)
            {
                float t = (until - Time.time) * Mathf.PI * .5f / duration;
                w = Mathf.Sqrt(Mathf.Max(0, Mathf.Cos(t))) * 2;
                if (w > 1) w = 2 - w;
            }
            Lip.Controllers[flexBlink] = w;
        }


        static Vector3 SourceAngles(Vector3 forward, Vector3 left, Vector3 up)
        {
            Vector3 f = new Vector3(forward.z, -forward.x, forward.y);
            Vector3 l = new Vector3(left.z, -left.x, left.y);
            Vector3 u = new Vector3(up.z, -up.x, up.y);
            float xy = Mathf.Sqrt(f.x * f.x + f.y * f.y);
            if (xy > .001f)
                return new Vector3(Mathf.Atan2(-f.z, xy), Mathf.Atan2(f.y, f.x), Mathf.Atan2(l.z, u.z)) * Mathf.Rad2Deg;
            return new Vector3(Mathf.Atan2(-f.z, xy), Mathf.Atan2(-l.x, l.y), 0) * Mathf.Rad2Deg;
        }

        static Vector3 SourceAngles(Quaternion q) => SourceAngles(q * Vector3.forward, q * Vector3.left, q * Vector3.up);

        static float Approach(float target, float value, float speed)
        {
            float delta = target - value;
            return delta > speed ? value + speed : delta < -speed ? value - speed : target;
        }

        static float HermiteSpline(float p1, float p2, float d1, float d2, float t)
        {
            float t2 = t * t, t3 = t * t2;
            float b1 = 2 * t3 - 3 * t2 + 1, b2 = 1 - b1, b3 = t3 - 2 * t2 + t, b4 = t3 - t2;
            return p1 * b1 + p2 * b2 + d1 * b3 + d2 * b4;
        }

        public static float RangeCompressor(float value, float min, float max, float bias)
        {
            bias = Mathf.Clamp(bias, min, max);
            value += bias;
            float mid = (value - min) / (max - min);
            float target = mid * 2 - 1;
            if (Mathf.Abs(target) > .75f)
            {
                float t = (Mathf.Abs(target) - .75f) / 1.25f;
                if (t < 1) target = Mathf.Sign(target) * HermiteSpline(.75f, 1, .75f, 0, t);
                else target = target > 0 ? 1 : -1;
            }
            mid = (target + 1) / 2;
            return min * (1 - mid) + max * mid - bias;
        }

        float EdgeLimit(int param, float value, float bias)
        {
            if (param < 0) return value;
            var p = Animator.Library.PoseParams[param];
            return p.start < p.end ? RangeCompressor(value, p.start, p.end, bias) : value;
        }

        float Pose(int param) => param >= 0 ? Animator.GetPoseParameter(param) : 0;

        Vector3 headBias;

        public void UpdateHeadControl(Vector3 headTarget, float influence, float dt = .1f)
        {
            if (headYaw < 0 || !Rig.Attachment("eyes", out var eyePos, out var eyeRot) ||
                !Rig.Attachment("forward", out _, out var forwardRot)) return;
            Vector3 bias = Vector3.zero;
            if (Rig.Attachment("chest", out _, out var chestRot))
            {
                bias = SourceAngles(Quaternion.Inverse(chestRot) * eyeRot);
                bias.y -= Pose(headYaw);
                bias.x -= Pose(headPitch);
                bias.z -= Pose(headRoll);
            }

            headBias = Vector3.Lerp(headBias, bias, 1 - Mathf.Exp(-12f * dt));
            bias = headBias;

            Vector3 dir = (headTarget - eyePos).normalized;
            Vector3 local = Quaternion.Inverse(forwardRot) * dir;
            float sx = local.z, sy = -local.x, sz = local.y;
            sz *= Mathf.Clamp(sx, .1f, 1);
            var s = new Vector3(sx, sy, sz).normalized;
            influence *= Mathf.Clamp01(s.x * 2 + 2);

            Vector3 target = new Vector3(
                Mathf.Atan2(-s.z, Mathf.Sqrt(s.x * s.x + s.y * s.y)),
                Mathf.Atan2(s.y, s.x), 0) * Mathf.Rad2Deg;

            float ticks = Mathf.Clamp(dt, 0, .2f) / .1f;
            float blend = 1 - Mathf.Pow(Mathf.Lerp(1, HeadDebounce, influence), ticks);
            float Correct(float current, float desired, float limit)
            {
                float delta = Mathf.DeltaAngle(current, desired);
                return Approach(current + delta * blend, current, limit * ticks);
            }
            goalHeadCorrection.x = Correct(goalHeadCorrection.x, target.x, 10);
            goalHeadCorrection.y = Correct(goalHeadCorrection.y, target.y, 30);
            goalHeadCorrection.z = Correct(goalHeadCorrection.z, target.z, 10);

            Animator.SetPoseParameter(headYaw, EdgeLimit(headYaw, goalHeadCorrection.y + Flex(flexHeadRL), bias.y));
            Animator.SetPoseParameter(headPitch, EdgeLimit(headPitch, goalHeadCorrection.x + Flex(flexHeadUD), bias.x));
            Animator.SetPoseParameter(headRoll, EdgeLimit(headRoll, goalHeadCorrection.z + Flex(flexHeadTilt), bias.z));
        }

        public void UpdateBodyControl()
        {
            if (bodyYaw >= 0) Animator.SetPoseParameter(bodyYaw, EdgeLimit(bodyYaw, Flex(flexBodyRL) + GoalBodyYaw, 0));
            if (spineYaw >= 0) Animator.SetPoseParameter(spineYaw, EdgeLimit(spineYaw, Flex(flexChestRL) + GoalSpineYaw, 0));
            if (neckTrans >= 0) Animator.SetPoseParameter(neckTrans, Flex(flexHeadFB));
        }

        public Vector3 HeadCorrection => goalHeadCorrection;


        public static string ExpandGender(string path, bool female) =>
            path?.Replace("$gender", female ? "female" : "male");

        public bool HasScene(string path) => ChoreoAssets.Bank?.SubScene(ExpandGender(path, Female)) != null;

        public float PlayScene(string path, Transform target = null, Transform player = null)
        {
            var asset = ChoreoAssets.Bank?.SubScene(ExpandGender(path, Female));
            if (!asset) return 0;
            BindTargets(target, player);
            Speech.Play(asset);
            return Speech.Duration;
        }

        void BindTargets(Transform target, Transform player)
        {
            Bindings.player.target = player;
            if (target && target.TryGetComponent<StudioActor>(out var other))
                Bindings.targets[1] = other.Bindings.self;
            else Bindings.targets[1] = target ? new ActorBinding { name = "!target2", target = target } : null;
            Bindings.targets[0] = Bindings.self;
        }

        public float PlaySound(string name)
        {
            if (!sounds.Resolve(name, out var clip, out var sentence) || !clip) return 0;
            Lip.clip = clip;
            Lip.Play(clip, sentence);
            return clip.length;
        }

        public bool IsSpeaking => Speech && Speech.Playing || Voice && Voice.isPlaying;

        public void StopSpeaking()
        {
            if (Speech) Speech.Stop();
            if (Voice) Voice.Stop();
            Driver?.StopAll();
        }

        public float SetExpression(string scene)
        {
            if (string.IsNullOrEmpty(scene))
            {
                ClearExpression();
                return 0;
            }
            if (expressionScene != null && string.Equals(expressionScene, scene, StringComparison.OrdinalIgnoreCase)) return 0;
            Expression.Stop();
            expressionScene = null;
            var asset = ChoreoAssets.Bank?.SubScene(scene);
            if (!asset) return 0;
            BindTargets(null, null);
            Expression.Play(asset);
            expressionScene = scene;
            return Expression.Duration;
        }

        public void ClearExpression()
        {
            Expression?.Stop();
            expressionScene = null;
        }

        public void PlayExpression(string stateExpression)
        {
            string random = SelectRandomExpression?.Invoke();
            if (!string.IsNullOrEmpty(random))
            {
                float duration = SetExpression(random);
                NextRandomExpressionTime = Time.time + duration;
                return;
            }
            NextRandomExpressionTime = 0;
            if (!string.IsNullOrEmpty(stateExpression)) SetExpression(stateExpression);
        }

        readonly float[] expressionWeights = new float[SourceTables.Controllers.Length];

        void Update()
        {
            if (!Rig) return;
            float dt = Time.deltaTime;
            if (expressionScene != null && !Expression.Playing)
            {
                var asset = ChoreoAssets.Bank?.SubScene(expressionScene);
                if (asset) Expression.Play(asset);
            }
            Expression.Advance(dt);
            bool hadExpression = Expression.Playing;
            if (hadExpression) Array.Copy(Lip.SceneWeights, expressionWeights, expressionWeights.Length);
            bool speaking = Speech.Playing;
            Speech.Advance(dt);
            if (speaking && hadExpression)
                for (int i = 0; i < expressionWeights.Length; i++) Lip.SceneWeights[i] += expressionWeights[i];
            UpdateBlink();
        }


        public GameObject Ragdoll(Vector3 velocity, Vector3 hitVelocity = default, Vector3 hitPoint = default, bool hasHit = false)
        {
            if (!Rig) return null;
            StopSpeaking();
            ClearExpression();
            var root = Rig.transform.parent;
            root.SetParent(null, true);
            root.name = name + " (ragdoll)";
            if (Animator) Destroy(Animator);
            var face = Rig.Face;
            var mins = new Dictionary<int, Vector3>();
            var maxs = new Dictionary<int, Vector3>();
            foreach (var hb in face.Hitboxes)
            {
                string n = face.Bones[hb.bone].name.ToLowerInvariant();
                if (n.Contains("toe")) continue;
                if (!mins.TryGetValue(hb.bone, out var lo))
                {
                    mins[hb.bone] = hb.min;
                    maxs[hb.bone] = hb.max;
                }
                else
                {
                    mins[hb.bone] = Vector3.Min(lo, hb.min);
                    maxs[hb.bone] = Vector3.Max(maxs[hb.bone], hb.max);
                }
            }

            var bodies = new Dictionary<int, Rigidbody>();
            var colliders = new List<Collider>();
            foreach (var pair in mins)
            {
                int index = pair.Key;
                var bone = Rig.Bones[index];
                string n = face.Bones[index].name.ToLowerInvariant();
                Vector3 min = pair.Value, max = maxs[index];
                Vector3 center = (min + max) * .5f;
                Vector3 size = Vector3.Max(max - min, Vector3.one * .02f);
                Collider col = AddBodyCollider(bone.gameObject, n, center, size);
                col.includeLayers = ~0;
                colliders.Add(col);
                var body = bone.gameObject.AddComponent<Rigidbody>();
                body.mass = Mathf.Max(.3f, size.x * size.y * size.z * 1000f);
                body.linearVelocity = velocity;
                bodies[index] = body;
            }
            int hub = CommonAncestor(face, bodies.Keys);
            if (hub >= 0 && !bodies.ContainsKey(hub))
            {
                var bone = Rig.Bones[hub];
                var b = new Bounds(Vector3.zero, Vector3.one * .02f);
                foreach (var key in bodies.Keys)
                {
                    int p = face.Bones[key].parent;
                    while (p >= 0 && p != hub) p = face.Bones[p].parent;
                    if (p == hub) b.Encapsulate(bone.InverseTransformPoint(Rig.Bones[key].position) * .5f);
                }
                Vector3 size = Vector3.Max(b.size, Vector3.one * .12f);
                var col = bone.gameObject.AddComponent<BoxCollider>();
                col.center = b.center;
                col.size = size;
                col.includeLayers = ~0;
                colliders.Add(col);
                var body = bone.gameObject.AddComponent<Rigidbody>();
                body.mass = Mathf.Max(1f, size.x * size.y * size.z * 1000f);
                body.linearVelocity = velocity;
                bodies[hub] = body;
            }
            for (int i = 0; i < colliders.Count; i++)
                for (int j = i + 1; j < colliders.Count; j++)
                    Physics.IgnoreCollision(colliders[i], colliders[j]);
            foreach (var pair in bodies)
            {
                int parent = face.Bones[pair.Key].parent;
                while (parent >= 0 && !bodies.ContainsKey(parent)) parent = face.Bones[parent].parent;
                if (parent < 0) continue;
                var joint = pair.Value.gameObject.AddComponent<CharacterJoint>();
                joint.connectedBody = bodies[parent];
                GPhys.Types.Objects.Ragdoll.ApplyLimits(joint, face.Bones[pair.Key].name);
                joint.autoConfigureConnectedAnchor = false;
                joint.anchor = Vector3.zero;
                joint.connectedAnchor = bodies[parent].transform.InverseTransformPoint(pair.Value.transform.position);
                joint.enableProjection = true;
                joint.projectionDistance = .02f;
                joint.projectionAngle = 20f;
                joint.enablePreprocessing = false;
            }
            var doll = root.gameObject.AddComponent<GPhys.Types.Objects.Ragdoll>();
            doll.Initialize();
            if (hasHit) GPhys.Types.Objects.Ragdoll.ApplyHitImpulse(root.gameObject, hitVelocity, hitPoint);
            Lip.Stop();
            Lip.ClearScene();
            Array.Clear(Lip.Controllers, 0, Lip.Controllers.Length);
            Rig = null;
            enabled = false;
            return root.gameObject;
        }

        static int CommonAncestor(StudioFace face, IEnumerable<int> bones)
        {
            List<int> chain = null;
            foreach (int bone in bones)
            {
                var path = new List<int>();
                for (int b = bone; b >= 0; b = face.Bones[b].parent) path.Add(b);
                path.Reverse();
                if (chain == null) { chain = path; continue; }
                int n = 0;
                while (n < chain.Count && n < path.Count && chain[n] == path[n]) n++;
                chain.RemoveRange(n, chain.Count - n);
            }
            return chain != null && chain.Count > 0 ? chain[chain.Count - 1] : -1;
        }

        static Collider AddBodyCollider(GameObject go, string name, Vector3 center, Vector3 size)
        {
            bool box = name.Contains("pelvis") || name.Contains("spine") || name.Contains("foot");
            if (box)
            {
                var b = go.AddComponent<BoxCollider>();
                b.center = center;
                b.size = size;
                return b;
            }
            int axis = 0;
            if (size.y >= size.x && size.y >= size.z) axis = 1;
            else if (size.z >= size.x && size.z >= size.y) axis = 2;
            float a = axis == 0 ? size.y : size.x;
            float c = axis == 2 ? size.y : size.z;
            float radius = Mathf.Max(.015f, (a + c) * .25f);
            float height = Mathf.Max((axis == 0 ? size.x : axis == 1 ? size.y : size.z), radius * 2f);
            var cap = go.AddComponent<CapsuleCollider>();
            cap.center = center;
            cap.radius = radius;
            cap.height = height;
            cap.direction = axis;
            return cap;
        }
    }
}
