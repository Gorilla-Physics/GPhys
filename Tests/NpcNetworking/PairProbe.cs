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
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using GPhys.Abstracts;
using GPhys.Types.Objects;
using GPhys.Types.Studio;
using GPhys.Types.Filmmaker;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        static GNPC subject;
        static string testId;
        static bool installed;

        static void LoadTestAssets()
        {
            if (installed) return;
            installed = true;
            var path = Environment.GetEnvironmentVariable("GPHYS_PAIR_ZOMBIE_ASSETS");
            if (string.IsNullOrEmpty(path)) return;
            var bytes = StudioAssets.Bytes;
            var texture = StudioAssets.Texture;
            StudioAssets.Bytes = name =>
            {
                string file = Path.Combine(path, name.EndsWith("Face") ? "Faces" : "", name + ".bytes");
                return bytes(name) ?? (File.Exists(file) ? File.ReadAllBytes(file) : null);
            };
            StudioAssets.Texture = name =>
            {
                var found = texture(name);
                string file = Path.Combine(path, "Textures", name + ".png");
                if (found || !File.Exists(file)) return found;
                var image = new Texture2D(2,2) { name = name };
                image.LoadImage(File.ReadAllBytes(file));
                return image;
            };
        }
        static FilmRecorder recorder;
        static FilmGPhysHost host;
        static int frame;
        static Ragdoll Doll() => Object.FindObjectsByType<Ragdoll>(FindObjectsSortMode.None).FirstOrDefault(d => d.gameObject.activeInHierarchy);

        static JObject State(GameObject root)
        {
            var result = new JObject();
            if (!root) return result;
            var skins = new JArray();
            var flex = new JObject();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || renderer is ParticleSystemRenderer) continue;
                if (renderer is SkinnedMeshRenderer sk && sk.sharedMesh)
                {
                    skins.Add(sk.name + "/" + sk.sharedMesh.name.Replace("(Clone)", ""));
                    for (int i = 0; i < sk.sharedMesh.blendShapeCount; i++)
                    {
                        float value = sk.GetBlendShapeWeight(i);
                        if (Math.Abs(value) > .05f) flex[sk.name + "/" + i] = Math.Round(value, 2);
                    }
                }
                else skins.Add(renderer.name);
            }
            result["skins"] = skins;
            result["flex"] = flex;
            var bones = new JObject();
            foreach (var b in root.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(s => s.bones).Where(b => b).Distinct())
            {
                var q = b.localRotation;
                var v = root.transform.InverseTransformPoint(b.position);
                bones[b.name] = new JArray(q.x,q.y,q.z,q.w,v.x,v.y,v.z);
            }
            result["bones"] = bones;
            return result;
        }

        internal static JObject Pair(string[] p)
        {
            var o = new JObject { ["ok"] = true };
            switch (p[1])
            {
                case "spawn":
                    LoadTestAssets();
                    Time.timeScale = 1;
                    GNPC.globalDisableThinking = true;
                    bool replica = p[3] == "remote";
                    GameObject Spawn() => Plugin.Instance.SpawnObjectWithName(p[2], new Vector3(3,p[2]=="Barnacle_P"?4:0,4),Quaternion.identity,false);
                    var go = replica ? SpawnReplica(Spawn) : Spawn();
                    if (!go) throw new Exception("No prefab " + p[2]);
                    var net = SetObjectOwnership(go,!replica);
                    net.OwnerId = "testowner";
                    testId = p[4];
                    SpawnedObjectAndIDs[go] = testId;
                    if (replica) go.AddComponent<ReplicaBodyGuard>();
                    subject = go.GetComponent<GNPC>();
                    o["name"] = subject.GetType().Name;
                    break;
                case "attack":
                    if (subject is GActor actor)
                    {
                        var a = actor.Body.Animator;
                        string activity = null;
                        if (actor is Metropolice cop)
                        {
                            cop.SetWeaponDrawn(true);
                            activity = cop.CurrentWeapon switch
                            {
                                Metropolice.WeaponType.Smg1 => "ACT_RANGE_ATTACK_SMG1",
                                Metropolice.WeaponType.Stunstick => "ACT_MELEE_ATTACK_SWING",
                                _ => "ACT_RANGE_ATTACK_PISTOL"
                            };
                        }
                        var seq = a.Library.Sequences.FirstOrDefault(s => activity != null && s.activity == activity)
                            ?? a.Library.Sequences.FirstOrDefault(s => s.activity.Contains("RANGE_ATTACK") || s.activity.Contains("MELEE_ATTACK"))
                            ?? a.Library.Sequences.FirstOrDefault(s => s.name.ToLowerInvariant().Contains("shoot") || s.name.ToLowerInvariant().Contains("attack"));
                        if (seq != null) { a.SetSequence(Array.IndexOf(a.Library.Sequences,seq),true); a.Cycle=.4f; o["attack"]=seq.name; }
                        var lip = actor.Body.Lip;
                        lip.Controllers[40]=.85f;
                        lip.Controllers[41]=.9f;
                        lip.Controllers[42]=.9f;
                        lip.Controllers[0]=.7f;
                    }
                    else if (subject is Headcrab || subject is Barnacle)
                    {
                        var method = subject.GetType().GetMethod("SetActivity",BindingFlags.Instance|BindingFlags.NonPublic);
                        method.Invoke(subject,new object[]{subject is Headcrab ? Enum.Parse(method.GetParameters()[0].ParameterType,"RangeAttack1") : "ACT_BARNACLE_BITE_HUMAN"});
                        o["attack"]="requested";
                    }
                    break;
                case "send":
                    var bytes = CaptureNpcPose(subject);
                    if (bytes == null) throw new Exception("No pose");
                    var t = subject.transform;
                    var pos = t.position; var rot = t.rotation;
                    o["packet"] = string.Join(";",subject.name,pos.x,pos.y,pos.z,rot.x,rot.y,rot.z,rot.w,1,subject.CurrentHealth,subject.GetCurrentState(),"",
                        EncodeObservables(new Dictionary<string,object>{{"npcPose",bytes}}));
                    break;
                case "receive":
                    var parts = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(p[2])).Split(';');
                    ApplyObjectUpdate(subject.gameObject,parts,parts.Last());
                    break;
                case "look":
                    var doll = Doll();
                    o["live"] = State(subject ? subject.gameObject : null);
                    o["doll"] = State(doll ? doll.gameObject : null);
                    o["dead"] = !subject || subject.IsDead;
                    if (subject is GActor g && g.Body && g.Body.Animator)
                    {
                        o["sequence"] = g.Body.Animator.Current?.name;
                        o["cycle"] = g.Body.Animator.Cycle;
                        o["face"] = g.Body.FaceKey;
                    }
                    else if(subject && subject.GetComponentInChildren<Animator>() is Animator animator)
                        o["sequence"] = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
                    break;
                case "body":
                    var entries = new List<string>();
                    AppendNpcBodies(entries,"testowner");
                    o["body"]=entries.FirstOrDefault(e=>e.StartsWith("npcbody;"+testId+";"))?.Split(';')[3];
                    break;
                case "follow":
                    ReceiveNpcBody(testId,"testowner",p[2]);
                    break;
                case "kill": subject.SetHealth(0); break;
                case "record":
                    host ??= new FilmGPhysHost();
                    recorder = new FilmRecorder(host,new FilmRecordSettings { sampleRate=20,recordPovCamera=false,recordAudioEvents=false,
                        recordProps=false,recordEffects=false,recordPlayers=false,recordLiveMix=false,recordMicrophone=false,recordVoices=false,scanInterval=.01f });
                    recorder.Filter = obj => (subject && subject.gameObject==obj) || obj.GetComponent<Ragdoll>();
                    frame = 0;
                    recorder.Begin(0,"Pair");
                    break;
                case "tick":
                    recorder.Tick(++frame/20.0,true);
                    var current = Doll();
                    o["live"] = State(subject ? subject.gameObject : null);
                    o["doll"] = State(current ? current.gameObject : null);
                    break;
                case "save":
                    var take = recorder.End(++frame/20.0);
                    var folder = Path.Combine(Application.temporaryCachePath,"Pair",Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(folder);
                    take.recording.id="pair";
                    var reference = new FilmRecordingRef{id="pair",name="Pair"};
                    var lib = new FilmLibrary(host);
                    lib.Add(take);
                    lib.SaveRecording(folder,reference);
                    lib.Clear();
                    lib = new FilmLibrary(host);
                    var loaded = lib.LoadRecording(folder,reference);
                    var movie = new FilmProject();
                    movie.clips.Add(new FilmRecordingClip{id="clip",recordingId="pair"});
                    var play = new FilmPlayback(lib);
                    play.Sync(movie);
                    var tracks = new JArray();
                    foreach (var track in loaded.recording.tracks)
                    {
                        var detail = new JObject{["kind"]=track.kind.ToString(),["label"]=track.label,["start"]=track.startFrame,["end"]=track.endFrame,
                            ["changes"]=track.renderers.Sum(x=>x.blendShapes?.Count??0)};
                        var puppet = play.FindPuppet("clip",track.id);
                        if (puppet!=null)
                        {
                            foreach(int f in new[]{0,1,2,3,4,5,6,7,8,9})
                            {
                                if (!track.Contains(f)) continue;
                                play.Evaluate(movie,f/20f);
                                detail["f"+f] = State(puppet.root);
                            }
                        }
                        tracks.Add(detail);
                    }
                    o["tracks"]=tracks;
                    o["folder"]=folder;
                    play.Destroy(); lib.Clear(); recorder=null;
                    break;
                case "clear":
                    Time.timeScale=1;
                    if (subject) Object.Destroy(subject.gameObject);
                    foreach(var d in Object.FindObjectsByType<Ragdoll>(FindObjectsSortMode.None)) Object.Destroy(d.gameObject);
                    break;
                default: throw new Exception("unknown pair command");
            }
            return o;
        }
    }
}
