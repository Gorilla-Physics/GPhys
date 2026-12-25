# Source DSP room tests

Builds eleven rooms out of boxes in an isolated Unity project - duct, hall, tunnel, closet,
room, warehouse, courtyard, alley, street, a three-walled yard and an open field - lays a grid
of ground nodes across each floor, then runs the shipped probe and preset code over them.

```powershell
pwsh Tests/SourceDspRooms/Run.ps1
pwsh Tests/SourceDspRooms/Run.ps1 -Out D:\dsprooms      # keep the captures somewhere
```

What it checks, per room:

- the 20-trace probe measures a box close to the one that was built,
- the measured room reads back as the shape it was built to be,
- `DspConstructPreset` turns those measurements into a real preset,
- that preset rings on after a 100 ms burst ends, and different rooms ring for different
  lengths - a closet is not a tunnel.

It also walks every ground node in every room through the probe, which is the baking pass the
game runs when a scene loads, and checks none of them throw.

Output in `$Out`:

- `result.txt` - PASS/FAIL plus the measured size, shape, size class and preset per room
- `shots/NN_<room>.png` - one screenshot per room, looking down its length
- `frames/*.png` - a camera walk through every room
- `rooms.mp4` - those frames stitched at 24 fps, if ffmpeg is on PATH
- `wavs/room_<name>.wav` - the burst rendered through each room's own preset

Only the dsp files, `SourceDspProbes.cs` and `Singleton.cs` are copied in: the probe's
PathFinder and surface-material hooks are injected by the fixture, so none of the rest of
GPhys has to load. `SourceDspProbeBindings.cs` is what wires them up in the real game.
