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
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using GPhys.Types;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GPhys
{
    internal static class Log
    {
        internal static void Warn(object message) => Debug.LogWarning(message);
        internal static void Exception(Exception error) => Debug.LogException(error);
    }

    internal static class Plugin
    {
        internal sealed class GPhysObject
        {
            public Texture2D Icon;
            public Action<Action<Texture2D>> ReloadIconFunc;
        }
    }
}

public sealed class SpawnIconRegression : MonoBehaviour
{
    public const string Result = "spawn-icon-result.txt";
    private readonly ImageDownloadQueue downloads = new();
    private IconServer server;
    private float originalTimeScale;

    private void Start()
    {
        Application.logMessageReceived += OnLog;
        originalTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        var placeholder = new Texture2D(3, 2);
        placeholder.SetPixels(new[] { Color.blue, Color.green, Color.red, Color.white, Color.clear, Color.black });
        placeholder.Apply();
        server = new IconServer(placeholder.EncodeToPNG());
        var image = new GameObject("Late spawn icon", typeof(RawImage)).GetComponent<RawImage>();
        image.texture = placeholder;
        var spawnable = new GPhys.Plugin.GPhysObject();
        bool firstLoadFinished = false;
        spawnable.ReloadIconFunc = done => Queue("/late", texture =>
        {
            done(texture);
            firstLoadFinished = true;
        }, maxDimension: 2);
        var binding = new SpawnMenuIcon(spawnable, image);
        binding.Refresh();
        binding.Refresh();
        yield return Until(() => firstLoadFinished);
        Require(spawnable.Icon == null && image.texture == placeholder && server.Count("/late") == 1,
            "A missing icon should keep the placeholder and complete one request.");
        float reloadStarted = Time.unscaledTime;

        var finished = new List<string>();
        Texture2D icon = null;
        Queue("/icon%20one.png", texture => { icon = texture; finished.Add("first"); });
        Queue("/icon%20one.png", texture =>
        {
            Require(icon != null && icon == texture && icon.width == 3 && icon.height == 2, "The image or its shared download was invalid.");
            Require(icon.GetPixel(0, 0).b > .95f && icon.GetPixel(1, 1).a < .05f,
                "The full download did not preserve the PNG color and alpha.");
            finished.Add("duplicate");
        });
        Queue("/seconds", texture =>
        {
            Require(texture != null, "A rate-limited request did not retry.");
            finished.Add("retry");
        });
        Queue("/date", texture =>
        {
            Require(texture == null, "A rate-limited request with no retries should fail.");
            finished.Add("limited");
        }, 0);
        Queue("/invalid", texture =>
        {
            Require(texture == null, "A non-image HTTP 200 response produced an icon.");
            finished.Add("invalid");
        });
        Queue("/next", texture =>
        {
            Require(texture != null, "The queue did not advance after the invalid image.");
            finished.Add("next");
        });
        yield return Until(() => finished.Count == 6);
        Require(string.Join(",", finished) == "first,duplicate,retry,limited,invalid,next", "The queue did not complete in order.");
        Require(server.Count("/icon%20one.png") == 1 && server.Count("/seconds") == 2 && server.Count("/date") == 1 &&
            server.Count("/invalid") == 1, "The queue made duplicate requests or retried a permanent failure.");
        var initial = server.Get("/icon%20one.png", 0);
        var seconds = server.Get("/seconds", 0);
        Require((seconds - initial).TotalSeconds >= .70, "Consecutive downloads were not paced.");
        Require((server.Get("/seconds", 1) - seconds).TotalSeconds >= .95, "The worker ignored Retry-After seconds.");
        Require(server.Get("/invalid", 0) >= server.RetryDate.AddMilliseconds(-100),
            "The worker ignored the HTTP date after the last retry.");

        Texture2D cached = null;
        Queue("/icon%20one.png", texture => cached = texture);
        Require(cached == icon && server.Count("/icon%20one.png") == 1, "The completed icon was not cached.");
        downloads.ClearCache();
        Texture2D reloaded = null;
        Queue("/icon%20one.png", texture => reloaded = texture);
        yield return Until(() => reloaded != null);
        Require(reloaded != icon && server.Count("/icon%20one.png") == 2, "Clearing the cache did not download the icon again.");
        binding.Refresh();
        Require(server.Count("/late") == 1 && image.texture == placeholder, "Refreshing a missing icon bypassed its cooldown.");
        yield return Until(() => Time.unscaledTime >= reloadStarted + SpawnMenuIcon.ReloadDelay + .1f, SpawnMenuIcon.ReloadDelay + 2f);
        binding.Refresh();
        yield return Until(() => spawnable.Icon != null);
        Require(server.Count("/late") == 2 && image.texture == spawnable.Icon, "The late icon did not replace its placeholder.");
        Require(spawnable.Icon.width == 2 && spawnable.Icon.height == 1 && !spawnable.Icon.isReadable,
            "The menu did not keep a compact thumbnail with the correct aspect ratio.");

        spawnable.Icon = icon;
        binding.Refresh();
        Require(image.texture == icon, "A newer icon did not replace the current texture.");
        Destroy(image.gameObject);
        yield return null;
        binding.Refresh();

        string[] args = Environment.GetCommandLineArgs();
        int url = Array.IndexOf(args, "-liveSpawnIcon");
        if (url >= 0)
        {
            bool done = false;
            downloads.Enqueue(this, args[url + 1], texture =>
            {
                Require(texture != null && Mathf.Max(texture.width, texture.height) <= 256, "The live spawn icon did not become a thumbnail.");
                Debug.Log($"Live spawn icon thumbnail at {texture.width} by {texture.height}.");
                done = true;
            }, maxRetries: 0, maxDimension: 256);
            yield return Until(() => done, 20f);
        }

        File.WriteAllText(Result, "PASS");
    }

    private void Queue(string path, Action<Texture2D> callback, int retries = 3, int maxDimension = 0) =>
        downloads.Enqueue(this, server.Url + path, callback, retries, maxDimension);

    private static IEnumerator Until(Func<bool> completed, float timeout = 15f)
    {
        float stop = Time.unscaledTime + timeout;
        while (!completed())
        {
            Require(Time.unscaledTime < stop, "The test waited too long for a callback.");
            yield return null;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private void OnLog(string message, string trace, LogType type)
    {
        if (type is LogType.Exception or LogType.Assert && !File.Exists(Result))
            File.WriteAllText(Result, $"FAIL {message}\n{trace}");
    }

    private void OnDestroy()
    {
        Application.logMessageReceived -= OnLog;
        server?.Dispose();
        Time.timeScale = originalTimeScale;
    }

    private sealed class IconServer : IDisposable
    {
        private readonly TcpListener listener = new(IPAddress.Loopback, 0);
        private readonly Dictionary<string, List<DateTimeOffset>> requests = new();
        private readonly byte[] png;
        private volatile bool stopping;
        internal readonly string Url;
        internal DateTimeOffset RetryDate { get; private set; }

        internal IconServer(byte[] png)
        {
            this.png = png;
            listener.Start();
            Url = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}";
            new Thread(Serve) { IsBackground = true }.Start();
        }

        internal int Count(string path)
        {
            lock (requests) return requests.TryGetValue(path, out var hits) ? hits.Count : 0;
        }

        internal DateTimeOffset Get(string path, int index)
        {
            lock (requests) return requests[path][index];
        }

        private void Serve()
        {
            try
            {
                while (true)
                {
                    using var client = listener.AcceptTcpClient();
                    using var stream = client.GetStream();
                    using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, leaveOpen: true);
                    if (reader.ReadLine() is not string requestLine) continue;
                    string path = requestLine.Split(' ')[1];
                    while (reader.ReadLine() is { Length: > 0 }) { }
                    DateTimeOffset now = DateTimeOffset.UtcNow;
                    int count;
                    lock (requests)
                    {
                        if (!requests.TryGetValue(path, out var hits))
                            requests.Add(path, hits = new());
                        hits.Add(now);
                        count = hits.Count;
                    }

                    string status = "200 OK", headers = "";
                    byte[] body = png;
                    if (path == "/late" && count == 1)
                        (status, body) = ("404 Not Found", Array.Empty<byte>());
                    else if (path == "/seconds" && count == 1)
                        (status, headers, body) = ("429 Too Many Requests", "Retry-After: 1\r\n", Array.Empty<byte>());
                    else if (path == "/date")
                    {
                        RetryDate = now.AddSeconds(3);
                        RetryDate = RetryDate.AddTicks(-(RetryDate.Ticks % TimeSpan.TicksPerSecond));
                        (status, headers, body) = ("429 Too Many Requests", $"Retry-After: {RetryDate:R}\r\n", Array.Empty<byte>());
                    }
                    else if (path == "/invalid")
                        (headers, body) = ("Content-Type: text/html\r\n", Encoding.ASCII.GetBytes("<html>Not an image</html>"));
                    if (ReferenceEquals(body, png)) headers = "Content-Type: image/png\r\n";

                    byte[] response = Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Length: {body.Length}\r\nConnection: close\r\n{headers}\r\n");
                    stream.Write(response, 0, response.Length);
                    stream.Write(body, 0, body.Length);
                }
            }
            catch (Exception error) when (stopping && (error is SocketException or ObjectDisposedException))
            {
                // Stopping the listener releases the blocked accept.
            }
        }

        public void Dispose()
        {
            stopping = true;
            listener.Stop();
        }
    }
}

#if UNITY_EDITOR
[UnityEditor.InitializeOnLoad]
public static class SpawnIconRegressionSetup
{
    static SpawnIconRegressionSetup()
    {
        if (UnityEditor.SessionState.GetBool(nameof(SpawnIconRegression), false))
            UnityEditor.EditorApplication.update += Monitor;
    }

    public static void Run()
    {
        UnityEditor.PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
        new GameObject("Spawn icon regression").AddComponent<SpawnIconRegression>();
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, "Assets/SpawnIconRegression.unity");
        UnityEditor.SessionState.SetBool(nameof(SpawnIconRegression), true);
        UnityEditor.EditorApplication.update -= Monitor;
        UnityEditor.EditorApplication.update += Monitor;
        UnityEditor.EditorApplication.EnterPlaymode();
    }

    private static void Monitor()
    {
        if (!UnityEditor.EditorApplication.isPlaying || !File.Exists(SpawnIconRegression.Result)) return;
        UnityEditor.SessionState.SetBool(nameof(SpawnIconRegression), false);
        UnityEditor.EditorApplication.update -= Monitor;
        UnityEditor.EditorApplication.Exit(File.ReadAllText(SpawnIconRegression.Result) == "PASS" ? 0 : 1);
    }
}
#endif
