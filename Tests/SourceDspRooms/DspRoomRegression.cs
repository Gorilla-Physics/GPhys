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
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using GPhys.Types.SourceDsp;
using UnityEngine;

namespace GPhys.Tests.SourceDspRooms
{
    internal class DspRoomRegression : MonoBehaviour
    {
        private static readonly string[] ShapeNames =
        {
            "room", "duct", "hall", "tunnel", "street", "alley",
            "courtyard", "open space", "open wall", "open street", "open courtyard",
        };

        private readonly List<string> _report = new List<string>();
        private int _failures;

        private string _resultPath;
        private string _shotDir;
        private string _frameDir;

        private Camera _camera;
        private DspEngine _engine;

        private readonly Dictionary<string, List<Vector3>> _nodesByRoom = new Dictionary<string, List<Vector3>>();
        private readonly Dictionary<string, Vector3> _centreByRoom = new Dictionary<string, Vector3>();

        private static string Arg(string name, string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();

            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1].Trim('"');
            }

            return fallback;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            new GameObject("DspRoomRegression").AddComponent<DspRoomRegression>();
        }

        private void Start()
        {
            _resultPath = Arg("-dspRoomResult", Path.Combine(Application.persistentDataPath, "result.txt"));
            _shotDir = Arg("-dspRoomShots", Path.Combine(Application.persistentDataPath, "shots"));
            _frameDir = Arg("-dspRoomFrames", Path.Combine(Application.persistentDataPath, "frames"));

            Directory.CreateDirectory(_shotDir);
            Directory.CreateDirectory(_frameDir);

            StartCoroutine(RunAll());
        }

        private void Fail(string what)
        {
            _failures++;
            _report.Add("FAIL  " + what);
            Debug.Log("FAIL  " + what);
        }

        private void Pass(string what)
        {
            _report.Add("pass  " + what);
            Debug.Log("pass  " + what);
        }

        private void Check(bool ok, string what)
        {
            if (ok)
                Pass(what);
            else
                Fail(what);
        }

        private IEnumerator RunAll()
        {
            BuildWorld();

            yield return null;

            MeasureRooms();

            yield return RunAudio();

            yield return CaptureShots();

            yield return CaptureVideoFrames();

            Finish();
        }


        private void BuildWorld()
        {
            DspRoomFixture.Layout();

            GameObject lightGo = new GameObject("sun");
            Light sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            lightGo.transform.rotation = Quaternion.Euler(52f, 36f, 0f);

            GameObject camGo = new GameObject("camera");
            _camera = camGo.AddComponent<Camera>();
            _camera.backgroundColor = new Color(0.07f, 0.08f, 0.10f);
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.fieldOfView = 70f;
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = 2000f;

            camGo.AddComponent<AudioListener>();

            List<Vector3> allNodes = new List<Vector3>();

            for (int i = 0; i < DspRoomFixture.Rooms.Length; i++)
            {
                FixtureRoom r = DspRoomFixture.Rooms[i];

                DspRoomFixture.Build(r, out List<Vector3> nodes);

                _nodesByRoom[r.Name] = nodes;
                _centreByRoom[r.Name] = r.Origin + new Vector3(0f, 1.6f, 0f);

                allNodes.AddRange(nodes);
            }

            SourceDspProbes.SurfaceReflectivity = ReflectivityOfCollider;

            DspEngine.PresetTextProvider = () =>
            {
                TextAsset ta = Resources.Load<TextAsset>("dsp_presets");

                return ta != null ? ta.text : null;
            };

            Debug.Log("built " + DspRoomFixture.Rooms.Length + " rooms, " + allNodes.Count + " ground nodes");
        }

        private static float ReflectivityOfCollider(Collider c)
        {
            if (c == null)
                return 0.5f;

            string n = c.gameObject.name;

            int underscore = n.IndexOf('_');

            string material = underscore > 0 ? n.Substring(0, underscore) : n;

            return DspRoomFixture.ReflectivityOfMaterial(material);
        }


        private void MeasureRooms()
        {
            SourceDspProbes probes = SourceDspProbes.Instance;

            _engine = new DspEngine();

            if (!_engine.InitAll(true))
            {
                Fail("dsp_presets.txt did not load");
                return;
            }

            Pass("dsp_presets.txt loaded, " + _engine.CPsetTemplates + " presets");

            for (int i = 0; i < DspRoomFixture.Rooms.Length; i++)
            {
                FixtureRoom r = DspRoomFixture.Rooms[i];

                SourceDspProbes.EyeHeight = Mathf.Min(1.6f, r.Height * 0.5f);

                DspRoomProbe probe = probes.MeasureRoom(r.Origin);

                if (probe == null || !probe.Valid)
                {
                    Fail(r.Name + " could not be measured");
                    continue;
                }

                int ipset = _engine.DspConstructPreset(probe.SkyAbove, probe.Width, probe.Length, probe.Height,
                                                       probe.Diffusion, probe.Reflectivity, probe.SurfaceRefl, i);

                int shape = _engine.LastAutoShape;

                string measured = string.Format(CultureInfo.InvariantCulture,
                    "{0,-11} built {1:F1}x{2:F1}x{3:F1} m, measured {4:F1}x{5:F1}x{6:F1} m, sky {7}, refl {8:F2}, shape {9}, size {10}, preset {11}",
                    r.Name, r.Width, r.Length, r.Height,
                    probe.Width / 39.3701f, probe.Length / 39.3701f, probe.Height / 39.3701f,
                    probe.SkyAbove ? "yes" : "no",
                    probe.Reflectivity,
                    shape >= 0 && shape < ShapeNames.Length ? ShapeNames[shape] : shape.ToString(),
                    _engine.LastAutoSize, ipset);

                _report.Add("      " + measured);
                Debug.Log(measured);

                Check(ipset > 0, r.Name + " builds an automatic preset");

                if (r.ExpectShape >= 0)
                {
                    Check(shape == r.ExpectShape,
                          r.Name + " reads as " + ShapeNames[r.ExpectShape]
                          + " (got " + (shape >= 0 && shape < ShapeNames.Length ? ShapeNames[shape] : shape.ToString()) + ")");
                }

                float traceLenM = SourceDspProbes.DasRoomTraceLenInches / 39.3701f;

                float measuredWidth = probe.Width / 39.3701f;
                float measuredLength = probe.Length / 39.3701f;
                float measuredHeight = probe.Height / 39.3701f;

                if (DspRoomFixture.FullyEnclosed(r))
                {
                    float shortSide = Mathf.Min(r.Width, r.Length);
                    float diagonal = Mathf.Sqrt(r.Width * r.Width + r.Length * r.Length);

                    float slack = Mathf.Max(1.5f, shortSide * 0.25f);

                    Check(measuredWidth > shortSide - slack && measuredWidth < diagonal + slack,
                          r.Name + " width measures between its short side and its diagonal ("
                          + measuredWidth.ToString("F1") + " m in " + (shortSide - slack).ToString("F1")
                          + ".." + (diagonal + slack).ToString("F1") + " m)");

                    Check(measuredLength > shortSide - slack && measuredLength < diagonal + slack,
                          r.Name + " length measures between its short side and its diagonal ("
                          + measuredLength.ToString("F1") + " m in " + (shortSide - slack).ToString("F1")
                          + ".." + (diagonal + slack).ToString("F1") + " m)");
                }
                else
                {
                    Check(measuredLength > traceLenM * 0.9f,
                          r.Name + " reads its open side as unbounded ("
                          + measuredLength.ToString("F0") + " m of " + traceLenM.ToString("F0") + " m)");
                }

                if (r.Ceiling)
                {
                    float hErr = Mathf.Abs(measuredHeight - r.Height);

                    Check(hErr < Mathf.Max(1.0f, r.Height * 0.25f),
                          r.Name + " height measures within tolerance (off by " + hErr.ToString("F2") + " m)");

                    Check(!probe.SkyAbove, r.Name + " has a ceiling, so nothing sees sky above it");
                }
                else
                {
                    Check(measuredHeight > traceLenM * 0.9f,
                          r.Name + " reads its missing ceiling as unbounded ("
                          + measuredHeight.ToString("F0") + " m of " + traceLenM.ToString("F0") + " m)");

                    Check(probe.SkyAbove, r.Name + " has no ceiling, so it reads as outside");
                }
            }

            int ok = 0, total = 0;

            foreach (KeyValuePair<string, List<Vector3>> kv in _nodesByRoom)
            {
                for (int i = 0; i < kv.Value.Count; i++)
                {
                    total++;

                    DspRoomProbe p = probes.MeasureRoom(kv.Value[i]);

                    if (p != null && p.Valid)
                        ok++;
                }
            }

            Check(ok > total * 3 / 4, "most ground nodes produce a probe (" + ok + " of " + total + ")");
        }


        private IEnumerator RunAudio()
        {
            if (_engine == null)
                yield break;

            string wavDir = Arg("-dspRoomWavs", null);

            if (wavDir != null)
                Directory.CreateDirectory(wavDir);

            SourceDspProbes probes = SourceDspProbes.Instance;

            float shortest = float.MaxValue;
            float longest = 0f;
            string shortestName = null, longestName = null;

            for (int i = 0; i < DspRoomFixture.Rooms.Length; i++)
            {
                FixtureRoom r = DspRoomFixture.Rooms[i];

                DspRoomProbe probe = probes.MeasureRoom(r.Origin);

                if (probe == null || !probe.Valid)
                    continue;

                DspEngine e = new DspEngine();
                e.InitAll(true);

                int ipset = e.DspConstructPreset(probe.SkyAbove, probe.Width, probe.Length, probe.Height,
                                                 probe.Diffusion, probe.Reflectivity, probe.SurfaceRefl, i);

                int idsp = e.DspAlloc(ipset, 0.0f, 1);

                if (idsp < 0)
                {
                    Fail(r.Name + " could not allocate its dsp");
                    e.FreeAll();
                    continue;
                }

                int rate = DspMath.SoundDmaSpeed;
                int frames = rate * 2;

                SamplePair[] all = new SamplePair[frames];
                SamplePair[] block = new SamplePair[512];

                int written = 0;

                while (written < frames)
                {
                    int n = Mathf.Min(block.Length, frames - written);

                    for (int k = 0; k < n; k++)
                    {
                        int t = written + k;

                        int sample = t < rate / 10
                            ? (int)(12000.0 * Mathf.Sin(2f * Mathf.PI * 1000f * t / rate))
                            : 0;

                        block[k].Left = sample;
                        block[k].Right = sample;
                    }

                    e.DspProcess(idsp, block, n);

                    Array.Copy(block, 0, all, written, n);

                    written += n;
                }

                int peak = 0;
                int lastAudible = 0;

                for (int k = 0; k < frames; k++)
                {
                    int a = Mathf.Max(Mathf.Abs(all[k].Left), Mathf.Abs(all[k].Right));

                    if (a > peak)
                        peak = a;

                    if (a > 8)
                        lastAudible = k;
                }

                float tailMs = lastAudible * 1000f / rate;

                string line = r.Name.PadRight(11) + " peak " + peak + ", tail " + tailMs.ToString("F0") + " ms";

                _report.Add("      " + line);
                Debug.Log(line);

                Check(peak > 0, r.Name + " makes sound through its own preset");

                Check(tailMs > 120f, r.Name + " rings on after the burst ends (" + tailMs.ToString("F0") + " ms)");

                if (tailMs < shortest)
                {
                    shortest = tailMs;
                    shortestName = r.Name;
                }

                if (tailMs > longest)
                {
                    longest = tailMs;
                    longestName = r.Name;
                }

                if (wavDir != null)
                    WriteWav(Path.Combine(wavDir, "room_" + r.Name.Replace(' ', '_') + ".wav"), all, frames, rate);

                e.FreeAll();

                yield return null;
            }

            Check(longest > shortest * 1.2f,
                  "different rooms ring for different lengths (" + shortestName + " " + shortest.ToString("F0")
                  + " ms vs " + longestName + " " + longest.ToString("F0") + " ms)");
        }

        private static void WriteWav(string path, SamplePair[] samples, int count, int rate)
        {
            using FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write);
            using BinaryWriter w = new BinaryWriter(fs);

            int dataBytes = count * 4;

            w.Write(new[] { 'R', 'I', 'F', 'F' });
            w.Write(36 + dataBytes);
            w.Write(new[] { 'W', 'A', 'V', 'E' });
            w.Write(new[] { 'f', 'm', 't', ' ' });
            w.Write(16);
            w.Write((short)1);
            w.Write((short)2);
            w.Write(rate);
            w.Write(rate * 4);
            w.Write((short)4);
            w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' });
            w.Write(dataBytes);

            for (int i = 0; i < count; i++)
            {
                w.Write((short)Mathf.Clamp(samples[i].Left, -32768, 32767));
                w.Write((short)Mathf.Clamp(samples[i].Right, -32768, 32767));
            }
        }


        private IEnumerator CaptureShots()
        {
            for (int i = 0; i < DspRoomFixture.Rooms.Length; i++)
            {
                FixtureRoom r = DspRoomFixture.Rooms[i];

                Vector3 eye = r.Origin + new Vector3(0f, Mathf.Min(1.6f, r.Height * 0.6f), -r.Length * 0.45f);

                _camera.transform.position = eye;
                _camera.transform.rotation = Quaternion.Euler(r.Ceiling ? 0f : -18f, 0f, 0f);

                yield return new WaitForEndOfFrame();

                Shoot(Path.Combine(_shotDir, (i + 1).ToString("D2") + "_" + r.Name.Replace(' ', '_') + ".png"));
            }

            Check(Directory.GetFiles(_shotDir, "*.png").Length == DspRoomFixture.Rooms.Length,
                  "a screenshot per room");
        }

        private IEnumerator CaptureVideoFrames()
        {
            const int framesPerRoom = 12;

            int frame = 0;

            for (int i = 0; i < DspRoomFixture.Rooms.Length; i++)
            {
                FixtureRoom r = DspRoomFixture.Rooms[i];

                float eyeY = Mathf.Min(1.6f, r.Height * 0.6f);

                for (int k = 0; k < framesPerRoom; k++)
                {
                    float t = k / (float)(framesPerRoom - 1);

                    Vector3 from = r.Origin + new Vector3(0f, eyeY, -r.Length * 0.45f);
                    Vector3 to = r.Origin + new Vector3(0f, eyeY, r.Length * 0.45f);

                    _camera.transform.position = Vector3.Lerp(from, to, t);
                    _camera.transform.rotation = Quaternion.Euler(r.Ceiling ? 0f : -18f, 0f, 0f);

                    yield return new WaitForEndOfFrame();

                    Shoot(Path.Combine(_frameDir, frame.ToString("D5") + ".png"));

                    frame++;
                }
            }

            ReleaseCaptureTargets();

            Check(frame == DspRoomFixture.Rooms.Length * framesPerRoom,
                  "captured " + frame + " video frames");
        }

        private RenderTexture _rt;
        private Texture2D _readback;
        private int _shotWidth, _shotHeight;

        private void EnsureCaptureTargets()
        {
            int w = Mathf.Clamp(Screen.width, 640, 1280);
            int h = Mathf.Clamp(Screen.height, 360, 720);

            if (_rt != null && _shotWidth == w && _shotHeight == h)
                return;

            ReleaseCaptureTargets();

            _shotWidth = w;
            _shotHeight = h;

            _rt = new RenderTexture(w, h, 24);
            _rt.Create();

            _readback = new Texture2D(w, h, TextureFormat.RGB24, false);
        }

        private void ReleaseCaptureTargets()
        {
            if (_readback != null)
            {
                Destroy(_readback);
                _readback = null;
            }

            if (_rt != null)
            {
                _rt.Release();
                Destroy(_rt);
                _rt = null;
            }
        }

        private void OnDestroy() => ReleaseCaptureTargets();

        private void Shoot(string path)
        {
            EnsureCaptureTargets();

            RenderTexture prev = RenderTexture.active;

            _camera.targetTexture = _rt;
            _camera.Render();

            RenderTexture.active = _rt;

            _readback.ReadPixels(new Rect(0, 0, _shotWidth, _shotHeight), 0, 0);
            _readback.Apply(false);

            RenderTexture.active = prev;
            _camera.targetTexture = null;

            File.WriteAllBytes(path, _readback.EncodeToPNG());
        }


        private void Finish()
        {
            StringBuilder sb = new StringBuilder();

            sb.Append(_failures == 0 ? "PASS " : "FAIL ");
            sb.Append(_failures == 0
                ? "every fixture room reads back as the shape it was built to be."
                : _failures + " check(s) failed.");
            sb.Append('\n');

            for (int i = 0; i < _report.Count; i++)
                sb.Append(_report[i]).Append('\n');

            File.WriteAllText(_resultPath, sb.ToString());

            Debug.Log(sb.ToString());

            Application.Quit(_failures == 0 ? 0 : 1);
        }
    }
}
