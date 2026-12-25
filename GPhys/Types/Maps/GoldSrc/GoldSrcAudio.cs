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
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcAudio : MonoBehaviour
    {
        private static readonly string[] TrackNames =
        {
            "", "", "Adrenaline Horror", "Vague Voices", "Klaxon Beat", "Space Ocean", "Cavern Ambience", "Apprehensive",
            "Bass String", "Hurricane Strings", "Diabolical Adrenaline Guitar", "Valve Theme [Extended]", "Nepal Monastery",
            "Alien Shock", "Sirens In The Distance", "Nuclear Mission Jam", "Scared Confused Short", "Drums & Riffs",
            "Hard Technology Rock", "Steam In The Pipes", "Electric Guitar Ambience", "Dimensionless Deepness",
            "Military Precision", "Jungle Drums", "Traveling Through Limbo", "Credits Closing Theme", "Threatening Short",
            "Dark Piano Short", "Sharp Fear Short"
        };
        private static readonly string[] TrackFiles =
        {
            "", "", "Half-Life01", "Prospero01", "Half-Life12", "Half-Life07", "Half-Life10", "Suspense01", "Suspense03",
            "Half-Life09", "Half-Life02", "Half-Life13", "Half-Life04", "Half-Life15", "Half-Life14", "Half-Life16",
            "Suspense02", "Half-Life03", "Half-Life08", "Prospero02", "Half-Life05", "Prospero04", "Half-Life11",
            "Half-Life06", "Prospero03", "Half-Life17", "Prospero05", "Suspense05", "Suspense07"
        };
        private static readonly string[] PlatformMove =
            { "", "bigmove1", "bigmove2", "elevmove1", "elevmove2", "elevmove3", "freightmove1", "freightmove2", "heavymove1", "rackmove1", "railmove1", "squeekmove1", "talkmove1", "talkmove2" };
        private static readonly string[] PlatformStop =
            { "", "bigstop1", "bigstop2", "freightstop1", "heavystop2", "rackstop1", "railstop1", "squeekstop1", "talkstop1" };
        private static readonly string[] AnnouncementGroups =
            { "", "C1A0_", "C1A1_", "C1A2_", "C1A3_", "C1A4_", "C2A1_", "C2A2_", "C2A3_", "C2A4_", "C2A5_", "C3A1_", "C3A2_" };
        private readonly Dictionary<string, Task<AudioClip>> clips = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> sentences = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<GameObject, AudioSource> loops = new();
        private readonly Dictionary<Transform, (AudioSource Source, object Owner)> speech = new();
        private string[] directories;
        private AudioSource music;
        private int namedMusicIndex = -1;
        private int musicVersion;
        private int pendingTrack;
        private AudioClip adoptedClip, carriedClip;

        internal static string TrackTitle(int track) => track >= 2 && track < TrackNames.Length ? TrackNames[track] : string.Empty;

        internal static string Announcement(MapEntity entity)
        {
            int preset = (int)entity.Number("preset");
            return preset > 0 && preset < AnnouncementGroups.Length ? AnnouncementGroups[preset] : entity.Get("message");
        }

        internal void Initialize(string[] gameDirectories, Dictionary<string, string> definitions)
        {
            directories = gameDirectories;
            foreach (var item in definitions) sentences.Add(item.Key, item.Value);
        }

        internal static Dictionary<string, string> ReadSentences(string[] gameDirectories)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var dir in gameDirectories)
            {
                string definition = Path.Combine(dir, "sound", "sentences.txt");
                if (!File.Exists(definition)) continue;
                foreach (string raw in File.ReadLines(definition))
                {
                    string line = raw.Split(new[] { "//" }, 2, StringSplitOptions.None)[0].Trim();
                    int split = line.IndexOfAny(new[] { ' ', '\t' });
                    if (split > 0) result.TryAdd(line.Substring(0, split), line.Substring(split).Trim());
                }
            }
            return result;
        }

        internal string[] SentenceWords(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return Array.Empty<string>();
            if (name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) return new[] { name };
            string key = name.TrimStart('!');
            if (!sentences.TryGetValue(key, out string line))
            {
                var group = sentences.Where(entry => entry.Key.StartsWith(key, StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(entry.Key.Substring(key.Length), out _)).ToArray();
                if (group.Length == 0) return Array.Empty<string>();
                line = group[UnityEngine.Random.Range(0, group.Length)].Value;
            }
            int slash = line.IndexOf('/');
            string folder = slash < 0 ? "vox/" : line.Substring(0, slash + 1);
            string words = Regex.Replace(slash < 0 ? line : line.Substring(slash + 1), @"\([^)]*\)", "");
            return words.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)
                .Select(word => word.Trim(',', '.')).Where(word => word.Length > 0)
                .Select(word => (word.Contains('/') ? word : folder + word) + ".wav").ToArray();
        }

        internal Task<AudioClip> GetSound(string name) => LoadCached(Resolve("sound", name), AudioType.WAV);

        private string Resolve(string folder, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string relative = name.Trim().Replace('\\', '/');
            if (relative.StartsWith('/') || relative.Contains(':') || relative.Split('/').Any(segment => segment == ".."))
                return null;
            foreach (string directory in directories)
            {
                string path = Path.Combine(directory, folder, relative);
                if (File.Exists(path)) return path;
            }
            return null;
        }

        private Task<AudioClip> LoadCached(string path, AudioType type)
        {
            if (path == null) return Task.FromResult<AudioClip>(null);
            if (!clips.TryGetValue(path, out var task)) clips.Add(path, task = LoadClip(path, type));
            return task;
        }

        private async Task<AudioClip> LoadClip(string path, AudioType type)
        {
            using var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.GetFullPath(path)).AbsoluteUri, type);
            try { await Awaitable.FromAsyncOperation(request.SendWebRequest()); }
            catch (InvalidOperationException error)
            {
                Log.Warn($"[GoldSrc] Could not load '{Path.GetFileName(path)}': {error.Message}");
                return null;
            }
            if (request.result != UnityWebRequest.Result.Success)
            {
                Log.Warn($"[GoldSrc] Could not load '{Path.GetFileName(path)}': {request.error}");
                return null;
            }
            var clip = DownloadHandlerAudioClip.GetContent(request);
            if (!clip) return null;
            if (!this) { Destroy(clip); return null; }
            clip.name = Path.GetFileNameWithoutExtension(path);
            return clip;
        }

        internal void PlayOneShot(string name, Vector3 position, float volume = .8f, float range = 24f)
        {
            if (!string.IsNullOrWhiteSpace(name)) StartCoroutine(OneShot(name, position, volume, range));
        }

        private IEnumerator OneShot(string name, Vector3 position, float volume, float range)
        {
            var loading = GetSound(name);
            while (!loading.IsCompleted) yield return null;
            if (!loading.IsCompletedSuccessfully || !loading.Result) yield break;
            var source = NewSource(position, volume, range);
            source.clip = loading.Result;
            source.Play();
            Destroy(source.gameObject, source.clip.length + .1f);
        }

        internal IEnumerator PlaySentence(string name, Transform speaker, float volume, float range, object owner = null)
        {
            var words = SentenceWords(name);
            var tasks = words.Select(GetSound).ToArray();
            if (tasks.Length == 0 || !speaker) yield break;
            StopSentence(speaker);
            var source = NewSource(speaker.position, volume, range);
            source.transform.SetParent(speaker, true);
            speech[speaker] = (source, owner);
            speaker.GetComponent<GPhys.Types.Objects.TalkMonster>()?.StartScriptedVoice(source);
            foreach (var task in tasks)
            {
                while (!task.IsCompleted && source) yield return null;
                if (!source || !IsCurrentSentence()) break;
                if (!task.IsCompletedSuccessfully || !task.Result) continue;
                source.clip = task.Result;
                source.Play();
                yield return new WaitForSecondsRealtime(source.clip.length);
            }
            if (IsCurrentSentence()) StopSentence(speaker);

            bool IsCurrentSentence() => speech.TryGetValue(speaker, out var active) && ReferenceEquals(active.Source, source);
        }

        internal void StopSentence(Transform speaker, object owner = null)
        {
            if (!speech.TryGetValue(speaker, out var line) || owner != null && !ReferenceEquals(line.Owner, owner)) return;
            speech.Remove(speaker);
            if (speaker) speaker.GetComponent<GPhys.Types.Objects.TalkMonster>()?.StopScriptedVoice(line.Source);
            if (!line.Source) return;
            line.Source.Stop();
            Destroy(line.Source.gameObject);
        }

        internal void Loop(GameObject actor, string name, float volume = .8f, float range = 25f)
        {
            StopLoop(actor);
            if (!actor || string.IsNullOrWhiteSpace(name)) return;
            var source = NewSource(actor.transform.position, volume, range);
            source.transform.SetParent(actor.transform, true);
            source.loop = true;
            loops[actor] = source;
            StartCoroutine(StartLoop(source, GetSound(name)));
        }

        private static IEnumerator StartLoop(AudioSource source, Task<AudioClip> loading)
        {
            while (source && !loading.IsCompleted) yield return null;
            if (!source || !loading.IsCompletedSuccessfully || !loading.Result) yield break;
            source.clip = loading.Result;
            source.Play();
        }

        internal void StopLoop(GameObject actor)
        {
            if (actor && loops.Remove(actor, out var source) && source)
            {
                source.Stop();
                Destroy(source.gameObject);
            }
        }

        internal void PlayTrack(int track)
        {
            if (track == 0 || track == 1) return;
            if (music) music.Stop();
            int version = ++musicVersion;
            pendingTrack = 0;
            if (track == -1)
            {
                StopNamedTrack();
                return;
            }
            string title = TrackTitle(track);
            if (title.Length == 0) return;
            if (MusicPlayer.TryPlayMusicByName(title))
            {
                namedMusicIndex = MusicPlayer.CurrentIndex;
                return;
            }
            StopNamedTrack();
            pendingTrack = track;
            StartCoroutine(PlayLocalTrack(track, title, version));
        }

        internal void DetachMusic(GoldSrcCampaign campaign)
        {
            campaign.MusicIndex = namedMusicIndex;
            namedMusicIndex = -1;
            campaign.PendingTrack = pendingTrack;
            ++musicVersion;
            if (!music || !music.isPlaying || !music.clip) return;
            campaign.MusicSource = music;
            carriedClip = music.clip;
            music.transform.SetParent(null, true);
            DontDestroyOnLoad(music.gameObject);
            music = null;
        }

        internal void AttachMusic(GoldSrcCampaign campaign)
        {
            namedMusicIndex = campaign.MusicIndex;
            campaign.MusicIndex = -1;
            int track = campaign.PendingTrack;
            campaign.PendingTrack = 0;
            if (track != 0) PlayTrack(track);
            if (!campaign.MusicSource) return;
            music = campaign.MusicSource;
            campaign.MusicSource = null;
            adoptedClip = music.clip;
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(music.gameObject, gameObject.scene);
            music.transform.SetParent(transform, true);
        }

        private IEnumerator PlayLocalTrack(int track, string title, int version)
        {
            var loading = LoadCached(Resolve("media", TrackFiles[track] + ".mp3"), AudioType.MPEG);
            while (!loading.IsCompleted) yield return null;
            if (version != musicVersion) yield break;
            pendingTrack = 0;
            if (!loading.IsCompletedSuccessfully || !loading.Result) yield break;
            if (!music) music = NewSource(Vector3.zero, 1f, 0f);
            music.clip = loading.Result;
            music.clip.name = title;
            music.Play();
        }

        private AudioSource NewSource(Vector3 position, float volume, float range)
        {
            var obj = new GameObject("GoldSrc audio");
            obj.transform.SetParent(transform, false);
            obj.transform.position = position;
            var source = obj.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = range > 0f ? 1f : 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = Mathf.Max(1f, range);
            source.volume = Mathf.Clamp01(volume);
            source.dopplerLevel = 0f;
            return source;
        }

        internal static (string Move, string Stop) MoverSounds(MapEntity entity)
        {
            int tone = (int)entity.Number("sounds");
            int move = (int)entity.Number("movesnd"), stop = (int)entity.Number("stopsnd");
            string kind = entity.ClassName;
            if (kind is "func_door" or "func_door_rotating" or "func_water" or "momentary_door")
                return (Numbered("doors/doormove", move, 10), Numbered("doors/doorstop", stop, 8));
            if (kind is "func_plat" or "func_platrot" or "func_trackchange" or "func_trackautochange")
                return (Indexed("plats/", PlatformMove, move), Indexed("plats/", PlatformStop, stop));
            if (kind is "func_tracktrain" or "func_vehicle")
                return (tone is 5 or 6 ? $"plats/ttrain{tone + 1}.wav" : Numbered("plats/ttrain", tone, 4), tone > 0 ? "plats/ttrain_brake1.wav" : null);
            if (kind is "func_train" or "func_guntarget")
                return tone switch { 1 => ("plats/train1.wav", "plats/train2.wav"), 2 => ("plats/platmove1.wav", "plats/platstop1.wav"), _ => (null, null) };
            if (kind == "func_rotating") return (tone > 0 ? Numbered("fans/fan", tone, 5) : entity.Get("message"), null);
            return (null, null);
        }

        internal static string ButtonSound(int index) => index switch
        {
            12 => "buttons/latchlocked1.wav", 13 => "buttons/latchunlocked1.wav", 14 => "buttons/lightswitch2.wav",
            >= 21 and <= 25 => $"buttons/lever{index - 20}.wav",
            _ => Numbered("buttons/button", index, 11)
        };

        private static string Numbered(string prefix, int index, int max) => index > 0 && index <= max ? $"{prefix}{index}.wav" : null;
        private static string Indexed(string prefix, string[] names, int index) => index > 0 && index < names.Length ? prefix + names[index] + ".wav" : null;
        private void StopNamedTrack()
        {
            if (namedMusicIndex >= 0 && MusicPlayer.CurrentIndex == namedMusicIndex) MusicPlayer.StopMusic();
            namedMusicIndex = -1;
        }

        private void OnDestroy()
        {
            foreach (var speaker in speech.Keys.ToArray()) StopSentence(speaker);
            StopNamedTrack();
            if (adoptedClip && adoptedClip != carriedClip) Destroy(adoptedClip);
            foreach (var task in clips.Values)
                if (task.IsCompletedSuccessfully && task.Result && task.Result != carriedClip) Destroy(task.Result);
        }
    }
}
