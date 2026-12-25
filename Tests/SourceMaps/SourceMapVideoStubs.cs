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
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types
{
    public static class FlameManager
    {
        public static void IgniteEntity(GameObject target, bool effect) { }
        public static void ExtinguishEntity(GameObject target) { }
    }
}

namespace GPhys.Types.Objects
{
#if !REAL_STORY_NPCS
    public class Squad
    {
        public enum SquadType { HostedByPlayer, HostedByNPC, Scripted }
        public class Member
        {
            public enum MemberType { Leader, Member }
            public MemberType Type { get; set; }
            public Transform Transform;
            public GNPC NPC;
            public Member(MemberType type, Transform transform, GNPC npc = null)
            {
                Type = type;
                Transform = transform;
                NPC = npc;
            }
        }
        public SquadType Type { get; set; }
        public Member Leader { get; set; }
        public System.Collections.Generic.List<Member> SquadMembers { get; set; } = new();
        public Squad() { }
        public Squad(SquadType type, Member leader) { Type = type; Leader = leader; }
        public void RemoveMember(Member member) => SquadMembers.Remove(member);
        public void RemoveMember(GNPC npc) => SquadMembers.RemoveAll(member => member.NPC == npc);
        public void SetLeader(Member leader) => Leader = leader;
        public bool Contains(GNPC npc) => SquadMembers.Exists(member => member.NPC == npc);
    }

    public abstract class GPlayerCompanion : GNPC
    {
        public enum WeaponKind { None, Pistol, Smg1, Ar2, Rpg, AlyxGun, Annabelle }
    }

    public sealed class FixtureCompanion : GPlayerCompanion
    {
        public bool RefuseSquad;
        public override void HandleFindSquad()
        {
            if (!RefuseSquad) base.HandleFindSquad();
        }
    }
#endif

    public class AntlionGuard : GNPC
    {
        public bool m_bInCavern;
        public void InputEnableBark() { }
        public void InputDisableBark() { }
        public void InputEnablePreferPhysicsAttack() { }
        public void InputDisablePreferPhysicsAttack() { }
        public void InputUnburrow() { }
        public void InputRagdoll() { }
        public void InputSetShoveTarget(Transform target) { }
        public void InputClearChargeTarget() { }
        public void InputSetChargeTarget(Transform first, Transform second) { }
        public void SetBurrowed(bool value) { }
    }

    public class AntlionGrub : GNPC
    {
        public static event Action<AntlionGrub, string> OnGrubDeath;
        public void InputSquash(string attacker) => OnGrubDeath?.Invoke(this, attacker);
    }

    public class Antlion : GNPC
    {
    }

    public sealed class CombineSoldier : GNPC
    {
        public enum ModelType { Soldier, PrisonGuard, Elite }
        public enum WeaponType { Smg1, Ar2, Shotgun }
        public ModelType StartModel;
        public WeaponType StartWeapon;
        public bool Simple, AllowChatter, LookEnabled, Patrolling;
        public int Grenades;
        public void InputLook(bool value) => LookEnabled = value;
        public void InputThrowGrenadeAt(Transform target) { }
        public void BeginRepel(Vector3 point) { }
        public void SetWeaponDrawn(bool value) { }
    }

    public sealed class Metropolice : GNPC
    {
        public enum WeaponType { Pistol, Smg1, Stunstick }
        public WeaponType StartWeapon;
        public bool Simple, AllowChatter, MidRangeAttack, WeaponDrawn, ManhackTossEnabled, StartPrecriminal, Patrolling;
        public int Manhacks;
        public void InputSetPoliceGoal(string goal) { }
        public void InputActivateBaton() { }
        public void InputLook(bool value) { }
        public void BeginRepel(Vector3 point) { }
        public void SetWeaponDrawn(bool value) => WeaponDrawn = value;
    }

#if !REAL_STORY_NPCS
    public class Citizen : GNPC
    {
        public enum CitizenType { Default, Rebel, Refugee, Downtrodden, Unique }
        public enum ExpressionType { Normal, Angry, Scared }
        public static readonly string[] RandomHeads = Array.Empty<string>();
        public CitizenType Type;
        public string UniqueModel;
        public int HeadIndex = -1;
        public ExpressionType Expression;
        public bool Medic, AmmoResupplier;
        public bool InPlayerSquad => false;
        public GPlayerCompanion.WeaponKind StartWeapon;
        public bool Bloody;
        public void CommanderUse() { }
    }
#endif

    public sealed class Vortigaunt : GNPC
    {
        public enum State { Chase }
        public bool canRechargeSuit, healthRegenerateEnabled;
        public Transform currentTarget;
        public Vector3 lastKnownTargetPosition;
        public void ChangeState(State state) { }
        public void CommanderUse() { }
    }

    public class Crow : GNPC
    {
        public void FlyAway() { }
    }

    public class RollerMine : GNPC
    {
        public void InputTurnOn() { }
        public void InputTurnOff() { }
    }

    public class FloorTurret : GNPC
    {
        public void Enable() { }
        public void Disable() { }
        public void Toggle() { }
        public void InputDepleteAmmo() { }
        public void InputRestoreAmmo() { }
        public void InputSelfDestruct() { }
    }

    public class CeilingTurret : GNPC
    {
        public void Enable() { }
        public void Disable() { }
        public void Toggle() { }
    }

    public class GroundTurret : GNPC
    {
        public void Enable() { }
        public void Disable() { }
    }

    public class Hunter : GNPC
    {
        public Transform currentTarget;
        public void SetEscortTarget(Strider strider) { }
    }

    public class CombineCamera : GNPC
    {
        public void Enable() { }
        public void Disable() { }
        public void Toggle() { }
        public void SetAngry(bool value) { }
    }

    public class BarneyCalhoun : GNPC
    {
        public void CommanderUse() { }
    }

    public class AlyxVance : GNPC
    {
        public void CommanderUse() { }
        internal bool InteractionAllowed = true, HasEmp = true;
#pragma warning disable CS0067
        internal event System.Action<GNPC> Interacted;
#pragma warning restore CS0067
        internal void GiveEmp(bool give) => HasEmp = give;
    }
}

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class CityScanner : GNPC
    {
        public bool m_bShouldInspect, m_bOnlyInspectPlayers, m_bNeverInspectPlayers, m_bNoLight, Mined;
        public float m_flSpotlightMaxLength, m_flSpotlightGoalWidth;
        public void EquipMine() => Mined = true;
        public void DeployMine() => Mined = false;
        public void DisableSpotlight() => m_bNoLight = true;
        public Transform Focus;
        public float Distance;
        public void SetFollowTarget(Transform target) => Focus = target;
        public void ClearFollowTarget() => Focus = null;
        public void InspectTargetPhoto(Transform target) => Focus = target;
        public void InspectTargetSpotlight(Transform target) => Focus = target;
        public void ShouldInspect(bool value) => m_bShouldInspect = value;
        public void SetDistanceOverride(float value) => Distance = value;
    }

    public class ManHack : GNPC
    {
        public bool m_bDoSwarmBehavior = true;
    }
}

namespace GPhys.Types.Objects
{
    internal static class GConsole
    {
        internal static readonly DebugFlag gphys_debug = new();
        internal sealed class DebugFlag { internal int GetInt() => 0; }
    }

    internal sealed class VisualDebug
    {
        internal static readonly VisualDebug Instance = new();
        internal void DrawLine(Vector3 a, Vector3 b, Color color) => Debug.DrawLine(a, b, color);
    }
}

namespace GPhys.Abstracts
{
    public partial class GNPC
    {
        internal Transform enemy;
        internal Types.Objects.NpcPathMotor PathMotor;
        internal Types.Objects.PathTrack pathTrack;
        internal Types.Objects.PathCorner assignedCorner;
        public void SetPathCorner(Types.Objects.PathCorner value) => assignedCorner = value;
        public void SetPathTrack(Types.Objects.PathTrack value) => pathTrack = value;
        public void RemovePathCorner() => assignedCorner = null;
        public void RemovePathTrack() => pathTrack = null;
    }
}

namespace GPhys.Types.Maps.Source
{
    internal sealed class FixtureCombineBall : MonoBehaviour
    {
        internal int State;
        internal bool NpcOwner;
    }

    internal static class SourceGameHooks
    {
        internal static bool PlayerFlashlightOn => false;
        internal static void PlayerBody(System.Collections.Generic.List<Renderer> into) { }
        internal static bool MatchesCombineBall(GameObject target, int state) =>
            target && target.GetComponentInParent<FixtureCombineBall>() is { } ball && !ball.NpcOwner && ball.State == state;

        internal static Vector3 LastAiSoundOrigin;
        internal static bool LastAiSoundDanger;
        internal static void NotifyAiSound(GNPC npc, Vector3 origin, float volume, float duration,
            bool danger, bool thumper, bool bugbait, bool physicsDanger)
        {
            LastAiSoundOrigin = origin;
            LastAiSoundDanger = danger;
        }

        internal static System.Action ListenForMapAudio(System.Action<Vector3> emit,
            System.Action<AudioSource, AudioClip, float, bool> relay) => () => { };
        internal static int LastSpeakerPreset;
        internal static void SpeakerDsp(AudioSource source, int preset) => LastSpeakerPreset = preset;
        internal static Transform SoundListener => null;
        internal static SourceSoundscapes.Mix CurrentMix;
        internal static float MusicVolume = 1f;
        internal static void MapDsp(SourceEntityIO owner, SourceSoundscapes.Mix mix) => CurrentMix = mix;
        internal static AiClass? LiveClass(GNPC npc) => null;
        internal static void BindFlyer(GNPC npc, System.Action<string> fire) { }
        internal static bool PlayerDead;
        internal static Vector3 PlayerVelocity;
        internal static bool AttackHeld, Attack2Held, LeaveHeld;
        internal static Vector2 DriveStick;
        internal static void LeaveVehicle() => SourceRide.Current?.Exit();
        internal static readonly System.Collections.Generic.List<(Vector3 From, Vector3 Direction, float Damage, float PlayerDamage, Transform Shooter)> Bullets = new();
        internal static void FireBullet(Vector3 from, Vector3 direction, float range, Transform shooter, float damage, float playerDamage,
            System.Collections.Generic.List<Transform> ignored)
        {
            Bullets.Add((from, direction, damage, playerDamage, shooter));
            foreach (var hit in System.Linq.Enumerable.OrderBy(Physics.RaycastAll(from, direction, range, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore), item => item.distance))
            {
                if (ignored.Exists(part => part && hit.collider.transform.IsChildOf(part))) continue;
                if (hit.collider.GetComponentInParent<GNPC>() is { } npc) npc.TakeDamage(damage, GTHealth.DamageType.Bullet, hit.point, hit.normal);
                break;
            }
        }
        internal static int Flashes, Shakes;
        internal static int Tracers;
        internal static string HeldWeapon = "";
        internal static float LastSlow = 1f;
        internal static string StripWeapons() { string held = HeldWeapon; HeldWeapon = ""; return held; }
        internal static void Dissolve(GameObject obj, float time) { }
        internal static void SlowGorilla(Vector3 away, float scale) => LastSlow = scale;
        internal static void ChopperTracer(Vector3 from, Vector3 to) => Tracers++;
        internal static void MuzzleFlash(Transform muzzle, Vector3 direction, bool chopper) => Flashes++;
        internal static void Shake(Vector3 at, float amplitude, float frequency, float duration, float radius) => Shakes++;
        internal static int Corpses;
        internal static void CombineCorpse(Transform parent, Vector3 at, Quaternion rotation, Vector3 push, float fade) => Corpses++;
        internal static event Action<GNPC, Action> MineBound;
        internal static int MinesDisarmed;
        internal static void OnMinePulledUp(GNPC npc, Action pulled) => MineBound?.Invoke(npc, pulled);
        internal static bool DisarmMine(GNPC npc) { MinesDisarmed++; return true; }
        internal static bool IsVehicle(Collider part) => false;
        internal static bool HunterIsFree(GNPC npc) => true;
        internal static bool NoTarget => false;
        internal static bool IsFriendly(GNPC npc) => false;
        internal static string LocalPlayerName => "Fixture";
        internal static bool IsCompanion(GNPC npc) => npc is GPhys.Types.Objects.GPlayerCompanion;
        internal static bool InPlayerSquad(GNPC npc) => npc && npc.currentSquad?.Type == GPhys.Types.Objects.Squad.SquadType.HostedByPlayer;
        internal static void JoinPlayerSquad(GNPC npc) => npc.HandleFindSquad();
        internal static void LeavePlayerSquad(GNPC npc) { if (InPlayerSquad(npc)) npc.LeaveSquad(); }
        internal static void SetPath(GNPC npc, GPhys.Types.Objects.NpcPath path) =>
            npc.PathMotor = new GPhys.Types.Objects.NpcPathMotor(npc, path, npc.GetComponent<UnityEngine.AI.NavMeshAgent>());
        internal static bool InterruptPressed() => false;

        internal static GPhys.Types.Objects.Squad CreateScriptedSquad(GNPC leader)
        {
            var squad = new GPhys.Types.Objects.Squad(GPhys.Types.Objects.Squad.SquadType.Scripted, null);
            leader.SetSquadLeader(squad);
            squad.SquadMembers.Add(squad.Leader);
            return squad;
        }
    }

    // the real one spawns gphys cars, which need half of gorilla tag. this is a box that remembers what it was told.
    internal sealed class SourceRide
    {
        internal static bool Garage;
        internal static SourceRide Current;
        internal GameObject Object { get; private set; }
        internal bool Driven { get; private set; }
        internal bool EntranceLocked, ExitLocked, EngineOff, Handbrake, Gun = true, Hopper, RadarOn = true, Enemies;
        internal int Busters;
        private Action entered, left;

        internal static bool Drives(string model) => SourceContent.Normalize(model) is "models/buggy.mdl" or "models/vehicle.mdl" or "models/airboat.mdl";
        internal static SourceRide Spawn(string model, Vector3 at, Quaternion facing, SourceEntityIO map, Action entered, Action left)
        {
            if (!Garage) return null;
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = "fixture car";
            obj.transform.SetPositionAndRotation(at, facing);
            obj.transform.localScale = new Vector3(1.8f, 1f, 3.4f);
            obj.AddComponent<Rigidbody>().mass = 800f;
            return Current = new SourceRide { Object = obj, entered = entered, left = left };
        }
        internal bool TryEnter()
        {
            if (Driven || EntranceLocked) return false;
            Driven = true;
            entered();
            return true;
        }
        internal bool TryLeave()
        {
            if (!Driven || ExitLocked) return false;
            Exit();
            return true;
        }
        internal void Exit() { if (!Driven) return; Driven = false; left(); }
        internal void Radar(bool on) => RadarOn = on;
        internal void RadarEnemies() => Enemies = true;
        internal void AddBuster() => Busters++;
    }

    // the real one needs the gphys bundle. this ball only says what it's told to say.
    internal sealed class SourceBuster
    {
        internal static readonly System.Collections.Generic.List<SourceBuster> All = new();
        internal GameObject Object { get; private set; }
        internal bool Dud, Managed, Dropped;
        private Action<string> output;
        private Action gone;

        internal static SourceBuster Spawn(Vector3 at, Quaternion facing, bool dud, bool managed, SourceEntityIO map, Action<string> output, Action gone)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            obj.name = "fixture buster";
            obj.transform.SetPositionAndRotation(at, facing);
            obj.transform.localScale = Vector3.one * .4f;
            obj.AddComponent<Rigidbody>().useGravity = false;
            var bomb = new SourceBuster { Object = obj, Dud = dud, Managed = managed, output = output, gone = gone };
            All.Add(bomb);
            return bomb;
        }

        internal void Say(string what) => output(what);
        internal void Burst() { UnityEngine.Object.Destroy(Object); gone(); }
        internal static System.Collections.Generic.List<GameObject> Litter()
        {
            var litter = new System.Collections.Generic.List<GameObject>();
            foreach (var bomb in All) if (bomb.Object && bomb.Dropped) litter.Add(bomb.Object);
            return litter;
        }
    }

    internal sealed class SourceCameraRig
    {
        internal static int Mounts, Dismounts;
        internal static Pose LastSeat;
        internal static Pose LastExit;
        internal Pose Seat { get; private set; }
        internal bool Active { get; private set; }
        // the real one puts gordon back where he stood between cameras, and people look at that spot.
        private Vector3 stood;
        internal bool Mount(Pose seat)
        {
            Mounts++;
            if (Camera.main) stood = Camera.main.transform.position;
            Seat = LastSeat = seat;
            return Active = true;
        }
        internal void Follow(Pose seat) => Seat = LastSeat = seat;
        internal void Leave(Pose eye) { if (!Active) return; LastExit = eye; Dismount(); if (Camera.main) Camera.main.transform.position = eye.position; }
        internal void Dismount()
        {
            if (!Active) return;
            if (Camera.main) Camera.main.transform.position = stood;
            Active = false;
            Dismounts++;
        }
    }
}
