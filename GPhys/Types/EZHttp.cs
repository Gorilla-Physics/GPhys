// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GPhys.Types
{
    /// <summary>
    /// Written for GPhys, but is available for everyone to use.
    /// </summary>
    public sealed class EZHttp : Singleton<EZHttp>
    {
        public enum Method
        {
            GET,
            POST,
            PUT,
            DELETE
        }

        public enum BodyType
        {
            Json,
            Form,
            Text
        }

        public readonly struct Response
        {
            public readonly int StatusCode;
            public readonly string Body;
            public readonly IReadOnlyDictionary<string, string> Headers;
            public bool IsSuccess => StatusCode >= 200 && StatusCode < 300;

            internal Response(int status, string body, Dictionary<string, string> headers)
            {
                StatusCode = status;
                Body = body;
                Headers = headers;
            }
        }

        private static readonly HttpClient Client = new HttpClient();

        public Task<Response> GetAsync(string url, Dictionary<string, string> headers = null)
            => SendAsync(url, Method.GET, null, BodyType.Json, headers);

        public Task<Response> PostJsonAsync(string url, string json, Dictionary<string, string> headers = null)
            => SendAsync(url, Method.POST, json, BodyType.Json, headers);

        public Task<Response> PutJsonAsync(string url, string json, Dictionary<string, string> headers = null)
            => SendAsync(url, Method.PUT, json, BodyType.Json, headers);

        public Task<Response> DeleteAsync(string url, Dictionary<string, string> headers = null)
            => SendAsync(url, Method.DELETE, null, BodyType.Json, headers);

        public Response Get(string url, Dictionary<string, string> headers = null)
            => GetAsync(url, headers).GetAwaiter().GetResult();

        public Response PostJson(string url, string json, Dictionary<string, string> headers = null)
            => PostJsonAsync(url, json, headers).GetAwaiter().GetResult();

        public async Task<Response> SendAsync(
            string url,
            Method method,
            string body = null,
            BodyType bodyType = BodyType.Json,
            Dictionary<string, string> headers = null,
            CancellationToken token = default)
        {
            using var request = new HttpRequestMessage(ToNetMethod(method), url);

            if (headers != null)
            {
                foreach (var h in headers)
                    request.Headers.TryAddWithoutValidation(h.Key, h.Value);
            }

            if (body != null && method != Method.GET)
            {
                request.Content = new StringContent(
                    body,
                    Encoding.UTF8,
                    ToContentType(bodyType));
            }

            using var response = await Client.SendAsync(request, token).ConfigureAwait(false);
            var responseBody = response.Content == null
                ? string.Empty
                : await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            var responseHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var h in response.Headers)
                responseHeaders[h.Key] = string.Join(",", h.Value);

            if (response.Content != null)
            {
                foreach (var h in response.Content.Headers)
                    responseHeaders[h.Key] = string.Join(",", h.Value);
            }

            return new Response((int)response.StatusCode, responseBody, responseHeaders);
        }

        private static System.Net.Http.HttpMethod ToNetMethod(Method method)
        {
            return method switch
            {
                Method.GET => System.Net.Http.HttpMethod.Get,
                Method.POST => System.Net.Http.HttpMethod.Post,
                Method.PUT => System.Net.Http.HttpMethod.Put,
                Method.DELETE => System.Net.Http.HttpMethod.Delete,
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        private static string ToContentType(BodyType type)
        {
            return type switch
            {
                BodyType.Json => "application/json",
                BodyType.Form => "application/x-www-form-urlencoded",
                BodyType.Text => "text/plain",
                _ => "application/octet-stream"
            };
        }
    }
}
