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
using GPhys.Types.Objects;
using GPhys.Types.Objects.Vehicles;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal static class SourceGameHooks
    {
        internal static bool PlayerFlashlightOn => HEVSuit.Instance && HEVSuit.Instance.flashlightOn;

        // everything of ours that'd photobomb a cutscene camera parked inside our own head.
        internal static void PlayerBody(System.Collections.Generic.List<Renderer> into)
        {
            var rig = GorillaTagger.Instance ? GorillaTagger.Instance.offlineVRRig : null;
            if (rig) into.AddRange(rig.GetComponentsInChildren<Renderer>());
            var held = HEVSuit.Instance ? HEVSuit.Instance.currentHoldable : null;
            if (held) into.AddRange(held.GetComponentsInChildren<Renderer>());
        }
        internal static bool MatchesCombineBall(GameObject target, int state)
        {
            var ball = target ? target.GetComponentInParent<CombineBall>() : null;
            return ball && !ball.Cosmetic && !ball.SourceNpcOwner && ball.SourceBallState == state;
        }

        internal static void NotifyAiSound(GNPC npc, Vector3 origin, float volume, float duration,
            bool danger, bool thumper, bool bugbait, bool physicsDanger)
        {
            if (npc is GPlayerCompanion companion && (danger || physicsDanger)) companion.HearMapDanger(origin, duration);
            if (npc is not Antlion antlion) return;
            if (danger) antlion.QueryHearSound(Antlion.SoundType.Danger, origin, volume, duration);
            if (thumper) antlion.QueryHearSound(Antlion.SoundType.Thumper, origin, volume, duration);
            if (bugbait) antlion.QueryHearSound(Antlion.SoundType.Bugbait, origin, volume, duration);
            if (physicsDanger) antlion.QueryHearSound(Antlion.SoundType.PhysicsDanger, origin, volume, duration);
        }

        internal static System.Action ListenForMapAudio(System.Action<Vector3> emit,
            System.Action<AudioSource, AudioClip, float, bool> relay)
        {
            void Play(AudioSource source)
            {
                if (source) relay(source, source.clip, 1, false);
            }
            bool OneShot(AudioSource source, AudioClip clip, float gain)
            {
                relay(source, clip, gain, true);
                return true;
            }

            var events = ASOPM.Instance;
            if (events == null) return () => { };
            events.OnAudioSourcePlay += Play;
            events.OnAudioSourcePlayOneShot += OneShot;
            events.OnLocalHandTap += emit;
            events.OnLocalFootstep += emit;
            return () =>
            {
                events.OnAudioSourcePlay -= Play;
                events.OnAudioSourcePlayOneShot -= OneShot;
                events.OnLocalHandTap -= emit;
                events.OnLocalFootstep -= emit;
            };
        }

        internal static void SpeakerDsp(AudioSource source, int preset) =>
            source.gameObject.AddComponent<SourceDsp.SourceDspSpeaker>().Configure(preset);
        internal static Transform SoundListener => SourceDsp.SourceDspSystem.Current?.ListenerTransform;
        // snd_musicvolume. hl2 has a slider for it and so do we.
        internal static float MusicVolume => Plugin.Instance && Plugin.Instance.mainMixer && Plugin.Instance.mainMixer.GetFloat("MusicVolume", out float db) ?
            db <= -80f ? 0f : Mathf.Pow(10f, db / 20f) : 1f;
        internal static void MapDsp(SourceEntityIO owner, SourceSoundscapes.Mix mix) =>
            SourceDsp.SourceDspSystem.Current?.MapPreset(owner, mix?.Room, mix?.Player, mix?.DspVolume);
        internal static AiClass? LiveClass(GNPC npc) => npc switch
        {
            RollerMine mine => mine.m_bHeld || mine.m_bHackedByAlyx ? AiClass.HackedRollermine : AiClass.Combine,
            Objects.FlyingNPCs.ManHack hack when hack.m_bHeld || hack.m_bHackedByAlyx => AiClass.PlayerAlly,
            Strider strider when strider.CarriedByDropship => AiClass.None,
            Headcrab crab when crab.Hidden => AiClass.None,
            Objects.Bullseye => AiClass.Bullseye,
            FloorTurret or CeilingTurret or CombineCamera when npc.NpcClass == "Machine" => AiClass.None,
            _ => null
        };

        internal static void BindFlyer(GNPC npc, System.Action<string> fire)
        {
            if (npc is AttackChopper chopper) chopper.SourceShotDown += () => fire("OnShotDown");
            if (npc is Objects.FlyingNPCs.GunShip ship) ship.SourceCrashed += () => fire("OnCrashed");
        }

        internal static bool Attack2Held => GoldSrc.GameBindings.IsVr
            ? ControllerInputPoller.instance?.leftControllerIndexFloat > .5f
            : UnityEngine.InputSystem.Mouse.current?.rightButton.isPressed == true;

        // same buttons as our own cars. nobody wants to learn a second set for a crane.
        internal static bool LeaveHeld => ControllerInputPoller.instance?.rightControllerSecondaryButton == true ||
            UnityEngine.InputSystem.Keyboard.current?.mKey.isPressed == true;

        internal static Vector2 DriveStick
        {
            get
            {
                Vector2 stick = ControllerInputPoller.instance ? ControllerInputPoller.instance.rightControllerPrimary2DAxis : Vector2.zero;
                var keys = UnityEngine.InputSystem.Keyboard.current;
                if (keys != null)
                {
                    if (keys.wKey.isPressed) stick.y += 1f;
                    if (keys.sKey.isPressed) stick.y -= 1f;
                    if (keys.aKey.isPressed) stick.x -= 1f;
                    if (keys.dKey.isPressed) stick.x += 1f;
                }
                if (UnityEngine.InputSystem.Gamepad.current is { } pad) stick += pad.leftStick.ReadValue();
                return Vector2.ClampMagnitude(stick, 1f);
            }
        }

        internal static void LeaveVehicle()
        {
            if (GPhysGorTag.isInVehicle && GPhysGorTag.Vehicle) GPhysGorTag.Vehicle.OnPlayerExit();
        }

        internal static bool PlayerDead => GTHealth.Instance && GTHealth.Instance.currentHealth <= 0f;
        internal static Vector3 PlayerVelocity => GTPlayer.Instance && GTPlayer.Instance.playerRigidBody
            ? GTPlayer.Instance.playerRigidBody.linearVelocity : Vector3.zero;
        internal static bool AttackHeld => GoldSrc.GameBindings.IsVr
            ? ControllerInputPoller.instance?.rightControllerIndexFloat > .5f
            : UnityEngine.InputSystem.Mouse.current?.leftButton.isPressed == true;

        // rifle rounds are the only plain hitscan ones, everything else in the library launches a prefab.
        internal static void FireBullet(Vector3 from, Vector3 direction, float range, Transform shooter, float damage, float playerDamage,
            System.Collections.Generic.List<Transform> ignored)
        {
            var shots = ShootLibrary.Instance;
            if (!shots) return;
            shots.FireShot(BulletType.Rifle, from, from + direction * range, shooter, (target, amount, point) =>
            {
                var npc = target.GetComponentInParent<GNPC>();
                if (npc) npc.TakeDamage(damage, GTHealth.DamageType.Bullet, point, -direction, "Map gun");
                else GoldSrc.GameBindings.Hurt(target.gameObject, playerDamage);
            }, shots.ShotDamageMultiplier(BulletType.Rifle, playerDamage), ignored, false, 0f);
        }

        // hides whatever is in your hands and says what it was.
        internal static string StripWeapons()
        {
            var suit = HEVSuit.Instance;
            if (!suit || !suit.currentHoldable) return "";
            string kind = GoldSrc.GameBindings.WeaponKind(System.Array.IndexOf(suit.allHoldables, suit.currentHoldable));
            suit.NoHoldable();
            return kind;
        }

        internal static void Dissolve(GameObject obj, float time) => FizzleManager.Instance.FizzleObject(obj, time);

        // walking speed is 190 units a second. arms have no max speed, so cap how hard they can throw you outward.
        internal static void SlowGorilla(Vector3 away, float scale)
        {
            var player = GTPlayer.Instance;
            if (!player || scale >= 1f || HEVSuit.Instance?.isPCOrConsoleMode == true) return;
            var body = player.playerRigidBody;
            if (!body || body.isKinematic) return;
            float outward = Vector3.Dot(body.linearVelocity, away), most = 190f * SourceBsp.Units * scale;
            if (outward > most) body.linearVelocity -= away * (outward - most);
        }

        internal static void MuzzleFlash(Transform muzzle, Vector3 direction, bool chopper)
        {
            if (!HL2FXLibrary.Ready) return;
            if (chopper) HL2FXLibrary.Instance.ChopperMuzzleFlash(muzzle, direction);
            else HL2FXLibrary.Instance.CombineMuzzleFlashNPC(muzzle);
        }

        // HelicopterTracer and HelicopterImpact. a line that flies there at 8000 units a second, nothing under 256.
        internal static void ChopperTracer(Vector3 from, Vector3 to)
        {
            float length = Vector3.Distance(from, to);
            var plugin = Plugin.Instance;
            if (!plugin) return;
            if (plugin.ChopperProjectile_Hit) UnityEngine.Object.Destroy(UnityEngine.Object.Instantiate(plugin.ChopperProjectile_Hit, to, Quaternion.LookRotation(from - to)), 3f);
            if (!HL2FXLibrary.Ready || length <= 256f * SourceBsp.Units) return;
            var streak = new GameObject("map tracer").transform;
            streak.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
            HL2FXLibrary.Instance.FollowTracer(streak, HL2FXLibrary.TracerType.Helicopter);
            plugin.StartCoroutine(Fly());

            System.Collections.IEnumerator Fly()
            {
                while (streak && streak.position != to)
                {
                    yield return null;
                    if (streak) streak.position = Vector3.MoveTowards(streak.position, to, 8000f * SourceBsp.Units * Time.deltaTime);
                }
                yield return null;
                if (streak) UnityEngine.Object.Destroy(streak.gameObject);
            }
        }

        internal static void Shake(Vector3 at, float amplitude, float frequency, float duration, float radius) =>
            GlobalEffects.ScreenEffects.Instance?.INTERN_SCREENSHAKE(at, amplitude, frequency, duration, radius, false);

        // borrows a real soldier just long enough to take his ragdoll.
        internal static void CombineCorpse(Transform parent, Vector3 at, Quaternion rotation, Vector3 push, float fade)
        {
            var soldier = Plugin.Instance ? Plugin.Instance.SpawnCombineSoldier(at, rotation, Objects.CombineSoldier.Variant.Rifleman) : null;
            if (!soldier) return;
            soldier.disableThinking = true;
            soldier.StartCoroutine(Drop());

            System.Collections.IEnumerator Drop()
            {
                yield return null;
                var doll = soldier.CreateRagdoll(Vector3.zero);
                if (doll)
                {
                    if (fade > 0f) Object.Destroy(doll, fade);
                    Rigidbody heaviest = null;
                    foreach (var body in doll.GetComponentsInChildren<Rigidbody>())
                        if (!heaviest || body.mass > heaviest.mass) heaviest = body;
                    if (heaviest) heaviest.AddForce(push, ForceMode.Impulse);
                }
                Object.Destroy(soldier.gameObject);
            }
        }

        internal static void OnMinePulledUp(GNPC npc, System.Action pulled)
        {
            if (npc is CombineMine mine) mine.PulledUp += pulled;
        }
        internal static bool DisarmMine(GNPC npc)
        {
            if (npc is not CombineMine mine) return false;
            mine.InputDisarm();
            return true;
        }
        internal static bool IsVehicle(Collider part) => part.GetComponentInParent<GVehicle>();
        internal static bool HunterIsFree(GNPC npc) => npc is Hunter hunter && !hunter.EscortTarget;
        internal static bool NoTarget => GNPC.noTarget.GetBool();
        internal static bool IsFriendly(GNPC npc) => GNPC.IsFriendlyAlliance(npc);
        internal static string LocalPlayerName => Usings.LocalNickname();
        internal static bool IsCompanion(GNPC npc) => npc is GPlayerCompanion;
        internal static bool InPlayerSquad(GNPC npc) => npc is GPlayerCompanion { InPlayerSquad: true };
        internal static void JoinPlayerSquad(GNPC npc) => (npc as GPlayerCompanion)?.HandleFindSquad();
        internal static void LeavePlayerSquad(GNPC npc) { if (InPlayerSquad(npc)) npc.LeaveSquad(); }
        internal static void SetPath(GNPC npc, NpcPath path) => npc.FollowMapPath(path);

        internal static Squad CreateScriptedSquad(GNPC leader)
        {
            var squad = new Squad(Squad.SquadType.Scripted, null);
            leader.SetSquadLeader(squad);
            squad.AddMember(squad.Leader);
            return squad;
        }

        internal static bool InterruptPressed()
        {
            var input = ControllerInputPoller.instance;
            return UnityEngine.InputSystem.Keyboard.current?.anyKey.isPressed == true || input && (input.rightControllerIndexFloat > .5f || input.leftControllerIndexFloat > .5f ||
                input.rightControllerPrimaryButton || input.leftControllerPrimaryButton);
        }
    }

    // the cars we already have, wearing a map entity's name tag.
    internal sealed class SourceRide
    {
        private readonly GVehicle vehicle;
        private SourceRide(GVehicle vehicle) => this.vehicle = vehicle;

        internal GameObject Object => vehicle ? vehicle.gameObject : null;
        internal bool Driven => vehicle && vehicle.isPlayerControlling;
        internal bool EntranceLocked { set { if (vehicle) vehicle.EntranceLocked = value; } }
        internal bool ExitLocked { set { if (vehicle) vehicle.ExitLocked = value; } }
        internal bool EngineOff { set { if (vehicle) vehicle.EngineLocked = value; } }
        internal bool Handbrake { set { if (vehicle) vehicle.HandbrakeHeld = value; } }
        internal bool Gun
        {
            set
            {
                if (vehicle is Airboat boat) boat.HasGun = value;
                else if (vehicle is ScoutCar buggy) buggy.HasGun = value;
            }
        }
        internal bool Hopper { set => (vehicle as Jalopy)?.SetBusterHopperVisibility(value); }

        internal static bool Drives(string model) => Maker(model) != null;

        private static System.Func<Vector3, Quaternion, GameObject> Maker(string model)
        {
            var plugin = Plugin.Instance;
            return SourceContent.Normalize(model) switch
            {
                "models/buggy.mdl" => (at, facing) => plugin.SpawnScoutCar(at, facing),
                "models/vehicle.mdl" => (at, facing) => plugin.SpawnJalopy(at, facing),
                "models/airboat.mdl" => (at, facing) => plugin.SpawnAirboat(at, facing),
                _ => null
            };
        }

        internal static SourceRide Spawn(string model, Vector3 at, Quaternion facing, SourceEntityIO map, System.Action entered, System.Action left)
        {
            var maker = Plugin.Instance ? Maker(model) : null;
            var obj = maker?.Invoke(at, facing);
            var vehicle = obj ? obj.GetComponentInChildren<GVehicle>() : null;
            if (!vehicle) return null;
            if (obj.scene != map.gameObject.scene) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(obj, map.gameObject.scene);
            vehicle.onPlayerEnter += entered;
            vehicle.onPlayerLeave += left;
            if (map.WaterPhysics is { } water) vehicle.MapWater = water.SurfaceOver;
            (vehicle as Jalopy)?.StripRadar();
            return new SourceRide(vehicle);
        }

        internal void Exit() { if (vehicle) vehicle.ForceExit(); }

        internal void Radar(bool on)
        {
            if (vehicle is not Jalopy car) return;
            if (on) car.InputEnableRadar();
            else car.InputDisableRadar();
        }

        internal void RadarEnemies() => (vehicle as Jalopy)?.InputEnableRadarDetectEnemies();

        internal void AddBuster()
        {
            if (vehicle is not Jalopy car) return;
            car.ReleasePropFromCargoHold();
            var bomb = Plugin.Instance.SpawnStriderBuster(car.CargoPosition, car.transform.rotation);
            if (bomb) car.AddPropToCargoHold(bomb.gameObject);
        }
    }

    // same deal for magnusson's bombs. valve calls it a weapon, it's a ball.
    internal sealed class SourceBuster
    {
        internal GameObject Object { get; private set; }

        internal static SourceBuster Spawn(Vector3 at, Quaternion facing, bool dud, bool managed, SourceEntityIO map, System.Action<string> output, System.Action gone)
        {
            if (!Plugin.Instance || Plugin.Instance.SpawnStriderBuster(at, facing) is not StriderBuster bomb || !bomb) return null;
            if (bomb.gameObject.scene != map.gameObject.scene) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(bomb.gameObject, map.gameObject.scene);
            bomb.dud = dud;
            bomb.Managed = managed;
            bomb.Output = output;
            bomb.Gone = gone;
            return new SourceBuster { Object = bomb.gameObject };
        }

        // the ones you dropped somewhere and forgot about.
        internal static List<GameObject> Litter()
        {
            var litter = new List<GameObject>();
            foreach (var bomb in StriderBuster.AllStriderBusters)
                if (bomb && bomb.Litter) litter.Add(bomb.gameObject);
            return litter;
        }
    }

    internal sealed class SourceCameraRig
    {
        private readonly VehicleRider rider = new();
        private Vector3 returnOrigin;
        private Quaternion returnRotation;
        internal bool Active => rider.Active;
        internal Pose Seat { get; private set; }

        internal bool Mount(Pose seat)
        {
            Seat = seat;
            var player = GTPlayer.Instance;
            if (!player) return false;
            returnOrigin = player.transform.position;
            returnRotation = player.transform.rotation;
            var eye = Camera.main;
            return rider.Mount(player, seat, seat.position, 0f, eye ? eye.transform : null, true);
        }

        // for getting out of things. puts your eyes where valve puts gordon's.
        internal void Leave(Pose eye)
        {
            if (!rider.Active) return;
            rider.Dismount(null);
            var player = GTPlayer.Instance;
            if (!player) return;
            var head = Camera.main ? Camera.main.transform.position : player.headCollider.transform.position;
            player.TeleportTo(player.transform.position + eye.position - head, player.transform.rotation);
            player.SetPlayerVelocity(Vector3.zero);
        }

        internal void Follow(Pose seat)
        {
            Seat = seat;
            var eye = Camera.main;
            rider.Follow(seat, 0f, eye ? eye.transform : null);
        }

        internal void Dismount()
        {
            if (!rider.Active) return;
            rider.Dismount(returnOrigin);
            var player = GTPlayer.Instance;
            if (player) player.TeleportTo(returnOrigin, returnRotation);
        }
    }
}
