# GPhys test mode

Lets a script (or Claude) drive a running game: spawn things, change maps, read state and logs,
take screenshots, and assert on what it sees. Off unless the game is started with a test flag.

1. Build GPhys (the build copies `GPhys.dll` into `Gorilla Tag\BepInEx\plugins\GPhys`; close the game first).
2. Start the game in test mode and drive it:

```powershell
.\gphys-test.ps1 -Launch -Wait          # start, wait until GPhys has loaded
.\gphys-test.ps1 status
.\gphys-test.ps1 "spawn Gunship_P"
.\gphys-test.ps1 -Interactive           # type commands, empty line quits
```

Or run a whole script unattended; the game quits when it's done (exit code 1 if any line failed):

```powershell
.\gphys-test.ps1 -Launch -Script .\smoke.txt -Exit -Wait
```

Launch flags (added to Gorilla Tag's command line): `-gphys-test`, `-gphys-test-port <n>` (default 27850),
`-gphys-test-script <file>`, `-gphys-test-out <file>`, `-gphys-test-exit`, `-gphys-test-enable <a,b>`. The game
listens on 127.0.0.1 only. Send `help` for the commands; they're also listed in `GPhys/Types/TestMode.cs`.

## Running in the background

Test mode runs out of the way: the window is hidden, the game is muted, and GPhys skips the loading room,
language/EULA/credits/intro, achievements, the GPhys server, Steam/campaign map bundles, Lambda caches and
PSVR2. Once loaded, the player is put in **TestArena**: a flat 1 km plane under Unity's default sky.
`wait_ready` (and a script's first line) waits for that. Screenshots render a camera into a texture, so they
work with the window hidden.

Turn things back on per test with `-Enable` (or `enable <feature>` lines anywhere in a script, read at launch):

| feature | what it brings back |
| --- | --- |
| `window` | the game window (also `-Show`) |
| `audio` | sound |
| `loading` | loading room/screen and music |
| `intro` | language select, EULA, credits, HEV/First Impression intro |
| `achievements` | achievements download |
| `network` | GPhys server connection and developer status |
| `maps` | Steam map discovery and campaign/First Impression/Be The Monster bundles |
| `lambdacaches` | Lambda cache spawning |
| `psvr2` | PSVR2 controllers |
| `lobby` | stay in the Gorilla Tag map instead of TestArena |

```powershell
.\gphys-test.ps1 -Launch -Script .\lag-forest.txt -Exit -Wait      # the script says "enable lobby"
.\gphys-test.ps1 -Launch -Wait -Show -Enable audio
```

## Finding stutters

`hitches [seconds] [ms]` lists frames slower than `ms` (default 50; frames over 20 ms are recorded) in the last
`seconds`. `perf` lists timed work (`PerfProbe.Time("name")` scopes: count, total, average and worst ms), and
`perf reset` clears it; anything over 4 ms is also logged as `[Perf]`. Outside test mode the probes record with
`gphys_perf_probes 1`. See `lag-forest.txt` and `lag-arena.txt`.

## Watching source map npcs

`gaze [npc]` says where talking actors look, what they play and which face muscles are on. `ent_fire <name> <input>
[parameter]` pokes a map entity, handy for starting a scene without playing up to it. `walk <npc> <x y z> [run]` stops
an NPC thinking and sends them somewhere, `route <npc>` says if they're on a straight line, valve's nodes or the navmesh.
