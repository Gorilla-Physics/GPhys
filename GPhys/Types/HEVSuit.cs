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

using GorillaLocomotion;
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

        public enum BobbingPattern
        {
            Classic,
            Lemniscate,
            Cycloid,
            Natural,
            GoldSrc
        }

        public BobbingPattern currentPattern = BobbingPattern.GoldSrc;
        private float _lastJumpPressTime = -1f;
        private float _lastJumpTime = -1f;
        private float _jumpBufferTime = 0.2f;
        private float _jumpCooldown = 0.25f;
        private float _bHopForce = 6f;
        private float _bHopMaxSpeed = 8f;
        private float _strafeAcceleration = 12f;
        private float _maxAirStrafeSpeed = 6f;
        private float _airStrafeAcceleration = 8f;
        private float _groundAcceleration = 18f;
        private float _airAcceleration = 6f;
        private bool _bHopEnabled = false;
        private bool _strafingEnabled = true;
        private bool _isCrouching = false;
        private bool _canMove = true;
        private bool _ignoreFreeze = false;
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

            predefinedSequences.Add("powerup", new HEVSuitSequence().AddStep("battery_pickup").AddStep("power_level_is"));

            leftHEVHand = new HEVHand(true, GTPlayer.Instance.LeftHand.controllerTransform);
            rightHEVHand = new HEVHand(false, GTPlayer.Instance.RightHand.controllerTransform);

            // setup stuff
            groundDetector = GorillaTagger.Instance.AddComponent<GroundDetector>();
            groundDetector.groundLayers = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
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
            for(int i = 0; i < RadioactiveZone.activeZones.Count; i++)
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
                if (!Campaign.CampaignManager.Instance.isInCampaignMode)
                {
                    Vector3 headPos = GTPlayer.Instance.headCollider.transform.position;
                    Vector3 headForward = GTPlayer.Instance.headCollider.transform.forward;

                    Vector3 leftHandPos = GTPlayer.Instance.LeftHand.controllerTransform.position;
                    Vector3 rightHandPos = GTPlayer.Instance.RightHand.controllerTransform.position;

                    bool leftGrip = leftHEVHand.manager.GetInput(HEVHand.HEVInput.HEVHandInputType.Grab) > 0.5f;
                    bool rightGrip = rightHEVHand.manager.GetInput(HEVHand.HEVInput.HEVHandInputType.Grab) > 0.5f;

                    // Check if hands are clearly behind the head (add a small buffer zone to prevent jitter)
                    bool leftBehind = Vector3.Dot(headForward, leftHandPos - headPos) < -0.1f;
                    bool rightBehind = Vector3.Dot(headForward, rightHandPos - headPos) < -0.1f;

                    // do a distance check to make sure the hands are not too far away from the head
                    bool leftClose = Vector3.Distance(leftHandPos, headPos) < 0.6f;
                    bool rightClose = Vector3.Distance(rightHandPos, headPos) < 0.6f;
                    leftBehind = leftBehind && leftClose;

                    Transform hand = null;
                    bool leftTrigger = leftBehind && leftGrip && leftClose;
                    bool rightTrigger = rightBehind && rightGrip && rightClose;

                    if (Time.time - lastSpawnTime >= spawnCooldown)
                    {
                        if (leftTrigger)
                        {
                            if (EquipmentInteractor.instance.leftHandHeldEquipment == null)
                            {
                                hand = GTPlayer.Instance.LeftHand.controllerTransform;
                                Plugin.Instance.SpawnToolGun(hand.position, hand.rotation, true, true);
                                lastSpawnTime = Time.time;
                            }
                        }
                        else if (rightTrigger)
                        {
                            if (EquipmentInteractor.instance.rightHandHeldEquipment == null)
                            {
                                hand = GTPlayer.Instance.RightHand.controllerTransform;
                                Plugin.Instance.SpawnToolGun(hand.position, hand.rotation, true, false);
                                lastSpawnTime = Time.time;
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
                }
                HandleInput();
            }
        }
        public List<Camera> GetAllCamerasInScene()
        {
            return Camera.allCameras.ToList();
        }

        public Dictionary<Camera,float> CameraFOVs = new Dictionary<Camera, float>();

        // more chat g p tay
        private void HandleInput()
        {
            if(Plugin.Instance.menuEnabled)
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
            bool zoomIn = keyboard.bKey.isPressed;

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

        HandleMovement(moveForward, moveBackward, moveLeft, moveRight, moveUp, moveDown, increaseSpeed, lookLeft, lookRight);
            HandleMouseLook(mouse);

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
        private void UpdateHeadBobbingRotation()
        {
            var cameraTransform = GorillaTagger.Instance.mainCamera.transform;

            bool isWalking = Keyboard.current.wKey.isPressed || Keyboard.current.sKey.isPressed ||
                             Keyboard.current.aKey.isPressed || Keyboard.current.dKey.isPressed;

            if (isWalking)
            {
                _isMoving = true;
                _bobRotationTime += Time.deltaTime * _speed;

                Quaternion bobRotation = GetBobbingRotation(currentPattern);
                cameraTransform.localRotation = _baseHeadRotation * bobRotation;
            }
            else
            {
                _isMoving = false;
                _bobRotationTime = 0;
                if (currentVelocity.magnitude < 2)
                {
                    cameraTransform.localRotation = _baseHeadRotation;
                }
                else
                {
                    Quaternion bobRotation = GetBobbingRotation(currentPattern);
                    cameraTransform.localRotation = _baseHeadRotation * bobRotation;
                }
            }
        }

        private Quaternion GetBobbingRotation(BobbingPattern pattern)
        {
            float t = _bobRotationTime * _speed;
            float xoffset = 0f, yoffset = 0f, zoffset = 0f;

            switch (pattern)
            {
                case BobbingPattern.Classic:
                    xoffset = Mathf.Sin(t) * 2.0f;
                    yoffset = Mathf.Cos(t * 2.0f) * 2.0f;
                    break;

                case BobbingPattern.Lemniscate:
                    float denom = 1 + Mathf.Pow(Mathf.Sin(t), 2);
                    xoffset = (2.0f * Mathf.Cos(t)) / denom;
                    yoffset = (2.0f * Mathf.Sin(t) * Mathf.Cos(t)) / denom;
                    break;

                case BobbingPattern.Natural:
                    xoffset = Mathf.Sin(t) * 0.8f;
                    yoffset = Mathf.Sin(t * 2.0f) * 1.2f;
                    zoffset = Mathf.Cos(t * 2.0f) * 0.4f;
                    break;

                case BobbingPattern.Cycloid:
                    float radius = 1.0f;
                    xoffset = (radius * (t - Mathf.Sin(t))) % (2 * Mathf.PI) - Mathf.PI;
                    yoffset = radius * (1 - Mathf.Cos(t)) - radius;
                    xoffset *= 0.3f;
                    yoffset *= 0.3f;
                    break;

                case BobbingPattern.GoldSrc:
                    {
                        // Use horizontal speed for bobbing frequency/amplitude
                        Vector3 localVelocity = GorillaTagger.Instance.mainCamera.transform.InverseTransformDirection(currentVelocity);
                        float localSpeed = new Vector3(localVelocity.x, 0, localVelocity.z).magnitude;

                        // Bobbing parameters
                        float bobSpeed = Mathf.Clamp(localSpeed * 0.18f, 0.0f, 1.0f); 
                        float bobAmount = Mathf.Lerp(0.0f, 1.5f, bobSpeed); 

                        // Smooth the bob time
                        _bobRotationTime = Mathf.Lerp(_bobRotationTime, _bobRotationTime + Time.deltaTime * (6.0f + bobSpeed * 8.0f), 0.5f);

                        float bobSin = Mathf.Sin(_bobRotationTime) * bobAmount;
                        float bobCos = Mathf.Cos(_bobRotationTime * 2.0f) * bobAmount * 0.5f;

                        yoffset = bobSin;
                        xoffset = bobCos;

                        break;
                    }
            }

            return Quaternion.Euler(yoffset, 0f, xoffset);
        }

        private void HandleMovement(bool moveForward, bool moveBackward, bool moveLeft, bool moveRight, bool moveUp, bool moveDown, bool increaseSpeed, bool strafeLeft, bool strafeRight)
        {
            var gorillaTagger = GorillaTagger.Instance;
            Transform cameraTransform = gorillaTagger.mainCamera.transform;
            bool isGrounded = groundDetector != null ? groundDetector.IsGrounded : true;

            if (!_isCrouching)
            {
                _speed = increaseSpeed ? 4.5f : 3.0f;
            }
            else
            {
                _speed = increaseSpeed ? 2.2f : 1.5f;
            }

            if (_canMove)
            {
                Vector3 desiredVelocity = Vector3.zero;
                float friction = isGrounded ? 8.0f : 0.5f;
                float jumpForce = _bHopEnabled ? _bHopForce : 4f;

                Vector3 forward = gorillaTagger.bodyCollider.transform.forward;
                Vector3 right = gorillaTagger.bodyCollider.transform.right;

                if (moveForward)
                    desiredVelocity += forward;
                if (moveBackward)
                    desiredVelocity -= forward;

                if (_strafingEnabled)
                {
                    if (moveLeft)
                        desiredVelocity -= right;
                    if (moveRight)
                        desiredVelocity += right;
                }
                else
                {
                    if (moveLeft)
                        GTPlayer.Instance.Turn(-2f);
                    if (moveRight)
                        GTPlayer.Instance.Turn(2f);
                }

                if (strafeLeft)
                    desiredVelocity -= right;
                if (strafeRight)
                    desiredVelocity += right;

                if (desiredVelocity.magnitude > 0.1f)
                    desiredVelocity.Normalize();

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

                if (moveUp && isGrounded)
                {
                    gorillaTagger.rigidbody.velocity = new Vector3(gorillaTagger.rigidbody.velocity.x, 0, gorillaTagger.rigidbody.velocity.z);
                    gorillaTagger.rigidbody.AddForce(Vector3.up * jumpForce, ForceMode.VelocityChange);
                    if (_debug) Debug.Log("Jump executed!");
                }

                float accelerationTime = isGrounded ? 0.07f : 0.2f;
                float currentAcceleration = isGrounded ? _groundAcceleration : _airAcceleration;

                if (_bHopEnabled && !isGrounded)
                {
                    if (desiredVelocity.magnitude > 0.1f)
                    {
                        Vector3 horizontalVelocity = new Vector3(currentVelocity.x, 0, currentVelocity.z);
                        float currentSpeed = horizontalVelocity.magnitude;

                        Vector3 accelerationDir = desiredVelocity.normalized;
                        Vector3 strafeAcceleration = accelerationDir * _strafeAcceleration * Time.deltaTime;

                        float projVel = Vector3.Dot(horizontalVelocity, accelerationDir);
                        float accelVel = _strafeAcceleration * Time.deltaTime;

                        if (projVel + accelVel < _bHopMaxSpeed)
                        {
                            currentVelocity += strafeAcceleration;

                            horizontalVelocity = new Vector3(currentVelocity.x, 0, currentVelocity.z);
                            if (horizontalVelocity.magnitude > _bHopMaxSpeed)
                            {
                                horizontalVelocity = horizontalVelocity.normalized * _bHopMaxSpeed;
                                currentVelocity.x = horizontalVelocity.x;
                                currentVelocity.z = horizontalVelocity.z;
                            }
                        }
                    }

                    float airDrag = 0.03f;
                    if (currentVelocity.magnitude > 0.1f)
                    {
                        currentVelocity *= (1.0f - (airDrag * Time.deltaTime));
                    }

                    if (desiredVelocity.magnitude > 0.1f)
                    {
                        Vector3 horizontalVelocity = new Vector3(currentVelocity.x, 0, currentVelocity.z);

                        Vector3 airStrafeDir = new Vector3(desiredVelocity.x, 0, desiredVelocity.z).normalized;

                        float projVel = Vector3.Dot(horizontalVelocity, airStrafeDir);

                        if (projVel < _maxAirStrafeSpeed)
                        {
                            currentVelocity += airStrafeDir * _airStrafeAcceleration * Time.deltaTime;

                            horizontalVelocity = new Vector3(currentVelocity.x, 0, currentVelocity.z);
                            if (horizontalVelocity.magnitude > _maxAirStrafeSpeed)
                            {
                                horizontalVelocity = horizontalVelocity.normalized * _maxAirStrafeSpeed;
                                currentVelocity.x = horizontalVelocity.x;
                                currentVelocity.z = horizontalVelocity.z;
                            }
                        }
                    }
                }
                else
                {
                    if (desiredVelocity.magnitude > 0.1f)
                    {
                        Vector3 targetVelocity = desiredVelocity * _speed;

                        Vector3 velocityChange = Vector3.Lerp(
                            new Vector3(currentVelocity.x, 0, currentVelocity.z),
                            new Vector3(targetVelocity.x, 0, targetVelocity.z),
                            Time.deltaTime / accelerationTime
                        );

                        currentVelocity.x = velocityChange.x;
                        currentVelocity.z = velocityChange.z;
                    }
                    else if (isGrounded)
                    {
                        currentVelocity.x = Mathf.Lerp(currentVelocity.x, 0, friction * Time.deltaTime);
                        currentVelocity.z = Mathf.Lerp(currentVelocity.z, 0, friction * Time.deltaTime);
                    }
                }

                gorillaTagger.rigidbody.transform.position += currentVelocity * Time.deltaTime;

                if (desiredVelocity.magnitude > 0)
                {
                    float bobMagnitude = isGrounded ? 0.15f : 0.05f;
                    float bobFrequency = _speed * 3.5f;

                    float bodyBob = 1.9691f + Mathf.Sin(Time.time * bobFrequency) * bobMagnitude;
                    float breathingEffect = Mathf.Sin(Time.time * 1.5f) * 0.025f;
                    SetBodyColliderScale(new Vector3(0, bodyBob + breathingEffect, 0));
                }
            }

            if (moveDown)
            {
                SetBodyColliderScale(new Vector3(0, 1.1f, 0));
            }

            if (!_isMoving && !moveDown)
            {
                float idleBreathing = Mathf.Sin(Time.time * 1.5f) * 0.05f;
                float minorSway = Mathf.Sin(Time.time * 0.7f) * 0.02f;
                SetBodyColliderScale(new Vector3(0, 1.9691f + idleBreathing + minorSway, 0));
            }

            _isCrouching = moveDown;

            if (_debug && groundDetector != null && Keyboard.current.hKey.isPressed)
            {
                Debug.Log($"Is Grounded: {groundDetector.IsGrounded}, Ground Distance: {groundDetector.GroundDistance:F2}, Velocity: {currentVelocity:F2}");
            }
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
        private void HandleMouseLook(Mouse mouse)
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

            if (mouse == null || !mouse.rightButton.isPressed)
            {
                if (!GPhys.Types.GlobalEffects.ScreenEffects.Instance.isFollowingObject)
                {
                    GTPlayer.Instance.Turn(lookDelta.x / 10f);
                }
                HEVSuit.FollowYawOffset += lookDelta.x / 10f;
                Vector3 headRotation = GorillaTagger.Instance.offlineVRRig.headConstraint.eulerAngles;
                headRotation.x -= lookDelta.y / 10f;

                if (headRotation.x > 180f)
                {
                    headRotation.x -= 360f;
                }

                headRotation.x = Mathf.Clamp(headRotation.x, -60f, 60f);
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
                    GTPlayer.Instance.headCollider.transform.localEulerAngles = new Vector3(GTPlayer.Instance.headCollider.transform.localEulerAngles.x - lookDelta.y / 10f, 0f, 0f);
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
                Quaternion bobRotation = GetBobbingRotation(currentPattern);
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
                StopAllCoroutines();
                scheduledSequences.Clear();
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
            foreach (var step in sequence.steps)
            {
                if (!string.IsNullOrEmpty(step.soundName))
                    PlaySound(step.soundName, step.pitch, showCaption);
                else if (step.soundClip != null)
                    PlaySound(step.soundClip, step.pitch);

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
                case "hev_logon":
                    currentIntroStage = SuitIntroStage.Logon;
                    VRGUI.Instance.StartCoroutine(VRGUI.Instance.ShowHEVIntroStage1());
                    break;

                case "powerarmor_on":
                    currentIntroStage = SuitIntroStage.HighImpactReactiveArmor;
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
                StopAllCoroutines();
                scheduledSequences.Clear();
                sequencePlaying = false;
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
