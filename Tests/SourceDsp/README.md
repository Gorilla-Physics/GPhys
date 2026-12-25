# Source DSP offline tests

Runs the ported Source dsp engine - the same files `GPhys.csproj` compiles, no Unity
involved - over fixed test signals at 44100 hz and measures what comes out.

```powershell
pwsh Tests/SourceDsp/Run.ps1
pwsh Tests/SourceDsp/Run.ps1 -Wavs out          # also write a wav per preset and per room
pwsh Tests/SourceDsp/Run.ps1 -Probe 101         # dump one preset's chain and behaviour
pwsh Tests/SourceDsp/Run.ps1 -Update            # accept new numbers into baseline.txt
```

What it checks:

- `dsp_presets.txt` parses to exactly the 134 presets Half-Life 2 ships.
- The fixed point helpers behave like the C++ they came from: arithmetic right shift,
  truncation toward zero, `PBITS`/`PMAX`, and the `+/-32767` clip.
- Every preset allocates, runs, and does not blow up or run away under full scale noise.
  Four presets - 44, 46, 48 and 101 - are level driven (pitch shift, two gates and a gated
  reverb) and stay shut for a single impulse, so they are checked with a sustained tone.
- All eleven automatic room shapes come out of `DspConstructPreset` for rooms sized from
  source's own thresholds: duct, hall, tunnel, shaft, room, courtyard, alley, street and the
  four open-sided variants.
- Two renders of the same preset are bit identical, and the result does not depend on the
  audio block size.
- Peak, rms, decay time and tail length for all 134 presets and all 16 room cases match
  `baseline.txt`. That file is the regression: a change to any kernel moves a number in it.

`baseline.txt` is committed. The wavs are not - render them when you want to listen.
