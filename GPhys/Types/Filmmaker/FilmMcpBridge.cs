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
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace GPhys.Types.Filmmaker
{
    internal sealed class FilmMcpBridge
    {
        private readonly string folder;
        private float nextPoll;

        internal FilmMcpBridge(string folder) => this.folder = folder;

        internal void Poll(FilmmakerController editor)
        {
            if (Time.realtimeSinceStartup < nextPoll) return;
            nextPoll = Time.realtimeSinceStartup + 0.1f;
            if (!Directory.Exists(folder)) return;
            try
            {
                foreach (string path in Directory.EnumerateFiles(folder, "*.request"))
                {
                    if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out _)) continue;
                    string reply = Path.ChangeExtension(path, "reply");
                    string active = Path.ChangeExtension(path, "active");
                    File.Move(path, active);
                    object response;
                    try
                    {
                        if (new FileInfo(active).Length > 65536) throw new ArgumentException("Request too large.");
                        var request = JObject.Parse(File.ReadAllText(active));
                        if ((long?)request["expires"] is not long expiry || expiry <= DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
                            continue;
                        response = new { result = Execute(editor, request) };
                    }
                    catch (Exception e) { response = new { error = e.Message }; }
                    finally { File.Delete(active); }
                    File.WriteAllText(reply + ".tmp", JsonConvert.SerializeObject(response));
                    File.Move(reply + ".tmp", reply);
                    break;
                }
            }
            catch (Exception e)
            {
                Log.Warn("[GPhys Filmmaker] MCP request failed: " + e.Message);
                nextPoll = Time.realtimeSinceStartup + 2f;
            }
        }

        internal static object Execute(FilmmakerController editor, JObject request)
        {
            string Text(string key)
            {
                var token = request[key];
                string value = token?.Type == JTokenType.String ? (string)token : null;
                if (string.IsNullOrWhiteSpace(value) || value.Length > 2048)
                    throw new ArgumentException("Invalid " + key);
                return value;
            }

            float Number(string key, float min = 0, float max = 86400)
            {
                var token = request[key];
                if (token?.Type != JTokenType.Integer && token?.Type != JTokenType.Float)
                    throw new ArgumentException("Expected number for " + key);
                float value = (float)token;
                if (!(value >= min && value <= max)) throw new ArgumentException("Out of range: " + key);
                return value;
            }

            var p = editor.Project;
            object Status() => new
            {
                mode = editor.Mode.ToString(), editor.Project.name, editor.Project.duration, editor.Project.render.fps, editor.Playhead, editor.Playing,
                editor.Dirty, editor.CanUndo, editor.CanRedo, editor.LastMessage, editor.ProjectFolder,
                progress = editor.Export?.Progress, output = editor.Export?.OutputPath
            };

            string command = Text("command");
            if (command == "status") return Status();
            if (command == "open" && editor.Mode == FilmMode.Closed) editor.Open();
            if (editor.Mode != FilmMode.Editor) throw new InvalidOperationException("Editor unavailable: " + editor.Mode);
            switch (command)
            {
                case "open": return Status();
                case "timeline":
                    return new
                    {
                        cameras = p.cameras.Select(c => new { c.id, c.name }),
                        shots = p.shots.Select(s => new { s.id, s.name, s.cameraId, s.start, s.duration }),
                        titles = p.titles.Select(t => new { t.id, t.text, t.start, t.duration }),
                        clips = p.clips.Select(c => new { c.id, c.name, c.recordingId, c.start, c.trimIn, c.trimOut, c.speed }),
                        recordings = p.recordings.Select(r => new { r.id, r.name, r.duration })
                    };
                case "seek":
                    float time = Number("time", 0, p.duration);
                    editor.SetPlaying(false);
                    editor.Seek(time);
                    editor.Evaluate();
                    return Status();
                case "play": editor.SetPlaying(true); return Status();
                case "pause": editor.SetPlaying(false); return Status();
                case "undo":
                    if (!editor.CanUndo) throw new InvalidOperationException("Nothing to undo.");
                    editor.Undo();
                    return Status();
                case "redo":
                    if (!editor.CanRedo) throw new InvalidOperationException("Nothing to redo.");
                    editor.Redo();
                    return Status();
                case "save":
                    if (!editor.SaveProject()) throw new InvalidOperationException(editor.LastMessage);
                    return Status();
                case "still":
                    string path = editor.RenderStill() ?? throw new InvalidOperationException(editor.LastMessage);
                    return new { path };
                case "export":
                    editor.StartExport();
                    if (editor.Mode != FilmMode.Exporting) throw new InvalidOperationException(editor.LastMessage);
                    return Status();
                case "camera":
                    string name = Text("name");
                    var camera = editor.AddCameraFromView();
                    camera.name = name;
                    editor.AfterStructureChange();
                    return new { camera.id, camera.name };
                case "key":
                    var target = p.FindCamera(Text("cameraId")) ?? throw new ArgumentException("Unknown camera.");
                    float at = Number("time");
                    var position = new Vector3(Number("x", -100000, 100000), Number("y", -100000, 100000), Number("z", -100000, 100000));
                    var rotation = Quaternion.Euler(Number("pitch", -360, 360), Number("yaw", -360, 360), Number("roll", -360, 360));
                    float fov = Number("fov", 1, 179);
                    editor.RecordUndo("Key Camera");
                    target.position.SetKey(at, position);
                    target.rotation.SetKey(at, rotation);
                    target.fov.SetKey(at, fov);
                    p.duration = Mathf.Max(p.duration, at);
                    editor.Evaluate();
                    return new { target.id, time = at };
                case "shot":
                case "title":
                    float start = Number("start");
                    float duration = Number("duration", 0.01f);
                    string id;
                    if (command == "shot")
                    {
                        string cameraId = Text("cameraId");
                        if (p.FindCamera(cameraId) == null) throw new ArgumentException("Unknown camera.");
                        id = editor.AddShot(cameraId, start, duration).id;
                    }
                    else
                    {
                        string text = Text("text");
                        var title = editor.AddTitle();
                        title.text = text;
                        title.start = start;
                        title.duration = duration;
                        id = title.id;
                    }
                    p.duration = Mathf.Max(p.duration, start + duration);
                    editor.AfterStructureChange();
                    return new { id, start, duration };
                default: throw new ArgumentException("Unknown Filmmaker command.");
            }
        }
    }
}
