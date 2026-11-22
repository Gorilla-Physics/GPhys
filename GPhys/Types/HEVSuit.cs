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
using GPhys.Types.Maps;
using GPhys.Types.Objects;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;
using Random = UnityEngine.Random;

namespace GPhys.Types
{
    public class HEVSuit : Singleton<HEVSuit>
    {
        public class GroundDetector : MonoBehaviour
        {
            private GTPlayer player;
            public bool IsGrounded { get; private set; }
            public float GroundDistance { get; private set; }
            public Vector3 GroundNormal { get; private set; }
            internal RaycastHit GroundHit { get; private set; }

            public float groundCheckDistance = 0.5f;
            public float raycastOffset = 0.2f;
            public float sphereCastRadius = 0.45f;
            public LayerMask groundLayers;
            public LayerMask additionalGroundLayers;
            public float coyoteTime = 0f;

            private float lastGroundedTime;
            private List<Collider> ignoredColliders = new List<Collider>();
            private bool wasGroundedLastFrame = false;

            private void Start()
            {
                player = GTPlayer.Instance;
                if (groundLayers == 0)
                {
                    groundLayers = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
                }

                var playerColliders = player.GetComponentsInChildren<Collider>();
                ignoredColliders.AddRange(playerColliders);

                GroundDistance = float.MaxValue;
                GroundNormal = Vector3.up;
            }

            private void Update()
            {
                CheckGround();

                if (IsGrounded)
                {
                    lastGroundedTime = Time.time;
                    if (!wasGroundedLastFrame)
                    {
                        wasGroundedLastFrame = true;
                    }
                }
                else
                {
                    wasGroundedLastFrame = false;
                }
            }

            private void CheckGround()
            {
                Vector3 rayStart = player.transform.position;
                RaycastHit hit;
                bool hitSomething = false;

                if (Physics.SphereCast(rayStart, sphereCastRadius, Vector3.down, out hit,
                    groundCheckDistance, groundLayers | additionalGroundLayers))
                {
                    if (!ignoredColliders.Contains(hit.collider))
                    {
                        IsGrounded = true;
                        GroundDistance = hit.distance;
                        GroundNormal = hit.normal;
                        hitSomething = true;
                    }
                }

                if (!hitSomething && Physics.Raycast(rayStart, Vector3.down, out hit,
                    groundCheckDistance + raycastOffset, groundLayers | additionalGroundLayers))
                {
                    if (!ignoredColliders.Contains(hit.collider))
                    {
                        IsGrounded = true;
                        GroundDistance = hit.distance;
                        GroundNormal = hit.normal;
                        hitSomething = true;
                    }
                }

                GroundHit = hitSomething ? hit : default;
                if (!hitSomething)
                {
                    if (Time.time - lastGroundedTime <= coyoteTime)
                    {
                        IsGrounded = true;
                    }
                    else
                    {
                        IsGrounded = false;
                        GroundDistance = float.MaxValue;
                        GroundNormal = Vector3.up;
                    }
                }
            }

            public bool InCoyoteTime()
            {
                return Time.time - lastGroundedTime <= coyoteTime;
            }

            public bool JustLanded()
            {
                return IsGrounded && !wasGroundedLastFrame;
            }
        }
        public enum SuitIntroStage
        {
            None,
            Logon,
            HighImpactReactiveArmor,
            AtmosphericMonitor,
            AutoMedic,
            VitalSign, // show the health status
        }

        public enum ColliderMode : UInt32
        {
            Default = 0,
            CollideAll = 1,
            CollideNone = 2,
        }
        public ColliderMode mode = ColliderMode.Default;

        public AudioSource soundPlayer;
        public Dictionary<string, AudioClip> soundEffects = new Dictionary<string, AudioClip>();
        public Dictionary<AudioClip, string> captionTokens = new Dictionary<AudioClip, string>();
        public List<HEVExtension> extensions = new List<HEVExtension>();

        private Queue<HEVSuitSequence> scheduledSequences = new Queue<HEVSuitSequence>();
        private bool sequencePlaying = false;

        public bool hevEquiped = false;

        public Dictionary<string, HEVSuitSequence> predefinedSequences = new Dictionary<string, HEVSuitSequence>();
        public SuitIntroStage currentIntroStage = SuitIntroStage.None;

        public bool wasHandBehindBackLastFrame = false;

        public HEVHand leftHEVHand;
        public HEVHand rightHEVHand;
        public HandPairs HEVHands => new HandPairs(leftHEVHand, rightHEVHand);

        public bool debugHands = false;

        public bool isPCOrConsoleMode = false;
        public bool wasPCConsoleBefore = false;

        private float _lastJumpPressTime = -1f;
        private float _lastJumpTime = -1f;
        private float _jumpBufferTime = 0.15f;
        private float _jumpCooldown = 0.1f;
        private bool _oldJumpButton = false;

        private float _jumpSpeed = 6.8f;
        private float _groundAccelerate = 10f;
        private float _airAccelerate = 12f;
        private float _airSpeedCap = 1.8f;
        private float _friction = 6f;
        private float _stopSpeed = 1.5f;
        private float _gravity = 20f;

        private float _maxSpeed = 7.0f;
        private float _crouchSpeedMult = 0.5f;
        private float _bHopForce = 6f;
        private float _bHopEnabled_accel = 30f;
        private float _bHopMaxSpeed = 10f;

        private bool _isCrouching = false;
        private bool _canMove = true;
        private bool _isMoving = false;
        private bool _debug = false;
        private float _speed = 3.0f;
        private float _bobRotationTime = 0f;
        private Quaternion _baseHeadRotation = Quaternion.identity;
        private float _ScrollAmountCurrent = 0f;
        private float _scrollSpeed = 0.05f;
        private Vector3 currentVelocity = Vector3.zero;
        private bool isEmoting = false;
        private GroundDetector groundDetector;

        private float _strafeAcceleration = 12f;
        private float _maxAirStrafeSpeed = 6f;
        private float _airStrafeAcceleration = 8f;
        private float _groundAcceleration = 18f;
        private float _airAcceleration = 6f;
        private bool _bHopEnabled = true;
        private bool _strafingEnabled = true;
        private bool _ignoreFreeze = false;
        private int _TransparentFX = 1;
        private int _IgnoreRaycast = 2;
        private int _Zone = 3;
        private int _GorillaTrigger = 4;
        private int _GorillaBoundary = 5;
        private int _GorillaCosmetics = 6;
        private int _GorillaParticle = 7;
        public bool overrideMouseCentre = false;
        public bool overrideMouseCentreValue = false;
        public bool overrideShowMouse = false;
        public bool overrideShowMouseValue = false;
        public bool overrideMousePosition = false;
        public Vector2 mouseOverridePosition = Vector2.zero;

        public enum DeathSoundType
        {
            GPhys,
            ClassicHEV,
            Combine,
        }

        public DeathSoundType deathSoundType = DeathSoundType.GPhys;

        public AudioSource GeigerSource;
        public AudioClip[] GeigerClipsLow;
        public AudioClip[] GeigerClipsHigh;

        public const float GEIGERDELAY = 0.25f;
        public float m_flgeigerRange = 1000f;
        public float m_flgeigerDelay;
        public int m_igeigerRangePrev;
        private float m_flLastSoundTestTime = 0f;
        public int m_iGeigerRange;

        public AudioClip[] ConcreteSounds;
        public AudioClip[] DirtSounds;
        public AudioClip[] GrassSounds;
        public AudioClip[] GravelSounds;
        public AudioClip[] MetalSounds;
        public AudioClip[] MetalGrateSounds;
        public AudioClip[] MudSounds;
        public AudioClip[] SandSounds;
        public AudioClip[] SloshSounds;
        public AudioClip[] TileSounds;
        public AudioClip[] WoodSounds;
        public AudioClip[] WoodPanelSounds;
        public AudioClip[] HardBootGenericSounds;
        public AudioClip[] SoftShoeGenericSounds;
        public AudioClip[] ChainlinkSounds;
        public AudioClip[] DuctSounds;
        public AudioClip[] LadderSounds;
        public AudioClip[] WadeSounds;

        private float lastFootstepTime = 0f;
        private float footstepDelay = 0.4f;

        public List<Collider> allBodyColliders;
        public Dictionary<Collider, LayerMask[]> colliderLayers; // 2 layers
        public LayerMask enabledGTPLayers;

        private Vector3 noclipVelocity = Vector3.zero;
        private Vector3 noclipVelocitySmoothDamp = Vector3.zero;

        public GConsole.ConVar noclip = new GConsole.ConVar("noclip", "0", "You dont clip");

        public Squad currentSquad = null;

        public GPhysHoldable[] allHoldables;
        public GPhysHoldable currentHoldable;

        public void SetSquad(Squad squad)
        {
            currentSquad = squad;
            // lets also override the leader, we're the most important after all.
            if (squad != null)
            {
                squad.SetLeader(new Squad.Member(Abstracts.GNPC.GlobalGorillaTransform, this));
            }
        }

        public void ClearSquad()
        {
            currentSquad = null;
        }

        public void PlaySound(string name, float pitch = 1f, bool showCaption = false)
        {
            if (soundEffects.TryGetValue(name, out AudioClip clip))
            {
                soundPlayer.pitch = pitch;
                soundPlayer.clip = clip;
                soundPlayer.Play();
                if (captionTokens.ContainsKey(clip))
                {
                    if (showCaption)
                    {
                        VRGUI.Instance.ShowCaptionsText(
                            captionTokens.ContainsKey(clip) ? captionTokens[clip] : name,
                            Color.orange,
                            clip.length
                        );
                    }
                }
            }
            else
            {
                Debug.LogWarning($"Sound '{name}' not found in HEVSuit sound effects.");
            }
        }

        public void PlaySound(int index, float pitch = 1f)
        {
            if (index < 0 || index >= soundEffects.Count)
            {
                Debug.LogWarning($"Sound index '{index}' is out of range.");
                return;
            }

            soundPlayer.pitch = pitch;
            var clip = soundEffects.ElementAt(index).Value;
            soundPlayer.clip = clip;
            soundPlayer.Play();
        }

        public void PlaySound(AudioClip clip, float pitch = 1f)
        {
            soundPlayer.pitch = pitch;
            soundPlayer.PlayOneShot(clip);
        }

        /* void CBasePlayer::UpdateGeigerCounter( void )
{
	byte range;

	// delay per update ie: don't flood net with these msgs
	if (gpGlobals->curtime < m_flgeigerDelay)
		return;

	m_flgeigerDelay = gpGlobals->curtime + GEIGERDELAY;
		
	// send range to radition source to client
	range = (byte) clamp(Floor2Int(m_flgeigerRange / 4), 0, 255);

	// This is to make sure you aren't driven crazy by geiger while in the airboat
	if ( IsInAVehicle() )
	{
		range = clamp( (int)range * 4, 0, 255 );
	}

	if (range != m_igeigerRangePrev)
	{
		m_igeigerRangePrev = range;

		CSingleUserRecipientFilter user( this );
		user.MakeReliable();
		UserMessageBegin( user, "Geiger" );
			WRITE_BYTE( range );
		MessageEnd();
	}

	// reset counter and semaphore
	if (!random->RandomInt(0,3))
	{
		m_flgeigerRange = 1000;
	}
}

        */
        public void UpdateGeigerCounter()
        {
            int range;

            // delay per update ie: don't flood net with these msgs
            if (Time.time < m_flgeigerDelay)
                return;

            m_flgeigerDelay = Time.time + GEIGERDELAY;

            // send range to radition source to client
            range = Math.Clamp(MathLib.Floor2Int(m_flgeigerRange), 0, 255);

            // This is to make sure you aren't driven crazy by geiger while in the airboat
            if (GPhysGorTag.isInVehicle)
            {
                range = Math.Clamp((int)range * 4, 0, 255);
            }

            if (range != m_igeigerRangePrev)
            {
                m_igeigerRangePrev = range;
                m_iGeigerRange = range;
            }

            // reset counter and semaphore
            if (RandomInt(0, 3) == 0)
            {
                m_flgeigerRange = 1000;
            }
        }

        private void PaintGeigerAudio()
        {
            int pct = 0;
            float flvol = 0f;
            bool highsound = false;

            if (Time.time - m_flLastSoundTestTime < 0.06f)
            {
                return;
            }
            m_flLastSoundTestTime = Time.time;

            if (m_iGeigerRange > 25)
            {
                pct = 0; // No sound if farther than 25 units
            }
            else if (m_iGeigerRange > 20)
            {
                pct = 10;
                flvol = 0.2f;
            }
            else if (m_iGeigerRange > 15)
            {
                pct = 30;
                flvol = 0.3f;
                highsound = true;
            }
            else if (m_iGeigerRange > 10)
            {
                pct = 60;
                flvol = 0.4f;
                highsound = true;
            }
            else if (m_iGeigerRange > 5)
            {
                pct = 90;
                flvol = 0.5f;
                highsound = true;
            }
            else
            {
                pct = 120;
                flvol = 0.6f;
                highsound = true;
            }

            int randomVolFactor = Random.Range(0, 128);
            flvol = (flvol * randomVolFactor / 255f) + 0.25f;

            if (Random.Range(0, 128) < pct)
            {
                AudioClip clipToPlay = null;

                if (highsound)
                {
                    if (GeigerClipsHigh != null && GeigerClipsHigh.Length > 0)
                    {
                        clipToPlay = GeigerClipsHigh[Random.Range(0, GeigerClipsHigh.Length)];
                    }
                }
                else
                {
                    if (GeigerClipsLow != null && GeigerClipsLow.Length > 0)
                    {
                        clipToPlay = GeigerClipsLow[Random.Range(0, GeigerClipsLow.Length)];
                    }
                }

                if (clipToPlay != null && GeigerSource != null)
                {
                    GeigerSource.PlayOneShot(clipToPlay, flvol);
                }
            }
        }
        public void NotifyNearbyRadiationSource(float flRange)
        {
            // if player's current geiger counter range is larger
            // than range to this trigger hurt, reset player's
            // geiger counter range 

            if (m_flgeigerRange >= flRange)
                m_flgeigerRange = flRange;
        }

        public void Start()
        {
            if (Plugin.HEVDeathSound != null)
            {
                deathSoundType = Plugin.HEVDeathSound.Value;
            }
            predefinedSequences.Add("logon", new HEVSuitSequence().AddStep("bell").AddStep("_period").AddStep("hev_logon").AddStep("_comma").AddStep("powerarmor_on").AddStep("_comma")
                .AddStep("atmospherics_on").AddStep("_comma").AddStep("vitalsigns_on").AddStep("_comma")
                .AddStep("automedic_on").AddStep("_comma").AddStep("weaponselect_on").AddStep("_comma").
                AddStep("munitionview_on").AddStep("_comma").AddStep("communications_on").AddStep("_comma").AddStep("safe_day"));
            predefinedSequences.Add("logon_short", new HEVSuitSequence().AddStep("bell").AddStep("_period").AddStep("hev_logon"));

            predefinedSequences.Add("powerup", new HEVSuitSequence().AddStep("battery_pickup").AddStep("power_level_is"));

            Instantiate(PrecacheAsset<GameObject>("WeaponSelect_P")).AddComponent<GWeaponSelect>();
            Instantiate(PrecacheAsset<GameObject>("OptionsMenu_P")).AddComponent<OptionsMenu>();

            leftHEVHand = new HEVHand(true, GTPlayer.Instance.LeftHand.controllerTransform);
            rightHEVHand = new HEVHand(false, GTPlayer.Instance.RightHand.controllerTransform);

            // setup stuff
            groundDetector = GorillaTagger.Instance.AddComponent<GroundDetector>();
            groundDetector.groundLayers = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

            ConcreteSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("concrete1"), PrecacheAsset<AudioClip>("concrete2"),
        PrecacheAsset<AudioClip>("concrete3"), PrecacheAsset<AudioClip>("concrete4")
    };
            DirtSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("dirt1"), PrecacheAsset<AudioClip>("dirt2"),
        PrecacheAsset<AudioClip>("dirt3"), PrecacheAsset<AudioClip>("dirt4")
    };
            GrassSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("grass1"), PrecacheAsset<AudioClip>("grass2"),
        PrecacheAsset<AudioClip>("grass3"), PrecacheAsset<AudioClip>("grass4")
    };
            GravelSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("gravel1"), PrecacheAsset<AudioClip>("gravel2"),
        PrecacheAsset<AudioClip>("gravel3"), PrecacheAsset<AudioClip>("gravel4")
    };
            MetalSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("metal1"), PrecacheAsset<AudioClip>("metal2"),
        PrecacheAsset<AudioClip>("metal3"), PrecacheAsset<AudioClip>("metal4")
    };
            MetalGrateSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("metalgrate1"), PrecacheAsset<AudioClip>("metalgrate2"),
        PrecacheAsset<AudioClip>("metalgrate3"), PrecacheAsset<AudioClip>("metalgrate4")
    };
            MudSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("mud1"), PrecacheAsset<AudioClip>("mud2"),
        PrecacheAsset<AudioClip>("mud3"), PrecacheAsset<AudioClip>("mud4")
    };
            SandSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("sand1"), PrecacheAsset<AudioClip>("sand2"),
        PrecacheAsset<AudioClip>("sand3"), PrecacheAsset<AudioClip>("sand4")
    };
            SloshSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("slosh1"), PrecacheAsset<AudioClip>("slosh2"),
        PrecacheAsset<AudioClip>("slosh3"), PrecacheAsset<AudioClip>("slosh4")
    };
            TileSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("tile1"), PrecacheAsset<AudioClip>("tile2"),
        PrecacheAsset<AudioClip>("tile3"), PrecacheAsset<AudioClip>("tile4")
    };
            WoodSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("wood1"), PrecacheAsset<AudioClip>("wood2"),
        PrecacheAsset<AudioClip>("wood3"), PrecacheAsset<AudioClip>("wood4")
    };
            WoodPanelSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("woodpanel1"), PrecacheAsset<AudioClip>("woodpanel2"),
        PrecacheAsset<AudioClip>("woodpanel3"), PrecacheAsset<AudioClip>("woodpanel4")
    };
            HardBootGenericSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("hardboot_generic1"), PrecacheAsset<AudioClip>("hardboot_generic2"),
        PrecacheAsset<AudioClip>("hardboot_generic3"), PrecacheAsset<AudioClip>("hardboot_generic4"),
        PrecacheAsset<AudioClip>("hardboot_generic5"), PrecacheAsset<AudioClip>("hardboot_generic6"),
        PrecacheAsset<AudioClip>("hardboot_generic7"), PrecacheAsset<AudioClip>("hardboot_generic8"),
        PrecacheAsset<AudioClip>("hardboot_generic9")
    };
            SoftShoeGenericSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("softshoe_generic1"), PrecacheAsset<AudioClip>("softshoe_generic2"),
        PrecacheAsset<AudioClip>("softshoe_generic4"), PrecacheAsset<AudioClip>("softshoe_generic5"),
        PrecacheAsset<AudioClip>("softshoe_generic6"), PrecacheAsset<AudioClip>("softshoe_generic7"),
        PrecacheAsset<AudioClip>("softshoe_generic8")
    };
            ChainlinkSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("chainlink1"), PrecacheAsset<AudioClip>("chainlink2"),
        PrecacheAsset<AudioClip>("chainlink3"), PrecacheAsset<AudioClip>("chainlink4")
    };
            DuctSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("duct1"), PrecacheAsset<AudioClip>("duct2"),
        PrecacheAsset<AudioClip>("duct3"), PrecacheAsset<AudioClip>("duct4")
    };
            LadderSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("ladder1"), PrecacheAsset<AudioClip>("ladder2"),
        PrecacheAsset<AudioClip>("ladder3"), PrecacheAsset<AudioClip>("ladder4")
    };
            WadeSounds = new AudioClip[] {
        PrecacheAsset<AudioClip>("wade1"), PrecacheAsset<AudioClip>("wade2"),
        PrecacheAsset<AudioClip>("wade3"), PrecacheAsset<AudioClip>("wade4")
    };

            this.DelayedActionFrames(5, () =>
            {
                GWeaponSelect.Instance.AddItem("", -1); // hands
                GWeaponSelect.Instance.AddItem("ToolGun", 0);
                GWeaponSelect.Instance.AddItem("Pistol", 1);
                GWeaponSelect.Instance.AddItem("AR2", 2);
                GWeaponSelect.Instance.AddItem("Gravity Gun", 3);
                GWeaponSelect.Instance.AddItem("Physics Gun", 4);
                GWeaponSelect.Instance.AddItem("Tau Cannon", 5);
                GWeaponSelect.Instance.AddItem("Rocket Launcher", 6);
                GWeaponSelect.Instance.AddItem("SMG", 7);
                GWeaponSelect.Instance.AddItem("Displacer Cannon", 8);
                GWeaponSelect.Instance.AddItem("Stasis Cannon", 9);
                GWeaponSelect.Instance.AddItem("Bugbait", 10);

                // load weapons
                allHoldables = new GPhysHoldable[]
                {
                    // ALSO UPDATE PHYSNETWORKING Initialize()!!!! 
                    Plugin.Instance.SpawnToolGun().GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnPistol().GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnAR2().GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnGravGun().GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnPhysGun().GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnTauCannon().GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnRocketLauncher().GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnSMG().GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnDisplacerCannon().GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnStasisCannon().GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnBugbait().GetComponent<GPhysHoldable>(),
                };
            });
        }

        public void RegisterCustomHoldable(GPhysHoldable holdable, string name)
        {
            if (holdable == null)
            {
                Debug.LogWarning($"Attempted to register a null holdable with name '{name}'.");
                return;
            }
            if (string.IsNullOrEmpty(name))
            {
                Debug.LogWarning("Attempted to register a holdable with an empty or null name.");
                return;
            }
            if (allHoldables.Contains(holdable))
            {
                Debug.LogWarning($"Holdable '{name}' is already registered.");
                return;
            }
            var newHoldables = new List<GPhysHoldable>(allHoldables) { holdable };
            allHoldables = newHoldables.ToArray();
            GWeaponSelect.Instance.AddItem(name, allHoldables.Length - 1);
        }

        public void SetHoldable(GPhysHoldable h)
        {
            if (currentHoldable != null)
                currentHoldable.OnDeselect();

            if (h != null)
                h.OnSelect();

            currentHoldable = h;
        }

        public void NoHoldable()
        {
            currentHoldable.OnDeselect();
        }

        public void Heal(float health, float currentHealth)
        {
            string[] healthTokens = GetHealth(health);
            HEVSuitSequence heal = predefinedSequences["powerup"].Clone();
            for (int i = 0; i < healthTokens.Length; i++)
            {
                heal.AddStep(healthTokens[i]);
            }
            heal.AddStep("percent");
            PlaySequenceScheduled(heal, true, false);
        }

        // chatgpt gang
        public string[] GetHealth(float targ)
        {
            // Converts a float health value to a string array of spoken number tokens.
            // For example, 1 -> ["one"], 10 -> ["ten"], 100 -> ["one", "hundred"]
            int value = Mathf.RoundToInt(targ);
            if (value < 0) value = 0;
            if (value > 999) value = 999;

            // Simple English number words for 0-19, tens, and hundreds
            string[] units = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine",
                               "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen" };
            string[] tens = { "", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety" };

            List<string> tokens = new List<string>();

            if (value == 0)
            {
                tokens.Add(units[0]);
            }
            else
            {
                if (value >= 100)
                {
                    tokens.Add("onehundred");
                }
                if (value >= 20)
                {
                    int t = value / 10;
                    tokens.Add(tens[t]);
                    value %= 10;
                    if (value > 0)
                        tokens.Add(units[value]);
                }
                else if (value > 0)
                {
                    tokens.Add(units[value]);
                }
            }

            // example, 99 -> ["ninety", "nine"]

            return tokens.ToArray();
        }

        private const float spawnCooldown = 0.5f;
        private static float lastSpawnTime = 0f;

        public bool lastThingyMaJiggy = false;
        public bool lastTHingytwo = false;

        public void Update()
        {
            for (int i = 0, count = extensions.Count; i < count; ++i)
            {
                if (extensions[i] != null)
                    extensions[i].OnHEVSuitUpdate();
                else
                    extensions.RemoveAt(i--);
            }

            // update geigers from radioactivezone's activeZones (static), and for every one that isnt null run DistanceToNearestPoint(p) and use that point
            float nearestRange = float.MaxValue;
            for (int i = 0; i < RadioactiveZone.activeZones.Count; i++)
            {
                var zone = RadioactiveZone.activeZones[i];
                if (zone != null)
                {
                    float range = zone.DistanceToNearestPoint(GTPlayer.Instance.headCollider.transform.position);
                    if (range < nearestRange)
                    {
                        nearestRange = range;
                    }
                }
            }
            NotifyNearbyRadiationSource(nearestRange);

            // play sounds
            UpdateGeigerCounter();
            PaintGeigerAudio();

            // hand stuff
            leftHEVHand.lastPosition = leftHEVHand.handTransform.position;
            leftHEVHand.lastRotation = leftHEVHand.handTransform.rotation;
            rightHEVHand.lastPosition = rightHEVHand.handTransform.position;
            rightHEVHand.lastRotation = rightHEVHand.handTransform.rotation;

            // update hand inputs
            leftHEVHand.manager.Update();
            rightHEVHand.manager.Update();

            if (debugHands)
            {
                // to test inputs
                var hands = new[] { ("Left Hand", leftHEVHand), ("Right Hand", rightHEVHand) };

                for (int h = 0; h < hands.Length; h++)
                {
                    var (name, hand) = hands[h];
                    var inputs = hand.manager.CurrentInputs;
                    for (int i = 0; i < inputs.Count; i++)
                    {
                        var input = inputs[i];
                        Debug.Log($"[{name}] Input: {input.InputType}, Value: {input.Value}");
                    }
                }
            }

            if (hevEquiped)
            {
                if (!MapManager.Instance.isInAMap)
                {
                    Vector3 headPos = GTPlayer.Instance.headCollider.transform.position;
                    Vector3 headForward = GTPlayer.Instance.headCollider.transform.forward;

                    //Vector3 leftHandPos = GTPlayer.Instance.LeftHand.controllerTransform.position;
                    Vector3 rightHandPos = GTPlayer.Instance.RightHand.controllerTransform.position;

                   // bool leftGrip = leftHEVHand.manager.GetInput(HEVHand.HEVInput.HEVHandInputType.Grab) > 0.5f;
                    bool rightGrip = rightHEVHand.manager.GetInput(HEVHand.HEVInput.HEVHandInputType.Grab) > 0.5f;

                    // Check if hands are clearly behind the head (add a small buffer zone to prevent jitter)
                   // bool leftBehind = Vector3.Dot(headForward, leftHandPos - headPos) < -0.1f;
                    bool rightBehind = Vector3.Dot(headForward, rightHandPos - headPos) < -0.1f;

                    // do a distance check to make sure the hands are not too far away from the head
                   // bool leftClose = Vector3.Distance(leftHandPos, headPos) < 0.6f;
                    bool rightClose = Vector3.Distance(rightHandPos, headPos) < 0.6f;
                 //   leftBehind = leftBehind && leftClose;

                    Transform hand = null;
                  //  bool leftTrigger = leftBehind && leftGrip && leftClose;
                    bool rightTrigger = rightBehind && rightGrip && rightClose;

                    if (Time.time - lastSpawnTime >= spawnCooldown)
                    {
                       /* if (leftTrigger)
                        {
                            if (EquipmentInteractor.instance.leftHandHeldEquipment == null)
                            {
                                hand = GTPlayer.Instance.LeftHand.controllerTransform;
                                Plugin.Instance.SpawnToolGun(hand.position, hand.rotation, true);
                                lastSpawnTime = Time.time;
                            }
                        }*/
                        //else
                        if (rightTrigger)
                        {
                            if (EquipmentInteractor.instance.rightHandHeldEquipment == null)
                            {
                                if (!currentHoldable.GetType().Name.Contains(nameof(Bugbait)))
                                {
                                    hand = GTPlayer.Instance.RightHand.controllerTransform;
                                    SetHoldable(allHoldables[0]);
                                    lastSpawnTime = Time.time;
                                }
                            }
                        }
                    }
                }
            }
            if (isPCOrConsoleMode)
            {
                if (!wasPCConsoleBefore)
                {
                    LockMouseToCenter();
                    GlobalEffects.ScreenEffects.Instance.HidePlayerAndCosmetics();
                    wasPCConsoleBefore = true;
                    Transform physicsCollidersRoot = GTPlayer.Instance.transform;
                    allBodyColliders = new List<Collider>();
                    allBodyColliders.AddRange(physicsCollidersRoot.gameObject.GetComponents<Collider>());
                    allBodyColliders.AddRange(physicsCollidersRoot.gameObject.GetComponentsInChildren<Collider>());
                    colliderLayers = new Dictionary<Collider, LayerMask[]>();
                    for (int i = 0; i < allBodyColliders.Count; i++)
                    {
                        Collider col = allBodyColliders[i];
                        colliderLayers.Add(col, new LayerMask[] { col.includeLayers, col.excludeLayers });
                    }
                    enabledGTPLayers = GTPlayer.Instance.locomotionEnabledLayers;
                }

                if (Keyboard.current.shiftKey.wasPressedThisFrame)
                {
                    soundPlayer.PlayOneShot(PrecacheAsset<AudioClip>("suit_sprint"));
                }

                if (Keyboard.current.eKey.wasPressedThisFrame)
                {
                    TryInteract();
                }

                HandleInput();
            }
            if (currentSquad != null)
            {
                // if G key or thumbstick down
                if (Keyboard.current.gKey.isPressed || rightHEVHand.manager.GetInput(HEVHand.HEVInput.HEVHandInputType.Trigger) > 0.5f)
                {
                    if (!lastThingyMaJiggy)
                    {
                        // do a raycast forward max distance LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
                        RaycastHit hit;
                        if (Physics.Raycast(
                            !XRSettings.isDeviceActive ?
                                    GTPlayer.Instance.headCollider.transform.position :
                                        GTPlayer.Instance.RightHand.controllerTransform.position,
                                            !XRSettings.isDeviceActive ? GTPlayer.Instance.headCollider.transform.forward :
                                                GTPlayer.Instance.RightHand.controllerTransform.forward,
                                            out hit,
                                        int.MaxValue,
                                    LayerMask.GetMask("Gorilla Object", "Default", "NoMirror"
                                )
                            )
                        )
                        {
                            GNPC npc = hit.collider.GetComponentInParent<GNPC>();
                            if (npc != null)
                            {
                                npc.FollowCommand("follow", null);
                            }
                            else
                            {
                                // tell all the npcs to go there
                                currentSquad.Leader_SquadDoAction("goto", new string[] { hit.point.x.ToString(), hit.point.y.ToString(), hit.point.z.ToString() });
                            }
                            lastThingyMaJiggy = true;
                        }
                    }
                }
                else
                {
                    lastThingyMaJiggy = false;
                }
            }
        }

        public void SetCollisionType(ColliderMode type)
        {
            mode = type;
            switch (type)
            {
                case ColliderMode.Default:
                    for (int i = 0; i < allBodyColliders.Count; i++)
                    {
                        Collider col = allBodyColliders[i];
                        col.includeLayers = colliderLayers[col][0];
                        col.excludeLayers = colliderLayers[col][1];
                        GTPlayer.Instance.locomotionEnabledLayers = enabledGTPLayers;
                    }
                    break;
                case ColliderMode.CollideAll:
                    for (int i = 0; i < allBodyColliders.Count; i++)
                    {
                        Collider col = allBodyColliders[i];
                        col.includeLayers = ~0; // all layers
                        col.excludeLayers = 0; // no layers
                        GTPlayer.Instance.locomotionEnabledLayers = ~0;
                    }
                    break;
                case ColliderMode.CollideNone:
                    for (int i = 0; i < allBodyColliders.Count; i++)
                    {
                        Collider col = allBodyColliders[i];
                        col.includeLayers = 0;
                        col.excludeLayers = ~0;
                        GTPlayer.Instance.locomotionEnabledLayers = 0;
                    }
                    break;
            }
        }

        public bool WasNoclipLast = false;

        public List<Camera> GetAllCamerasInScene()
        {
            return Camera.allCameras.ToList();
        }

        public Dictionary<Camera, float> CameraFOVs = new Dictionary<Camera, float>();

        // more chat g p tay
        private void HandleInput()
        {
            if (Plugin.Instance.menuEnabled)
            {
                return;
            }

            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            var gorillaTagger = GorillaTagger.Instance;

            var gamepad = Gamepad.current;

            // Keyboard input
            bool moveForward = keyboard.wKey.isPressed;
            bool moveBackward = keyboard.sKey.isPressed;
            bool moveLeft = keyboard.aKey.isPressed;
            bool moveRight = keyboard.dKey.isPressed;
            bool moveUp = keyboard.spaceKey.isPressed;
            bool moveDown = keyboard.ctrlKey.isPressed;
            bool increaseSpeed = keyboard.shiftKey.isPressed;
            bool resetVelocity = keyboard.fKey.isPressed;
            bool moveLeftHand = keyboard.qKey.isPressed;
            bool moveRightHand = keyboard.eKey.isPressed;
            bool lookLeft = keyboard.leftArrowKey.isPressed;
            bool lookRight = keyboard.rightArrowKey.isPressed;
            bool lookUp = keyboard.upArrowKey.isPressed;
            bool lookDown = keyboard.downArrowKey.isPressed;
            bool zoomIn = keyboard.bKey.isPressed;
            bool noclip = this.noclip.GetInt() == 1;

            // Controller input (Gamepad)
            if (gamepad != null)
            {
                // Movement (left stick)
                Vector2 leftStick = gamepad.leftStick.ReadValue();
                moveForward |= leftStick.y > 0.3f;
                moveBackward |= leftStick.y < -0.3f;
                moveLeft |= leftStick.x < -0.3f;
                moveRight |= leftStick.x > 0.3f;
                moveUp |= gamepad.buttonSouth.isPressed;
                moveDown |= gamepad.buttonEast.isPressed;
                increaseSpeed |= gamepad.leftShoulder.isPressed;
                resetVelocity |= gamepad.buttonNorth.isPressed;
                moveLeftHand |= gamepad.leftTrigger.ReadValue() > 0.5f;
                moveRightHand |= gamepad.rightTrigger.ReadValue() > 0.5f;
                zoomIn |= gamepad.rightShoulder.isPressed;
            }

            if (moveUp)
            {
                _lastJumpPressTime = Time.time;
            }

            if (noclip && !WasNoclipLast)
            {
                gorillaTagger.rigidbody.useGravity = false;
                gorillaTagger.rigidbody.detectCollisions = false;
                gorillaTagger.rigidbody.constraints = RigidbodyConstraints.FreezeAll;
                GTPlayer.Instance.locomotionEnabledLayers = 0;
                WasNoclipLast = true;
            }
            else if (!noclip && WasNoclipLast)
            {
                gorillaTagger.rigidbody.useGravity = true;
                gorillaTagger.rigidbody.detectCollisions = true;
                gorillaTagger.rigidbody.constraints = RigidbodyConstraints.FreezeRotation;
                GTPlayer.Instance.locomotionEnabledLayers = enabledGTPLayers;
                ExitNoclipCleanup();
                WasNoclipLast = false;
            }

            /*if (resetVelocity)
            {
                int numRays = 36;
                float angleStep = 360f / numRays;
                float rayDistance = 0.7f;

                for (int i = 0; i < numRays; i++)
                {
                    float angle = i * angleStep;
                    Vector3 direction = Quaternion.Euler(0, angle, 0) * Vector3.forward;

                    Ray ray = new Ray(GorillaLocomotion.GTPlayer.Instance.transform.position, direction);

                    if (Physics.Raycast(ray, out RaycastHit hit, rayDistance, terrainLayer) ||
                        Physics.Raycast(ray, out RaycastHit hit2, rayDistance, terrainLayer2) ||
                        Physics.Raycast(ray, out RaycastHit hit3, rayDistance, terrainLayer3))
                    {
                        gorillaTagger.rigidbody.velocity = Vector3.zero;
                        currentVelocity = Vector3.zero;
                        break;
                    }
                }
            }*/

            HandleMovement(moveForward, moveBackward, moveLeft, moveRight, moveUp, moveDown, increaseSpeed, noclip);
            Vector2 arrowLook = new Vector2((lookRight ? 1f : 0f) - (lookLeft ? 1f : 0f),
                (lookUp ? 1f : 0f) - (lookDown ? 1f : 0f));
            HandleMouseLook(mouse, arrowLook);

            // smoothed zoom with every camera in the scene
            if (zoomIn)
            {
                foreach (var cam in GetAllCamerasInScene())
                {
                    if (!CameraFOVs.ContainsKey(cam))
                    {
                        CameraFOVs[cam] = cam.fieldOfView;
                    }
                    cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 30f, _scrollSpeed);
                }
            }
            else
            {
                foreach (var cam in GetAllCamerasInScene())
                {
                    if (CameraFOVs.ContainsKey(cam))
                    {
                        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, CameraFOVs[cam], _scrollSpeed);
                    }
                }
            }
        }

        public void TryInteract()
        {
            bool didInteract = false;

            Ray ray = new Ray(Camera.main.transform.position, Camera.main.transform.forward);
            RaycastHit hit;
            if (Physics.Raycast(ray, out hit, 3f))
            {
                var door = hit.collider.GetComponent<Door>();
                if (door != null)
                {
                    door.Toggle();
                    didInteract = true;
                    return;
                }
            }
            if (!didInteract)
            {
                soundPlayer.PlayOneShot(PrecacheAsset<AudioClip>("suit_denydevice"));
            }
        }

        private void ExitNoclipCleanup()
        {
            var gorillaTagger = GorillaTagger.Instance;
            gorillaTagger.rigidbody.position = gorillaTagger.rigidbody.transform.position;
            gorillaTagger.rigidbody.velocity = Vector3.zero;
        }

        private void HandleMovement(bool moveForward, bool moveBackward, bool moveLeft, bool moveRight, bool moveUp, bool moveDown, bool increaseSpeed, bool noclip)
        {
            var gorillaTagger = GorillaTagger.Instance;
            bool isGrounded = groundDetector != null ? groundDetector.IsGrounded : true;

            HandleFootsteps(moveDown, noclip);

            if (!_isCrouching)
                _speed = increaseSpeed ? 4.5f : 3.0f;
            else
                _speed = increaseSpeed ? 2.2f : 1.5f;

            if (noclip)
            {
                float targetSpeed = (increaseSpeed ? 8.0f : 4.0f) * 2f;
                float accelerationTime = 0.08f;

                Transform cam = gorillaTagger.mainCamera.transform;
                Vector3 forward = cam.forward;
                Vector3 right = cam.right;
                Vector3 up = Vector3.up;

                forward.y = 0f; forward.Normalize();
                right.y = 0f; right.Normalize();

                Vector3 wishDir = Vector3.zero;
                if (moveForward) wishDir += forward;
                if (moveBackward) wishDir -= forward;
                if (moveLeft) wishDir -= right;
                if (moveRight) wishDir += right;
                if (moveUp) wishDir += up;
                if (moveDown) wishDir -= up;

                wishDir.Normalize();

                Vector3 targetVelocity = wishDir * targetSpeed;

                noclipVelocity = Vector3.SmoothDamp(
                    noclipVelocity,
                    targetVelocity,
                    ref noclipVelocitySmoothDamp,
                    accelerationTime
                );

                gorillaTagger.rigidbody.transform.position += noclipVelocity * Time.deltaTime;
                gorillaTagger.rigidbody.linearVelocity = Vector3.zero;

                var mainCamera = gorillaTagger.mainCamera;
                if (mainCamera != null && mainCamera.transform.localPosition != Vector3.zero)
                {
                    gorillaTagger.transform.position -= mainCamera.transform.localPosition;
                }

                currentVelocity = noclipVelocity;

                _isMoving = wishDir.sqrMagnitude > 0.0001f;

                SetBodyColliderScale(new Vector3(0, 1.9691f, 0));

                _isCrouching = moveDown;
                if (moveDown)
                {
                    SetBodyColliderScale(new Vector3(0, 1.1f, 0));
                }

                return;
            }

            if (_canMove)
            {
                Vector3 forward = gorillaTagger.bodyCollider.transform.forward;
                Vector3 right = gorillaTagger.bodyCollider.transform.right;
                forward.y = 0f; forward.Normalize();
                right.y = 0f; right.Normalize();

                Vector3 wishDir = Vector3.zero;

                if (moveForward) wishDir += forward;
                if (moveBackward) wishDir -= forward;

                if (_strafingEnabled)
                {
                    if (moveLeft) wishDir -= right;
                    if (moveRight) wishDir += right;
                }
                else
                {
                    if (moveLeft) GTPlayer.Instance.Turn(-2f);
                    if (moveRight) GTPlayer.Instance.Turn(2f);
                }

                float wishSpeed = 0f;
                if (wishDir.sqrMagnitude > 0.0001f)
                {
                    wishDir.Normalize();
                    wishSpeed = _speed;
                }

                // jump
                bool shouldJump = false;
                if (Time.time - _lastJumpPressTime < _jumpBufferTime)
                {
                    if (isGrounded && Time.time - _lastJumpTime > _jumpCooldown)
                    {
                        shouldJump = true;
                        _lastJumpTime = Time.time;
                        _lastJumpPressTime = -1f;
                    }
                }

                float jumpForce = 4f;
                if (moveUp && isGrounded)
                {
                    gorillaTagger.rigidbody.velocity = new Vector3(gorillaTagger.rigidbody.velocity.x, 0, gorillaTagger.rigidbody.velocity.z);
                    gorillaTagger.rigidbody.AddForce(Vector3.up * jumpForce, ForceMode.VelocityChange);
                    if (_debug) Debug.Log("Jump executed!");
                }

                if (isGrounded)
                {
                    ApplyFriction(ref currentVelocity, _friction, _stopSpeed, Time.deltaTime);
                    Accelerate(ref currentVelocity, wishDir, wishSpeed, _groundAccelerate, Time.deltaTime);

                    // if we arent really moving (velocity is very low), why not just stop completely to prevent sliding?
                    if (currentVelocity.magnitude < 0.1f)
                    {
                        currentVelocity = Vector3.zero;
                    }
                }
                else
                {
                    AirAccelerate(ref currentVelocity, wishDir, wishSpeed, _airAccelerate, _airSpeedCap, Time.deltaTime);
                }

                gorillaTagger.rigidbody.transform.position += currentVelocity * Time.deltaTime;

                _isMoving = wishSpeed > 0f;

                SetBodyColliderScale(new Vector3(0, 1.9691f, 0));
            }

            _isCrouching = moveDown;

            if (moveDown)
            {
                SetBodyColliderScale(new Vector3(0, 1.1f, 0));
            }

            if (_debug && groundDetector != null && Keyboard.current.hKey.isPressed)
            {
                Debug.Log($"Is Grounded: {groundDetector.IsGrounded}, Ground Distance: {groundDetector.GroundDistance:F2}, Velocity: {currentVelocity:F2}");
            }
        }

        public void LateUpdate() => NoGravity();
        public void FixedUpdate() => NoGravity();

        public void NoGravity()
        {
            if (noclip.GetInt() == 1)
            {
                GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
            }
        }

        public AudioClip lastClip;

        private void HandleFootsteps(bool isCrouching, bool noclip)
        {
            if (groundDetector == null || !groundDetector.IsGrounded)
                return;

            float speed = currentVelocity.magnitude;
            bool isMoving = speed > 0.2f;

            if (isCrouching && isMoving)
                footstepDelay = 0.45f;
            else if (speed > 4.0f)
                footstepDelay = 0.3f;
            else if (isMoving)
                footstepDelay = 0.4f;
            else
                return;

            if (Time.time - lastFootstepTime < footstepDelay)
                return;

            RaycastHit hit = groundDetector.GroundHit;
            if (hit.collider == null) return;

            lastFootstepTime = Time.time;
            if (isPCOrConsoleMode && !isCrouching && !noclip)
                ASOPM.Instance?.NotifyLocalFootstep(hit.point);

            int surfaceIndex = hit.GetSurfaceOverrideIndex();
            var surfaceType = ImpactSoundManager.Instance.GTagSurfaceTypeToGPhysSurfaceType(surfaceIndex);
            AudioClip[] sounds = GetFootstepSoundsForSurface(surfaceType, surfaceIndex);
            if (sounds == null || sounds.Length == 0) return;

            AudioClip[] alternatives = Array.FindAll(sounds, clip => clip != null && clip != lastClip);
            AudioClip clip = alternatives.Length > 0
                ? alternatives[UnityEngine.Random.Range(0, alternatives.Length)]
                : Array.Find(sounds, candidate => candidate != null);
            if (clip == null) return;
            soundPlayer.PlayOneShot(clip, 0.7f);
            lastClip = clip;
        }

        private AudioClip[] GetFootstepSoundsForSurface(ImpactSoundManager.SurfaceType surfaceType, int surfaceIndex)
        {
            switch (surfaceIndex)
            {
                case 7: return GrassSounds;
            }
            switch (surfaceType)
            {
                case ImpactSoundManager.SurfaceType.Concrete: return ConcreteSounds;
                case ImpactSoundManager.SurfaceType.Wood: return WoodSounds;
                case ImpactSoundManager.SurfaceType.Metal: return MetalSounds;
                case ImpactSoundManager.SurfaceType.Glass: return TileSounds;
                case ImpactSoundManager.SurfaceType.Plastic: return DuctSounds;
                case ImpactSoundManager.SurfaceType.Rubber: return SoftShoeGenericSounds;
                case ImpactSoundManager.SurfaceType.Flesh: return SoftShoeGenericSounds;
                case ImpactSoundManager.SurfaceType.Cardboard: return DirtSounds;
                default: return ConcreteSounds;
            }
        }
        private static void ApplyFriction(ref Vector3 velocity, float friction, float stopSpeed, float dt)
        {
            float speed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            if (speed < 0.1f)
                return;

            float control = speed < stopSpeed ? stopSpeed : speed;
            float drop = control * friction * dt;
            float newSpeed = Mathf.Max(0f, speed - drop) / speed;

            velocity.x *= newSpeed;
            velocity.z *= newSpeed;
        }

        private static void Accelerate(ref Vector3 velocity, Vector3 wishDir, float wishSpeed, float accel, float dt)
        {
            float currentSpeed = Vector3.Dot(new Vector3(velocity.x, 0f, velocity.z), wishDir);
            float addSpeed = wishSpeed - currentSpeed;
            if (addSpeed <= 0f)
                return;

            float accelSpeed = Mathf.Min(accel * dt * wishSpeed, addSpeed);
            velocity.x += accelSpeed * wishDir.x;
            velocity.z += accelSpeed * wishDir.z;
        }

        private static void AirAccelerate(ref Vector3 velocity, Vector3 wishDir, float wishSpeed, float accel, float airCap, float dt)
        {
            float cappedWishSpeed = Mathf.Min(wishSpeed, airCap);
            float currentSpeed = Vector3.Dot(new Vector3(velocity.x, 0f, velocity.z), wishDir);
            float addSpeed = cappedWishSpeed - currentSpeed;
            if (addSpeed <= 0f)
                return;

            float accelSpeed = Mathf.Min(accel * wishSpeed * dt, addSpeed);
            velocity.x += accelSpeed * wishDir.x;
            velocity.z += accelSpeed * wishDir.z;
        }
        public int NoInvisLayerMask()
        {
            int transparentFXMask = 1 << _TransparentFX;
            int ignoreRaycastMask = 1 << _IgnoreRaycast;
            int zoneMask = 1 << _Zone;
            int gorillaTriggerMask = 1 << _GorillaTrigger;
            int gorillaBoundaryMask = 1 << _GorillaBoundary;
            int gorillaCosmeticsMask = 1 << _GorillaCosmetics;
            int gorillaParticleMask = 1 << _GorillaParticle;

            int mask = transparentFXMask | ignoreRaycastMask | zoneMask | gorillaTriggerMask | gorillaBoundaryMask | gorillaCosmeticsMask | gorillaParticleMask;

            return ~mask;
        }
        public static float FollowYawOffset = 0f;
        private void HandleMouseLook(Mouse mouse, Vector2 arrowLook)
        {
            var cameraTransform = GorillaTagger.Instance.mainCamera.transform;

            // Gamepad support
            var gamepad = Gamepad.current;
            Vector2 lookDelta = Vector2.zero;

            // Mouse look
            if (mouse != null && mouse.delta != null)
            {
                lookDelta += mouse.delta.value;
            }

            // Gamepad right stick look
            if (gamepad != null)
            {
                // Sensitivity multiplier for gamepad
                float gamepadLookSensitivity = 3.5f;
                lookDelta += gamepad.rightStick.ReadValue() * gamepadLookSensitivity;
            }

            Vector2 lookAngle = lookDelta / 10f + arrowLook * (120f * Time.deltaTime);

            if (mouse == null || !mouse.rightButton.isPressed)
            {
                if (!GPhys.Types.GlobalEffects.ScreenEffects.Instance.isFollowingObject)
                {
                    GTPlayer.Instance.Turn(lookAngle.x);
                }
                HEVSuit.FollowYawOffset += lookAngle.x;
                Vector3 headRotation = GorillaTagger.Instance.offlineVRRig.headConstraint.eulerAngles;
                headRotation.x -= lookAngle.y;

                if (headRotation.x > 180f)
                {
                    headRotation.x -= 360f;
                }

                headRotation.x = Mathf.Clamp(headRotation.x, -90f, 90f);
                if (!isEmoting)
                {
                    GorillaTagger.Instance.offlineVRRig.headConstraint.eulerAngles = headRotation;
                }

                headRotation.y += 90f;

                if (!isEmoting)
                {
                    GTPlayer.Instance.headCollider.transform.localEulerAngles = new Vector3(headRotation.x, 0f, 0f);
                }
                else
                {
                    GTPlayer.Instance.headCollider.transform.localEulerAngles = new Vector3(GTPlayer.Instance.headCollider.transform.localEulerAngles.x - lookAngle.y, 0f, 0f);
                }
                LockMouseToCenter();

                _baseHeadRotation = cameraTransform.localRotation;
            }
            else if (mouse.rightButton.isPressed)
            {
                LockMouseToCenter(false);
            }

            if (!isEmoting)
            {
                Vector3 headConstraintEuler = GorillaTagger.Instance.offlineVRRig.headConstraint.rotation.eulerAngles;
                headConstraintEuler.y = cameraTransform.rotation.eulerAngles.y;
                headConstraintEuler.z = cameraTransform.rotation.eulerAngles.z;
                GorillaTagger.Instance.offlineVRRig.headConstraint.rotation = Quaternion.Euler(headConstraintEuler);
            }
        }

        private void LockMouseToCenter(bool Lock = true)
        {
            Cursor.lockState = !overrideMouseCentre ? Lock ? CursorLockMode.Locked : CursorLockMode.None : overrideMouseCentreValue ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = overrideShowMouse ? !overrideShowMouseValue : Lock ? false : true;
        }

        private void HandleGripButtons(bool isLeft, bool isActive)
        {

        }

        private void SetBodyColliderScale(Vector3 scale)
        {
            var bodyColliderTransform = GameObject.Find("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/Main Camera/Body Collider/")?.transform;
            if (bodyColliderTransform != null)
            {
                bodyColliderTransform.localScale = scale;
            }
            else
            {
                Debug.LogError("Body Collider not found.");
            }
        }

        public void PlayPredefinedSequence(string name, bool important = false)
        {
            if (predefinedSequences.TryGetValue(name, out HEVSuitSequence sequence))
            {
                PlaySequenceScheduled(sequence, important);
            }
            else
            {
                Debug.LogWarning($"Predefined HEV Suit sequence '{name}' not found.");
            }
        }

        public void AddExtension(HEVExtension extension)
        {
            extension.hevSuit = this;
            extensions.Add(extension);
            extension.OnExtensionEquiped();
        }

        public void RemoveExtension(HEVExtension extension)
        {
            if (extensions.Remove(extension))
            {
                Debug.Log("[HEVSuit] Extension removed from HEV Suit.");
            }
        }

        public void PlaySequenceScheduled(HEVSuitSequence sequence, bool important = false, bool showCaption = true)
        {
            if (important)
            {
                InterruptSequence();
                sequencePlaying = true;
                StartCoroutine(PlaySequence(sequence, true, showCaption));
            }
            else
            {
                scheduledSequences.Enqueue(sequence);
                if (!sequencePlaying)
                    StartCoroutine(ProcessSequenceQueue());
            }
        }

        private void InterruptSequence()
        {
            StopAllCoroutines();
            scheduledSequences.Clear();
            sequencePlaying = false;
            if (currentIntroStage != SuitIntroStage.None)
            {
                currentIntroStage = SuitIntroStage.None;
                VRGUI.Instance.CancelHEVIntro();
            }
        }

        private IEnumerator ProcessSequenceQueue()
        {
            sequencePlaying = true;

            while (scheduledSequences.Count > 0)
            {
                var nextSeq = scheduledSequences.Dequeue();
                yield return StartCoroutine(PlaySequence(nextSeq));
                yield return new WaitForSeconds(1f);
            }

            sequencePlaying = false;
        }

        public IEnumerator PlaySequence(HEVSuitSequence sequence, bool important = false, bool showCaption = true)
        {
            bool fullIntro = predefinedSequences.TryGetValue("logon", out var logon) && sequence == logon;
            bool shortIntro = predefinedSequences.TryGetValue("logon_short", out var shortLogon) && sequence == shortLogon;
            if (fullIntro || shortIntro)
            {
                if (fullIntro)
                    currentIntroStage = SuitIntroStage.Logon;
                while (!VRGUI.Instance.IsHEVIntroReady)
                    yield return null;
            }

            foreach (var step in sequence.steps)
            {
                if (!string.IsNullOrEmpty(step.soundName))
                    PlaySound(step.soundName, step.pitch, showCaption);
                else if (step.soundClip != null)
                    PlaySound(step.soundClip, step.pitch);

                if (step.soundName == "hev_logon" && (fullIntro || shortIntro))
                    VRGUI.Instance.StartHEVIntro(fullIntro, step.delay);
                else if (fullIntro || step.soundName == "power_level_is")
                    ManageSequenceClip(step.soundName);

                yield return new WaitForSeconds(step.delay);
            }
            if (important)
            {
                sequencePlaying = false;
            }
        }

        public void ManageSequenceClip(string clipName)
        {
            switch (clipName)
            {
                case "powerarmor_on":
                    currentIntroStage = SuitIntroStage.HighImpactReactiveArmor;
                    VRGUI.Instance.ShowHEVIntroStage2();
                    VRGUI.Instance.StartCoroutine(VRGUI.Instance.ShowReactiveArmorSystem());
                    VRGUI.Instance.StartCoroutine(VRGUI.Instance.ShowHEVWidget());
                    break;

                case "atmospherics_on":
                    currentIntroStage = SuitIntroStage.AtmosphericMonitor;
                    VRGUI.Instance.StartCoroutine(VRGUI.Instance.ShowAtmosphericControlSystem());
                    VRGUI.Instance.StartCoroutine(VRGUI.Instance.ShowAllDamageTypesSequentially());
                    break;

                case "automedic_on":
                    currentIntroStage = SuitIntroStage.AutoMedic;
                    VRGUI.Instance.StartCoroutine(VRGUI.Instance.ShowAutoMedicSystem());
                    break;

                case "vitalsigns_on":
                    currentIntroStage = SuitIntroStage.VitalSign;
                    VRGUI.Instance.StartCoroutine(VRGUI.Instance.SmoothHealth(0f, GTHealth.Instance.currentHealth, 3f, 1.8f));
                    break;

                case "safe_day":
                    currentIntroStage = SuitIntroStage.None;
                    VRGUI.Instance.StartCoroutine(VRGUI.Instance.HideAllIntroElements());
                    break;

                case "power_level_is":
                    VRGUI.Instance.ShowCaptionsText($"Power level is {GTHealth.Instance.currentHealth} percent", Color.orange, 6f, false);
                    break;
            }
        }

        public IEnumerator PlayFlatline()
        {
            if (deathSoundType == DeathSoundType.Combine)
            {
                // stop all sequences and sounds
                InterruptSequence();
                if (soundPlayer != null)
                {
                    soundPlayer.Stop();
                }

                PlaySound(PrecacheAsset<AudioClip>($"die{RandomInt(1, 4)}"));
                yield break;
            }

            float shortBeep = 0.182f;
            float longBeep = 0.5f;

            var sequence = new HEVSuitSequence()
                .AddStep(deathSoundType == DeathSoundType.GPhys ? "impr_beep" : "beep", shortBeep)
                .AddStep(deathSoundType == DeathSoundType.GPhys ? "impr_beep" : "beep", shortBeep)
                .AddStep(deathSoundType == DeathSoundType.GPhys ? "impr_beep" : "beep", longBeep)
                .AddStep(deathSoundType == DeathSoundType.GPhys ? "impr_beep" : "beep", shortBeep)
                .AddStep(deathSoundType == DeathSoundType.GPhys ? "impr_beep" : "beep", longBeep)
                .AddStep(deathSoundType == DeathSoundType.GPhys ? "impr_beep" : "beep", longBeep)
                .AddStep(deathSoundType == DeathSoundType.GPhys ? "impr_beep" : "beep", longBeep)
                .AddStep(deathSoundType == DeathSoundType.GPhys ? "impr_flatline" : "flatline", 1f);

            PlaySequenceScheduled(sequence, true);
            yield break;
        }

        public class HandPairs
        {
            public HEVHand leftHand;
            public HEVHand rightHand;

            public HEVHand getClosestHandBasedOffOfPositionAndCondition(Vector3 position, Func<HEVHand, bool> condition)
            {
                HEVHand closestHand = null;
                float closestDistanceSqr = float.MaxValue;
                // use a for loop to avoid allocations
                for (int i = 0; i < 2; i++)
                {
                    HEVHand hand = (i == 0) ? leftHand : rightHand;
                    if (condition(hand))
                    {
                        float distanceSqr = (hand.handTransform.position - position).sqrMagnitude;
                        if (distanceSqr < closestDistanceSqr)
                        {
                            closestDistanceSqr = distanceSqr;
                            closestHand = hand;
                        }
                    }
                }
                return closestHand;
            }

            public HandPairs(HEVHand left, HEVHand right)
            {
                leftHand = left;
                rightHand = right;
            }
        }

        public class HEVHand
        {
            /// <summary>
            /// Manages the inputs and detects them
            /// </summary>
            public class HEVInput
            {
                public enum HEVHandInputType
                {
                    Grab,
                    Trigger,
                    Primary,
                    Secondary,
                    Point,
                    FlippingTheBird,
                    ComeCloser
                }

                public HEVHand Hand { get; }
                public HEVHandInputType InputType { get; }
                public float Value { get; }

                public HEVInput(HEVHand hand, HEVHandInputType inputType, float value)
                {
                    Hand = hand;
                    InputType = inputType;
                    Value = value;
                }
            }

            public class HEVInputManager
            {
                public HEVHand Hand { get; set; }
                public List<HEVInput> CurrentInputs { get; private set; } = new List<HEVInput>();

                public void Update()
                {
                    CurrentInputs.Clear();

                    float GetInputValue(float leftValue, float rightValue) => Hand.isLeft ? leftValue : rightValue;
                    float GetInputValue_b(bool leftValue, bool rightValue) => Hand.isLeft ? (leftValue ? 1f : 0f) : (rightValue ? 1f : 0f);

                    var rig = GorillaTagger.Instance.offlineVRRig;

                    CurrentInputs.Add(new HEVInput(Hand, HEVInput.HEVHandInputType.Grab,
                        GetInputValue(rig.leftMiddle.calcT, rig.rightMiddle.calcT)));

                    CurrentInputs.Add(new HEVInput(Hand, HEVInput.HEVHandInputType.Trigger,
                        GetInputValue(rig.leftIndex.calcT, rig.rightIndex.calcT)));

                    CurrentInputs.Add(new HEVInput(Hand, HEVInput.HEVHandInputType.Secondary,
                        GetInputValue_b(ControllerInputPoller.instance.leftControllerPrimaryButton, ControllerInputPoller.instance.rightControllerPrimaryButton)));

                    // FlippingTheBird can be determined simply by checking the finger curl values, how convenient :3
                    // We consider it "flipping the bird" trigger is pressed and the primary or secondary button is pressed
                    CurrentInputs.Add(new HEVInput(Hand, HEVInput.HEVHandInputType.FlippingTheBird,
                        GetInputValue_b(
                            rig.leftIndex.calcT > 0.5f && (ControllerInputPoller.instance.leftControllerPrimaryButton || ControllerInputPoller.instance.leftControllerSecondaryButton),
                            rig.rightIndex.calcT > 0.5f && (ControllerInputPoller.instance.rightControllerPrimaryButton || ControllerInputPoller.instance.rightControllerSecondaryButton)
                        )));

                    // Pointing is checking if grip and primary / secondary is down and the hand position is stable (not moving much)
                    bool isGripping = GetInput(HEVInput.HEVHandInputType.Grab) > 0.5f;
                    bool isPressingPrimary = GetInput(HEVInput.HEVHandInputType.Trigger) > 0.5f;
                    bool isPressingSecondary = GetInput(HEVInput.HEVHandInputType.Secondary) > 0.5f;
                    Vector3 handVelocity = Hand.Velocity;
                    bool isStable = handVelocity.magnitude < 0.3f; // threshold for stability
                    CurrentInputs.Add(new HEVInput(Hand, HEVInput.HEVHandInputType.Point,
                        (isGripping && (isPressingPrimary || isPressingSecondary) && isStable) ? 1f : 0f));

                    // come closer is determined by checking if the hand is moving towards the head a bit while pressing the trigger, or if the trigger is spammed twice
                    Vector3 headPos = GTPlayer.Instance.headCollider.transform.position;
                    Vector3 handPos = Hand.handTransform.position;
                    Vector3 toHead = (headPos - handPos).normalized;
                    float approachSpeed = Vector3.Dot(handVelocity, toHead);
                    bool isApproaching = approachSpeed > 0.2f; // threshold for approaching
                    CurrentInputs.Add(new HEVInput(Hand, HEVInput.HEVHandInputType.ComeCloser,
                        (isPressingPrimary && isApproaching) ? 1f : 0f));

                    var hand = InputDevices.GetDeviceAtXRNode(Hand.isLeft ? XRNode.LeftHand : XRNode.RightHand);

                    if (hand.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position))
                    {
                        Hand.controllerEquivalentPosition = position;
                    }

                    if (hand.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation))
                    {
                        Hand.controllerEquivalentRotation = rotation;
                    }
                }

                public void FixedUpdate()
                {
                    // overrides
                    if (Hand.overrideNormalHandPosition)
                    {
                        Hand.handTransform.position = Hand.overriddenHandPosition;
                    }
                    if (Hand.overrideNormalHandRotation)
                    {
                        Hand.handTransform.rotation = Hand.overriddenHandRotation;
                    }
                }

                public float GetInput(HEVInput.HEVHandInputType type)
                {
                    return CurrentInputs.FirstOrDefault(i => i.InputType == type)?.Value ?? 0f;
                }

                public bool IsInputActive(HEVInput.HEVHandInputType type, float threshold = 0.5f)
                {
                    return GetInput(type) >= threshold;
                }
            }

            public bool isLeft;
            public Transform handTransform;
            public Vector3 lastPosition;
            public Quaternion lastRotation;
            // the actual VR controllers instead of the hand transforms, mainly used for 2 handed weapons and such.
            public Vector3 controllerEquivalentPosition;
            public Quaternion controllerEquivalentRotation;

            // overides the hand transform, doesnt override controller equivalent.
            // can be used for stuff like mounted weapons.
            public bool overrideNormalHandPosition;
            public bool overrideNormalHandRotation;
            public Vector3 overriddenHandPosition;
            public Quaternion overriddenHandRotation;

            public HEVInputManager manager;

            public Vector3 Velocity
            {
                get
                {
                    return (handTransform.position - lastPosition) / Time.deltaTime;
                }
            }

            public Vector3 AngularVelocity
            {
                get
                {
                    Quaternion deltaRotation = handTransform.rotation * Quaternion.Inverse(lastRotation);
                    deltaRotation.ToAngleAxis(out float angleInDegrees, out Vector3 rotationAxis);
                    if (angleInDegrees > 180f)
                        angleInDegrees -= 360f;
                    return rotationAxis * (angleInDegrees * Mathf.Deg2Rad / Time.deltaTime);
                }
            }

            public HEVHand(bool isLeft, Transform handTransform)
            {
                this.isLeft = isLeft;
                this.handTransform = handTransform;
                lastPosition = handTransform.position;
                lastRotation = handTransform.rotation;

                manager = new HEVInputManager();
                manager.Hand = this;
            }
        }

        public class HEVSuitSequence
        {
            public struct Step
            {
                public string soundName;
                public AudioClip soundClip;
                public float pitch;
                public float delay;
            }

            public List<Step> steps = new List<Step>();

            public HEVSuitSequence AddStep(string soundName, float delay, float pitch = 1f)
            {
                steps.Add(new Step { soundName = soundName, soundClip = null, delay = delay, pitch = pitch });
                return this;
            }

            public HEVSuitSequence AddStep(AudioClip clip, float delay, float pitch = 1f)
            {
                steps.Add(new Step { soundName = null, soundClip = clip, delay = delay, pitch = pitch });
                return this;
            }

            // a bool is there jsut to differentiate the overloads, lol

            public HEVSuitSequence AddStep(string soundName, bool a = false, float pitch = 1f, float addToLength = 0f)
            {
                steps.Add(new Step { soundName = soundName, soundClip = null, delay = HEVSuit.Instance.soundEffects[soundName].length + addToLength, pitch = pitch });
                return this;
            }

            public HEVSuitSequence AddStep(AudioClip clip, bool a = false, float pitch = 1f, float addToLength = 0f)
            {
                steps.Add(new Step { soundName = null, soundClip = clip, delay = clip.length + addToLength, pitch = pitch });
                return this;
            }

            public HEVSuitSequence Clone()
            {
                HEVSuitSequence newSeq = new HEVSuitSequence();
                newSeq.steps = new List<Step>(this.steps);
                return newSeq;
            }
        }
    }

    public abstract class HEVExtension
    {
        public HEVSuit hevSuit;

        public abstract void OnExtensionEquiped();

        public abstract void OnHEVSuitUpdate();
    }
}
