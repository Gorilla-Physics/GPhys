# Antlion Guard port

The replacement uses the guard, shared LegIK adapter, HL2FXLibrary methods and Source map input bindings together. Rebuild the Unity asset bundle from the edited project before deploying the DLL. Existing bundles contain the oversized model and old animation curves.

## What was compared

- [Valve server implementation](https://github.com/ValveSoftware/source-sdk-2013/blob/master/src/game/server/hl2/npc_antlionguard.cpp), the local single-player SDK client guard, fx_blood.cpp, c_func_dust.cpp and mod_hl2/cfg/skill.cfg.
- The local Half-Life 2 VR hl2_misc VPK supplied models/antlion_guard.mdl. Its attachments, bind lengths, pose parameters, hitboxes, movement blocks and animation events were read directly. Other model editions may differ.
- Unity 6000.0.57f1 loaded BundledAssets/GPhys/Prefabs/AntlionGuard_P.prefab and its rockSolidTwin controller. Source world vectors map from (x,y,z) to (-y,z,x). One HU is 0.019 m. FBX bone-local axes already include the import rotation.

## Prefab audit

The root and NPC_Guard now both have unit scale. The NPC_Guard.fbx importer uses 0.019 instead of 1. The old model transform used 0.0251508. The head-parent distance changed from 0.84676 to 0.63968 m (33.667 HU). The rear foot-parent distance changed from 1.16474 to 0.87989 m (46.31 HU). The model offset, box, navigation hull, effect and rig scales were adjusted. Position keys and tangents in the original 38 controller clips needed scaling as well. Other standalone clips remain at the old import settings. Convert those before adding them to this controller.

Paths below use B for NPC_Guard/Antlion_guard_reference.002_skeleton/Antlion_Guard.body and S for L or R.

| Source reference | Verified prefab path or gap |
| --- | --- |
| head, used here for sight | B/Antlion_Guard.spine1/Antlion_Guard.spine2/Antlion_Guard.spine3/Antlion_Guard.head |
| 0 and 1, zero offset | B/Antlion_Guard.arm_shoulder_S/Antlion_Guard.arm1_S/Antlion_Guard.arm2_S/Antlion_Guard.finger1_S. Bone origins exist, named markers absent. |
| leftfront and rightfront | B/Antlion_Guard.spine1/Antlion_Guard.claw1_S/Antlion_Guard.claw2_S/Antlion_Guard.claw3_S/claw3_S_ending. Source local +X 60 HU maps along the imported negative X axis. Old offsets measured 1.427 m with lateral drift. New local (-0.0114,0,0) under the 100x armature measures 1.140 m on both sides. |
| rear feet | B/Antlion_Guard.pelvis/Antlion_Guard.leg_shoulder_S/Antlion_Guard.leg1_S/Antlion_Guard.leg2_S/Antlion_Guard.foot_S |
| IK and blood | NPC_Guard/Rig 1/{LFTarget,RFTarget,LBTarget,RBTarget} and NPC_Guard/Effects/Bleeding/BleedingMist. Shared LegIK handles grounding and foot locks. |
| attach_glow1 and attach_glow2 | Missing from both the inspected model and the prefab. These are cavern breed references. |

The model has 20 group-0 hitboxes covering body, pelvis, spine1â€“3, head, paired claw1â€“3, arm1, finger1 and leg1â€“2. The prefab has one body box and four foot spheres. Per-bone damage volumes are absent. The 40 HU radius and 100 HU tall navigation hull is separate from the body collider.

## Animation and gameplay

- move_yaw (-180 to 180) maps to local MoveX/MoveZ. HeadRotate/HRot uses HeadYaw (-80 to 80) and HeadPitch (-30 to 90) normalized to the controller. The throw pose (-45 to 45) selects ThrowLeft, ThrowMiddle or ThrowRight.
- MoveLayer contains Walk and Run with idle, alert and injured blends, Shove, Bark, Roar, FloorBreak, Death, four PhysHit directions, LargePain, ChargeStart, ChargeLoop, ChargeStop, ChargeCancel and ChargeCrash1â€“3. Additives contains ChargeHit and Anticipate. The model's shove event occurs at 0.5 s, with 2.1 s total recovery including windup. The controller's 1.75 s clip is retimed.
- ChargeStop uses the original 56 poses decoded from the model and its .ani file at 30 fps. Its non-looping clip lasts 55/30 seconds. No dedicated turn, full run, cover, peek, sneak, search, light flinch or fireattack states. The ordinary guard uses a NavMeshAgent and timed motion in place of Source root motion. Both guards share `AntlionGuardRagdoll_P`. No specific gib models are required by the ordinary death path.
- The SDK declares the three skill variables at zero. Zero selects skill.cfg values of 500 health, 20 player charge damage and 10 player shove damage. Positive overrides are honored. NPC hits deal 250. The local bullet multiplier is 0.25 with a one-point floor. GPhys lacks separate buckshot and thrown-object flags. Crush damage caps at 100.
- Map keys startburrowed and allowbark and inputs for unburrowing, barking, physics preference, charge and shove targets and ragdoll are connected. Summoned antlions use the existing spawn path. Task changes, charge gestures, shove sounds, dust, shell flecks and bleeding use the existing npcfx channel. GNPC handles damage routing and death. Remote player launches, hit locations and owner-side flinch behavior for forwarded damage are limited by the existing packets.

## Audio and effects

| Script event | Bundle clip names without .wav |
| --- | --- |
| Shove, HitHard | alg_shove1 |
| StepLight, StepHeavy, including indoor variants | alg_foot_light1, alg_foot_light2, alg_foot_heavy1, alg_foot_heavy2 |
| Anger, Roar | alg_angry1, alg_angry2, alg_angry3 |
| GrowlHigh, BreathSound, GrowlIdle, Confused | alg_growl_high, alg_growl_idle, alg_confused1 |
| Die, Fallover | alg_antlion_guard_die1, alg_antlion_guard_die2, body_medium_break2 |
| NPC_Antlion.BurrowOut | antlion_digup1 |

SniffFound (sniff_found1.wav) was absent. Pain_Roar, ShellCrack, FrustratedRoar and the far footsteps come from ep1 and ep2. The near footstep layer is left out on purpose, it was too loud. HunterDamage uses 32 billboard flecks. The HL2FX prefab has cement materials only for flecks, so they are tinted until fleck_antlion1 and fleck_antlion2 renderers are supplied. Dust uses particle_noisesphere. Bleeding uses the prefab systems at half and quarter health.

## Foot timing

With the matching `antlion_guard.ani` beside the model, run
`python Tests/AntlionGuard/DumpIK.py path/to/antlion_guard.mdl` to print the compiled IK timing in QC frame units.
The four range values mark the start of terrain influence, full contact, start of release and end of influence.
The left front walk range is `6 11 21 26` over a 20-frame cycle. The lock starts at frame 11 and persists across the loop.
The forward run uses `7 10 16 19` over 12 frames. Hurt runs release all four feet.

`AntlionGuardFootIK` samples the active movement clips after the Animator updates, blends terrain influence and uses the lowest active lock weight.
The Unity fixture checks contact and release frames and measures the actual front claw during two moving walk strides with idle blended in.

## Footstep audio

Run `python Tests/AntlionGuard/DumpFootsteps.py path/to/antlion_guard.mdl` to list sequence names, normalized cycles and event names.
The controller's Walk and Run states use `walk1` and `uprun1`. Animation events belong to the sequence, so blending directions does not multiply the sounds.
The two steps at 50% of the run and both heavy steps at 35/36 of charge start are intentional.
The Source shove handler emits a light step at 10/42. Idle, hurt run and charge cancel have no steps.
The `charge_stop` sequence releases all four IK chains for frames 0 through 55. Light steps occur at frames 7, 10, 22, 40 and 48. Heavy steps occur at 10, 12, 21, 25, 37 and 42.

The fixture records heavy and light playback requests through the real Animator, including loop boundaries, skipped frames and crossfades.

## Limits and verification

This covers ordinary combat. Source's patrol, unreachable and cover schedules, squad slots, continuous sound envelopes, danger sounds, object trajectories, collision impulses and animation event tracks are approximated or incomplete. The ep2 guardian (`AntlionGuardian_P`, `GuardianRegression.cs`) has the cavern behavior, poison, glows and summoned antlion retreat, and remote players get poisoned through `poisonplayer` (see `Tests/Poison`). Scripted outputs and the full Source collision damage table remain unported.

Run Tests/AntlionGuard/Run.ps1 against the edited Unity project. The fixture samples the real clips and additive layers, checks the rig and attachments, builds a NavMesh and tests charge gates, a wall, cooldown, melee timing, damage and burrowing. Game services are stand-ins. It does not exercise live Gorilla Tag, multiplayer, rendered effects or audio playback.

`GuardRagdoll.cs` kills both guards and drops `AntlionGuardRagdoll_P`: 19 hulls, masses, damping and joint limits come from `antlion_guard.phy`, and `Settle` is HL2's sleep after five seconds.
