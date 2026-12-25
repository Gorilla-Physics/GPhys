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
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;

namespace GPhys
{
    public partial class Plugin
    {
        private static AudioType GetAudioTypeFromPath(string path)
        {
            string ext = Path.GetExtension(path)?.ToLowerInvariant();
            switch (ext)
            {
                case ".wav": return AudioType.WAV;
                case ".mp3": return AudioType.MPEG;
                case ".ogg": return AudioType.OGGVORBIS;
                case ".aiff": return AudioType.AIFF;
                case ".mod": return AudioType.MOD;
                case ".it": return AudioType.IT;
                case ".xm": return AudioType.XM;
                case ".s3m": return AudioType.S3M;
                default: return AudioType.UNKNOWN;
            }
        }
        private static AudioClip LoadAudio(string path, string botName, string tag)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                Log.Error($"[Nextbot] Missing audio file ({tag}) for bot '{botName}': '{path}'");
                return null;
            }

            AudioType audioType = GetAudioTypeFromPath(path);

            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    string uri = ToFileUri(path);
                    using (UnityWebRequest uwr = UnityWebRequestMultimedia.GetAudioClip(uri, audioType))
                    {
                        var dh = (DownloadHandlerAudioClip)uwr.downloadHandler;
                        dh.streamAudio = false;
                        dh.compressed = false;

                        var op = uwr.SendWebRequest();
                        float timeoutSec = 10f;
                        float elapsed = 0f;

                        while (!op.isDone && elapsed < timeoutSec)
                        {
                            Thread.Sleep(20);
                            elapsed += 0.02f;
                        }

                        if (!op.isDone)
                        {
                            uwr.Abort();
                            Log.Error($"[Nextbot] Timeout loading '{path}' ({tag}) for bot '{botName}'.");
                            Thread.Sleep(100);
                            continue;
                        }

#if UNITY_2020_1_OR_NEWER
                if (uwr.result != UnityWebRequest.Result.Success)
#else
                        if (uwr.isNetworkError || uwr.isHttpError)
#endif
                        {
                            Log.Error($"[Nextbot] UnityWebRequest failed '{path}' ({tag}) type={audioType}: {uwr.error}");
                            Thread.Sleep(100);
                            continue;
                        }

                        AudioClip clip = DownloadHandlerAudioClip.GetContent(uwr);
                        if (clip == null)
                        {
                            Log.Error($"[Nextbot] GetContent returned null '{path}' ({tag}) type={audioType}");
                            Thread.Sleep(100);
                            continue;
                        }

                        if (clip.samples <= 0 || clip.channels <= 0 || clip.frequency <= 0)
                        {
                            Log.Error(
                                $"[Nextbot] Invalid clip data '{path}' ({tag}) " +
                                $"samples={clip.samples} channels={clip.channels} freq={clip.frequency}"
                            );
                            UnityEngine.Object.Destroy(clip);
                            Thread.Sleep(100);
                            continue;
                        }

                        clip.name = $"{botName}_{tag}";
                        return clip;
                    }
                }
                catch (Exception e)
                {
                    Log.Error($"[Nextbot] Exception loading '{path}' ({tag}) for bot '{botName}': {e}");
                    Thread.Sleep(100);
                }
            }

            return null;
        }
        private static string ToFileUri(string path)
        {
            return new Uri(path).AbsoluteUri;
        }
    }
}