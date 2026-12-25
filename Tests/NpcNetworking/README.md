# Two-client NPC regression

Use two isolated game copies with GPhys installed, a current asset bundle, and
single-instance mode disabled in each copy. Run in an empty TestArena. The
probe disables NPC thinking and removes ragdolls between cases.

1. Run `Tests/NpcNetworking/BuildPair.ps1 -Lab "$env:TEMP/GPhysPairLab"`
   after restoring the project. Copy the resulting `obj/GPhys.dll` to
   `BepInEx/plugins/GPhys` in both test copies only.
2. Launch both copies with `-gphys-test -gphys-test-dir <repo>` and
   `-gphys-test-port 27951` for the owner or `-gphys-test-port 27952` for
   the receiver. Wait for both to report ready via
   `Tests/TestMode/gphys-test.ps1 -Port <port> status`.
3. Run `python Tests/NpcNetworking/paired.py <new-output-directory>`.
   Append catalog keys to select a subset. Each case saves a JSON trace.
   Run with `--report` after the directory to rebuild the full comparison
   from existing traces. Quit each test instance with the test-mode
   `quit` command.

For an older bundle missing zombie assets, setting `GPHYS_PAIR_ZOMBIE_ASSETS`
to the Unity project's NPCs/Zombie directory before launching both clients
allows the probe to load missing bytes and textures from source. Such a run
does not verify bundle packaging.

The loopback driver relays pose data and corpse packets between game processes.
It requests an attack animation when available, sets expression controls, and
triggers death on both sides. The rebel case delays the first appearance
packet for 3.5 seconds to exercise the local fallback. The driver pauses the
owner while reading each of four corpse samples so physics cannot advance
between encoding a packet and reading its reference pose.

The receiver records a take, saves it, clears
the library, reloads it, and compares playback with the recorded samples.
The report measures bone rotations in degrees and facial weights on a 0–100
scale. A missing attack name means no matching clip was selected.
The report flags live rotations over 3°, corpse rotations over 1°, and
playback rotations over 0.2°. Facial tolerances are 0.25 for networking and
0.06 for playback. Comparisons use the local rotations of named skin bones.

This exercises pose replication and recording independently of Photon delivery,
AI decisions, combat damage, projectiles, and the network death trigger.
