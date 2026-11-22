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
using UnityEngine;
using UnityEngine.Networking;

namespace GPhys.Types
{
    internal sealed class ImageDownloadQueue
    {
        private const double RequestInterval = .45;
        private readonly Queue<Request> queue = new();
        private readonly Dictionary<(string Url, int MaxDimension), Request> pending = new();
        private readonly Dictionary<(string Url, int MaxDimension), Texture2D> cache = new();
        private bool running;
        private double nextRequestAt;

        private sealed class Request
        {
            internal Uri Uri;
            internal (string Url, int MaxDimension) Key;
            internal int MaxRetries;
            internal readonly List<Action<Texture2D>> Callbacks = new();
            internal Texture2D Texture;
        }

        internal void Enqueue(MonoBehaviour owner, string url, Action<Texture2D> callback, int maxRetries, int maxDimension = 0)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                Notify(callback, null);
                return;
            }

            var key = (uri.AbsoluteUri, maxDimension);
            if (cache.TryGetValue(key, out var texture) && texture != null)
            {
                Notify(callback, texture);
                return;
            }

            if (!pending.TryGetValue(key, out var request))
            {
                request = new Request { Uri = uri, Key = key };
                pending.Add(key, request);
                queue.Enqueue(request);
            }
            request.MaxRetries = Math.Max(request.MaxRetries, maxRetries);
            if (callback != null) request.Callbacks.Add(callback);
            if (running) return;

            running = true;
            owner.StartCoroutine(ProcessQueue());
        }

        private IEnumerator ProcessQueue()
        {
            try
            {
                while (queue.Count > 0)
                {
                    var item = queue.Dequeue();
                    yield return DownloadImage(item);
                    pending.Remove(item.Key);
                    if (item.Texture != null) cache[item.Key] = item.Texture;
                    foreach (var callback in item.Callbacks)
                        Notify(callback, item.Texture);
                }
            }
            finally
            {
                running = false;
            }
        }

        private IEnumerator DownloadImage(Request item)
        {
            for (int attempt = 0; ; attempt++)
            {
                double delay;
                while ((delay = nextRequestAt - Time.realtimeSinceStartupAsDouble) > 0)
                    yield return new WaitForSecondsRealtime((float)Math.Min(delay, 60));

                using var request = UnityWebRequestTexture.GetTexture(item.Uri, nonReadable: item.Key.MaxDimension > 0);
                request.timeout = 15;
                UnityWebRequestAsyncOperation operation = null;
                try
                {
                    operation = request.SendWebRequest();
                }
                catch (InvalidOperationException error)
                {
                    Debug.LogWarning($"Could not start image download {item.Uri}: {error.Message}");
                }
                if (operation == null) yield break;
                yield return operation;

                double completedAt = Time.realtimeSinceStartupAsDouble;
                nextRequestAt = completedAt + RequestInterval;
                if (request.result == UnityWebRequest.Result.Success)
                {
                    item.Texture = DownloadHandlerTexture.GetContent(request);
                    if (item.Texture != null)
                    {
                        item.Texture = LimitSize(item.Texture, item.Key.MaxDimension);
                        yield break;
                    }
                }

                long status = request.responseCode;
                double backoff = Math.Pow(2, Math.Min(attempt, 5));
                if (status == 429 || status == 503)
                {
                    // A server cooldown applies to subsequent items even after this item runs out of retries.
                    double fallback = status == 429 ? Math.Max(5, backoff) : backoff;
                    nextRequestAt = completedAt + Math.Max(RequestInterval, RetryAfter(request) ?? fallback);
                }

                bool retryable = request.result == UnityWebRequest.Result.ConnectionError ||
                    status == 408 || status == 429 || status >= 500 && status < 600;
                if (!retryable || attempt >= item.MaxRetries)
                {
                    Debug.LogWarning($"Image download failed for {item.Uri} (HTTP {status}): {request.error ?? "No image data"}");
                    yield break;
                }
                if (status != 429 && status != 503)
                    nextRequestAt = completedAt + backoff;
            }
        }

        private static Texture2D LimitSize(Texture2D source, int maxDimension)
        {
            int longest = Math.Max(source.width, source.height);
            if (maxDimension <= 0 || longest <= maxDimension) return source;

            float scale = (float)maxDimension / longest;
            int width = Mathf.Max(1, Mathf.RoundToInt(source.width * scale));
            int height = Mathf.Max(1, Mathf.RoundToInt(source.height * scale));
            var previous = RenderTexture.active;
            bool previousSrgbWrite = GL.sRGBWrite;
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var thumbnail = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear && target.sRGB;
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                thumbnail.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                thumbnail.Apply(false, true);
            }
            catch (UnityException error)
            {
                Debug.LogWarning($"Could not resize the downloaded icon: {error.Message}");
                UnityEngine.Object.Destroy(thumbnail);
                return source;
            }
            finally
            {
                GL.sRGBWrite = previousSrgbWrite;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
            UnityEngine.Object.Destroy(source);
            return thumbnail;
        }

        private static double? RetryAfter(UnityWebRequest request)
        {
            string value = request.GetResponseHeader("Retry-After");
            if (long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out long seconds))
                return seconds;
            if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var until))
                return Math.Max(0, (until - DateTimeOffset.UtcNow).TotalSeconds);
            return null;
        }

        private static void Notify(Action<Texture2D> callback, Texture2D texture)
        {
            try
            {
                callback?.Invoke(texture);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }
    }
}
