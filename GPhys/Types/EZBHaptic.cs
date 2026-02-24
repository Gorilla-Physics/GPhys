// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Bhaptics.Tact;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace GPhys.Types
{
    public class EZBHaptic : Singleton<EZBHaptic>
    {
        private static HapticPlayer _player;
        private static bool _initialized = false;
        private static bool _controllerVibrationEnabled = false;

        public Dictionary<string, Project> RegisteredProjects = new Dictionary<string, Project>();  

        public void Init()
        {
            if (!_initialized)
            {
                _player = new HapticPlayer((connected) =>
                {
                    Debug.Log($"[EZBHaptic] Connection status changed: {(connected ? "Connected" : "Disconnected")}");
                });
                _initialized = true;
                RegisterPremadeEffects();
            }
        }

        protected override void OnApplicationQuit()
        {
            base.OnApplicationQuit();
            _player?.Dispose();
        }

        public static bool ControllerVibrationEnabled
        {
            get => _controllerVibrationEnabled;
            set => _controllerVibrationEnabled = value;
        }

        private static void RegisterPremadeEffects()
        {
            RegisterDamageEffects();

            RegisterWeaponEffects();

            RegisterVehicleEffects();

            RegisterEnvironmentalEffects();

            RegisterNPCEffects();
        }

        private static void RegisterDamageEffects()
        {
            var lightDamage = CreateDotProject(PositionType.VestFront,
                new DotPoint[] { new DotPoint(4, 30) }, 300);
            Register("damage_light", lightDamage);

            var mediumDamage = CreateDotProject(PositionType.VestFront,
                new DotPoint[] {
                    new DotPoint(3, 50),
                    new DotPoint(4, 70),
                    new DotPoint(5, 50)
                }, 500);
            Register("damage_medium", mediumDamage);

            var heavyDamage = CreateDotProject(PositionType.Vest,
                new DotPoint[] {
                    new DotPoint(2, 80), new DotPoint(3, 90), new DotPoint(4, 100),
                    new DotPoint(5, 90), new DotPoint(6, 80), new DotPoint(12, 70),
                    new DotPoint(13, 85), new DotPoint(14, 70)
                }, 800);
            Register("damage_heavy", heavyDamage);

            var shockDamage = CreateDotProject(PositionType.Vest,
                new DotPoint[] {
                    new DotPoint(0, 100), new DotPoint(4, 100), new DotPoint(8, 100),
                    new DotPoint(10, 100), new DotPoint(14, 100), new DotPoint(18, 100)
                }, 200);
            Register("damage_shock", shockDamage);

            var burnDamage = CreateDotProject(PositionType.VestFront,
                new DotPoint[] {
                    new DotPoint(2, 60), new DotPoint(3, 80), new DotPoint(4, 100),
                    new DotPoint(5, 80), new DotPoint(6, 60)
                }, 1000);
            Register("damage_burn", burnDamage);

            var poisonDamage = CreatePathProject(PositionType.Vest,
                new PathPoint[] {
                    new PathPoint(0.5f, 0.2f, 40),
                    new PathPoint(0.4f, 0.5f, 60),
                    new PathPoint(0.6f, 0.8f, 80),
                    new PathPoint(0.5f, 0.5f, 100)
                }, 1200);
            Register("damage_poison", poisonDamage);
        }

        private static void RegisterWeaponEffects()
        {
            var pistolRecoil = CreateDotProject(PositionType.HandR,
                new DotPoint[] { new DotPoint(1, 80), new DotPoint(2, 60) }, 150);
            Register("weapon_pistol_recoil", pistolRecoil);

            var tauCharge = CreatePathProject(PositionType.HandR,
                new PathPoint[] {
                    new PathPoint(0.5f, 0.5f, 20),
                    new PathPoint(0.5f, 0.5f, 40),
                    new PathPoint(0.5f, 0.5f, 60),
                    new PathPoint(0.5f, 0.5f, 80),
                    new PathPoint(0.5f, 0.5f, 100)
                }, 2000);
            Register("weapon_tau_charge", tauCharge);

            var tauFire = CreateDotProject(PositionType.Vest,
                new DotPoint[] {
                    new DotPoint(1, 100), new DotPoint(2, 100), new DotPoint(3, 100),
                    new DotPoint(11, 80), new DotPoint(12, 80), new DotPoint(13, 80)
                }, 400);
            Register("weapon_tau_fire", tauFire);

            var displacerCharge = CreatePathProject(PositionType.HandR,
                new PathPoint[] {
                    new PathPoint(0.3f, 0.3f, 50),
                    new PathPoint(0.7f, 0.3f, 50),
                    new PathPoint(0.7f, 0.7f, 70),
                    new PathPoint(0.3f, 0.7f, 70),
                    new PathPoint(0.3f, 0.3f, 90)
                }, 1500);
            Register("weapon_displacer_charge", displacerCharge);

            var rocketRecoil = CreateDotProject(PositionType.Vest,
                new DotPoint[] {
                    new DotPoint(0, 100), new DotPoint(1, 90), new DotPoint(2, 80),
                    new DotPoint(10, 70), new DotPoint(11, 80), new DotPoint(12, 70)
                }, 600);
            Register("weapon_rocket_recoil", rocketRecoil);
        }

        private static void RegisterVehicleEffects()
        {
            var jalopyEngine = CreateDotProject(PositionType.VestBack,
                new DotPoint[] {
                    new DotPoint(10, 30), new DotPoint(11, 40), new DotPoint(12, 50),
                    new DotPoint(13, 40), new DotPoint(14, 30)
                }, 500);
            Register("vehicle_jalopy_engine", jalopyEngine);

            var jalopyBoost = CreateDotProject(PositionType.VestBack,
                new DotPoint[] {
                    new DotPoint(10, 80), new DotPoint(11, 90), new DotPoint(12, 100),
                    new DotPoint(13, 90), new DotPoint(14, 80), new DotPoint(15, 70)
                }, 800);
            Register("vehicle_jalopy_boost", jalopyBoost);

            var airboatHover = CreateDotProject(PositionType.Vest,
                new DotPoint[] {
                    new DotPoint(4, 25), new DotPoint(14, 25), new DotPoint(9, 20), new DotPoint(19, 20)
                }, 300);
            Register("vehicle_airboat_hover", airboatHover);

            var vehicleCollision = CreateDotProject(PositionType.Vest,
                new DotPoint[] {
                    new DotPoint(2, 100), new DotPoint(3, 100), new DotPoint(4, 100),
                    new DotPoint(5, 100), new DotPoint(6, 100)
                }, 300);
            Register("vehicle_collision", vehicleCollision);
        }

        private static void RegisterEnvironmentalEffects()
        {
            var explosionShockwave = CreatePathProject(PositionType.Vest,
                new PathPoint[] {
                    new PathPoint(0.5f, 0.2f, 100),
                    new PathPoint(0.3f, 0.4f, 80),
                    new PathPoint(0.7f, 0.4f, 80),
                    new PathPoint(0.2f, 0.6f, 60),
                    new PathPoint(0.8f, 0.6f, 60),
                    new PathPoint(0.1f, 0.8f, 40),
                    new PathPoint(0.9f, 0.8f, 40)
                }, 1000);
            Register("explosion_shockwave", explosionShockwave);

            var teleporter = CreatePathProject(PositionType.Vest,
                new PathPoint[] {
                    new PathPoint(0.5f, 0.1f, 60),
                    new PathPoint(0.8f, 0.3f, 70),
                    new PathPoint(0.8f, 0.7f, 80),
                    new PathPoint(0.5f, 0.9f, 90),
                    new PathPoint(0.2f, 0.7f, 80),
                    new PathPoint(0.2f, 0.3f, 70),
                    new PathPoint(0.5f, 0.1f, 60)
                }, 2000);
            Register("teleporter_effect", teleporter);

            var hevPowerUp = CreatePathProject(PositionType.Vest,
                new PathPoint[] {
                    new PathPoint(0.5f, 0.9f, 40),
                    new PathPoint(0.5f, 0.7f, 60),
                    new PathPoint(0.5f, 0.5f, 80),
                    new PathPoint(0.5f, 0.3f, 100),
                    new PathPoint(0.5f, 0.1f, 80)
                }, 1500);
            Register("hev_powerup", hevPowerUp);

            var headcrabAttach = CreateDotProject(PositionType.Head,
                new DotPoint[] {
                    new DotPoint(2, 100), new DotPoint(3, 100), new DotPoint(4, 100),
                    new DotPoint(5, 90), new DotPoint(6, 90)
                }, 800);
            Register("headcrab_attach", headcrabAttach);
        }

        private static void RegisterNPCEffects()
        {
            var psychicAttack = CreatePathProject(PositionType.Head,
                new PathPoint[] {
                    new PathPoint(0.5f, 0.5f, 60),
                    new PathPoint(0.3f, 0.3f, 80),
                    new PathPoint(0.7f, 0.7f, 80),
                    new PathPoint(0.5f, 0.5f, 100)
                }, 1200);
            Register("npc_psychic_attack", psychicAttack);

            var barnacleGrab = CreatePathProject(PositionType.VestFront,
                new PathPoint[] {
                    new PathPoint(0.5f, 0.8f, 70),
                    new PathPoint(0.5f, 0.6f, 80),
                    new PathPoint(0.5f, 0.4f, 90),
                    new PathPoint(0.5f, 0.2f, 100)
                }, 2000);
            Register("npc_barnacle_grab", barnacleGrab);

            var sonicAttack = CreatePathProject(PositionType.Vest,
                new PathPoint[] {
                    new PathPoint(0.5f, 0.5f, 80),
                    new PathPoint(0.3f, 0.5f, 70),
                    new PathPoint(0.7f, 0.5f, 70),
                    new PathPoint(0.2f, 0.5f, 60),
                    new PathPoint(0.8f, 0.5f, 60),
                    new PathPoint(0.1f, 0.5f, 50),
                    new PathPoint(0.9f, 0.5f, 50)
                }, 1500);
            Register("npc_houndeye_sonic", sonicAttack);

            var npcMeleeHit = CreateDotProject(PositionType.VestFront,
                new DotPoint[] {
                    new DotPoint(3, 90), new DotPoint(4, 100), new DotPoint(5, 90)
                }, 250);
            Register("npc_melee_hit", npcMeleeHit);
        }

        private static Project CreateDotProject(PositionType position, DotPoint[] points, int duration)
        {
            var project = new Project();
            project.Tracks = new Track[] {
                new Track {
                    Effects = new HapticEffect[] {
                        new HapticEffect {
                            StartTime = 0,
                            OffsetTime = 0,
                            Modes = new Dictionary<string, HapticEffectMode> {
                                { position.ToString(), new HapticEffectMode {
                                    Mode = FeedbackMode.DOT_MODE,
                                    DotMode = new DotMode {
                                        DotConnected = false,
                                        Feedback = points.Select(p => new Bhaptics.Tact.DotModeObjectCollection {
                                            StartTime = 0,
                                            EndTime = duration,
                                            PointList = new Bhaptics.Tact.DotModeObject[] {
                                                new Bhaptics.Tact.DotModeObject {
                                                    Index = p.Index,
                                                    Intensity = p.Intensity
                                                }
                                            }
                                        }).ToArray()
                                    }
                                }}
                            }
                        }
                    }
                }
            };
            return project;
        }

        private static Project CreatePathProject(PositionType position, PathPoint[] points, int duration)
        {
            var project = new Project();
            project.Tracks = new Track[] {
            new Track {
                Effects = new HapticEffect[] {
                    new HapticEffect {
                        StartTime = 0,
                        OffsetTime = 0,
                        Modes = new Dictionary<string, HapticEffectMode> {
                            { position.ToString(), new HapticEffectMode {
                                Mode = FeedbackMode.PATH_MODE,
                                PathMode = new PathMode {
                                    Feedback = new Bhaptics.Tact.PathModeObjectCollection[] {
                                        new Bhaptics.Tact.PathModeObjectCollection {
                                            PointList = points.Select((p, i) => new Bhaptics.Tact.PathModeObject {
                                                Time = (int)(((float)i / (points.Length - 1)) * duration),
                                                X = p.X,
                                                Y = p.Y,
                                                Intensity = p.Intensity
                                            }).ToArray()
                                        }
                                    }
                                }
                            }}
                        }
                    }
                }
            }
        };
            return project;
        }

        private static void TriggerControllerVibration(string key, PositionType position, DotPoint[] points, int duration)
        {
            if (!_controllerVibrationEnabled) return;

            var (leftIntensity, rightIntensity) = CalculateControllerIntensity(position, points);
            float durationSeconds = duration / 1000f;

            if (leftIntensity > 0)
                VibrationManager.Vibrate(durationSeconds, 1f, leftIntensity, true);
            if (rightIntensity > 0)
                VibrationManager.Vibrate(durationSeconds, 1f, rightIntensity, false);
        }

        private static void TriggerControllerVibration(string key, PositionType position, PathPoint[] points, int duration)
        {
            if (!_controllerVibrationEnabled) return;

            var (leftIntensity, rightIntensity) = CalculateControllerIntensity(position, points);
            float durationSeconds = duration / 1000f;

            if (leftIntensity > 0)
                VibrationManager.Vibrate(durationSeconds, 1f, leftIntensity, true);
            if (rightIntensity > 0)
                VibrationManager.Vibrate(durationSeconds, 1f, rightIntensity, false);
        }

        private static void TriggerControllerVibration(string key, PositionType position, Bhaptics.Tact.DotModeObject[] objects, int duration)
        {
            if (!_controllerVibrationEnabled) return;

            var dotPoints = objects.Select(obj => new DotPoint(obj.Index, (int)obj.Intensity)).ToArray();
            var (leftIntensity, rightIntensity) = CalculateControllerIntensity(position, dotPoints);
            float durationSeconds = duration / 1000f;

            if (leftIntensity > 0)
                VibrationManager.Vibrate(durationSeconds, 1f, leftIntensity, true);
            if (rightIntensity > 0)
                VibrationManager.Vibrate(durationSeconds, 1f, rightIntensity, false);
        }

        private static void TriggerControllerVibration(string key, PositionType position, Bhaptics.Tact.PathModeObject[] objects, int duration)
        {
            if (!_controllerVibrationEnabled) return;

            var pathPoints = objects.Select(obj => new PathPoint(obj.X, obj.Y, (int)obj.Intensity)).ToArray();
            var (leftIntensity, rightIntensity) = CalculateControllerIntensity(position, pathPoints);
            float durationSeconds = duration / 1000f;

            if (leftIntensity > 0)
                VibrationManager.Vibrate(durationSeconds, 1f, leftIntensity, true);
            if (rightIntensity > 0)
                VibrationManager.Vibrate(durationSeconds, 1f, rightIntensity, false);
        }


        private static (float leftIntensity, float rightIntensity) CalculateControllerIntensity(PositionType position, DotPoint[] points)
        {
            float leftIntensity = 0f;
            float rightIntensity = 0f;
            float maxIntensity = points.Length > 0 ? points.Max(p => p.Intensity) : 0f;

            switch (position)
            {
                case PositionType.HandL:
                case PositionType.ForearmL:
                case PositionType.GloveLeft:
                    leftIntensity = maxIntensity / 100f;
                    break;
                case PositionType.HandR:
                case PositionType.ForearmR:
                case PositionType.GloveRight:
                    rightIntensity = maxIntensity / 100f;
                    break;
                case PositionType.Vest:
                case PositionType.VestFront:
                case PositionType.VestBack:
                    foreach (var point in points)
                    {
                        if (point.Index < 10)
                            leftIntensity = Math.Max(leftIntensity, point.Intensity / 100f);
                        else
                            rightIntensity = Math.Max(rightIntensity, point.Intensity / 100f);
                    }
                    break;
                case PositionType.Head:
                    leftIntensity = rightIntensity = maxIntensity / 200f;
                    break;
                default:
                    leftIntensity = rightIntensity = maxIntensity / 150f;
                    break;
            }

            return (Math.Min(leftIntensity, 1f), Math.Min(rightIntensity, 1f));
        }

        private static (float leftIntensity, float rightIntensity) CalculateControllerIntensity(PositionType position, PathPoint[] points)
        {
            float leftIntensity = 0f;
            float rightIntensity = 0f;
            float maxIntensity = points.Length > 0 ? points.Max(p => p.Intensity) : 0f;

            switch (position)
            {
                case PositionType.HandL:
                case PositionType.ForearmL:
                case PositionType.GloveLeft:
                    leftIntensity = maxIntensity / 100f;
                    break;
                case PositionType.HandR:
                case PositionType.ForearmR:
                case PositionType.GloveRight:
                    rightIntensity = maxIntensity / 100f;
                    break;
                case PositionType.Vest:
                case PositionType.VestFront:
                case PositionType.VestBack:
                    foreach (var point in points)
                    {
                        if (point.X < 0.5f)
                            leftIntensity = Math.Max(leftIntensity, point.Intensity / 100f);
                        else
                            rightIntensity = Math.Max(rightIntensity, point.Intensity / 100f);
                    }
                    break;
                case PositionType.Head:
                    leftIntensity = rightIntensity = maxIntensity / 200f;
                    break;
                default:
                    leftIntensity = rightIntensity = maxIntensity / 150f;
                    break;
            }

            return (Math.Min(leftIntensity, 1f), Math.Min(rightIntensity, 1f));
        }

        public static void Register(string key, Project project)
        {
            _player?.Register(key, project);
            if (Instance != null)
            {
                Instance.RegisteredProjects[key] = project;
            }
        }

        public static void Play(string key)
        {
            _player?.SubmitRegistered(key);
            if (Instance != null && Instance.RegisteredProjects.TryGetValue(key, out var project))
            {
                foreach (var track in project.Tracks)
                {
                    foreach (var effect in track.Effects)
                    {
                        foreach (var mode in effect.Modes)
                        {
                            if (mode.Value.Mode == FeedbackMode.DOT_MODE)
                            {
                                TriggerControllerVibration(key, Enum.Parse<PositionType>(mode.Key), mode.Value.DotMode.Feedback.SelectMany(f => f.PointList).ToArray(), effect.StartTime + effect.OffsetTime);
                            }
                            else if (mode.Value.Mode == FeedbackMode.PATH_MODE)
                            {
                                TriggerControllerVibration(key, Enum.Parse<PositionType>(mode.Key), mode.Value.PathMode.Feedback.SelectMany(f => f.PointList).ToArray(), effect.StartTime + effect.OffsetTime);
                            }
                        }
                    }
                }
            }
        }

        public static void PlayVestRotation(string key, float angle, float yOffset)
        {
            _player?.SubmitRegisteredVestRotation(key, new RotationOption(angle, yOffset));
        }

        public static void PlayPath(string key, PositionType position, List<PathPoint> points, int duration)
        {
            _player?.Submit(key, position, points, duration);
            TriggerControllerVibration(key, position, points.ToArray(), duration);
        }

        public static void PlayDot(string key, PositionType position, DotPoint point, int duration)
        {
            _player?.Submit(key, position, point, duration);
            TriggerControllerVibration(key, position, new DotPoint[] { point }, duration);
        }

        public static void PlayBytes(string key, PositionType position, byte[] bytes, int duration)
        {
            _player?.Submit(key, position, bytes, duration);
        }

        public static void TurnOff()
        {
            _player?.TurnOff();
        }

        public static void TurnOff(string key)
        {
            _player?.TurnOff(key);
        }

        public static bool IsActive(PositionType position)
        {
            return _player?.IsActive(position) ?? false;
        }

        public static bool IsPlaying(string key = null)
        {
            return key == null ? (_player?.IsPlaying() ?? false) : (_player?.IsPlaying(key) ?? false);
        }

        public static class GPhysHaptics
        {
            public static void PlayDamageHaptic(GTHealth.DamageType damageType, float damageAmount)
            {
                string hapticKey = damageAmount switch
                {
                    < 10f => "damage_light",
                    < 30f => "damage_medium",
                    _ => "damage_heavy"
                };

                hapticKey = damageType switch
                {
                    GTHealth.DamageType.Shock => "damage_shock",
                    GTHealth.DamageType.Burn => "damage_burn",
                    GTHealth.DamageType.Poison => "damage_poison",
                    GTHealth.DamageType.NerveGas => "damage_poison",
                    _ => hapticKey
                };

                Play(hapticKey);

                if (_controllerVibrationEnabled)
                {
                    VibrationManager.DamageVibration(damageAmount);
                }
            }

            public static void PlayWeaponHaptic(string weaponType, string action)
            {
                string hapticKey = $"weapon_{weaponType}_{action}";
                Play(hapticKey);
            }

            public static void PlayVehicleHaptic(string vehicleType, string action)
            {
                string hapticKey = $"vehicle_{vehicleType}_{action}";
                Play(hapticKey);
            }

            public static void PlayNPCHaptic(string npcType, string action)
            {
                string hapticKey = $"npc_{npcType}_{action}";
                Play(hapticKey);
            }

            public static void PlayEnvironmentalHaptic(string effectType)
            {
                Play(effectType);
            }
        }
    }

    public class DotModeObjectCollection
    {
        public int StartTime { get; set; }
        public int EndTime { get; set; }
        public List<DotModeObject> PointList { get; set; }
    }

    public class DotModeObject
    {
        public int Index { get; set; }
        public int Intensity { get; set; }
    }

    public class PathModeObjectCollection
    {
        public int StartTime { get; set; }
        public int EndTime { get; set; }
        public List<PathModeObject> PointList { get; set; }
    }

    public class PathModeObject
    {
        public int Time { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public int Intensity { get; set; }
        public int MotorCount { get; set; }
    }
}
