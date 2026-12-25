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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace GPhys.Types
{
    public class LocalHostLibrary : MonoBehaviour
    {
        [SerializeField] private int _preferredPort = 6274;
        [SerializeField] private int _portRetryAttempts = 10;

        private HttpListener _httpListener;
        private Thread _listenerThread;
        private volatile bool _isRunning = false;
        private int _boundPort = -1;

        private readonly ConcurrentDictionary<string, MethodInfo> _registeredMethods = new ConcurrentDictionary<string, MethodInfo>();
        private readonly ConcurrentDictionary<string, object> _registeredInstances = new ConcurrentDictionary<string, object>();

        public void Init()
        {
            RegisterGPhysMethods();
            StartServer();
        }

        private void OnDestroy()
        {
            StopServer();
        }

        public void StartServer()
        {
            if (_isRunning) return;

            int port = _preferredPort;
            Exception lastError = null;

            for (int attempt = 0; attempt < Math.Max(1, _portRetryAttempts); attempt++)
            {
                try
                {
                    _httpListener = new HttpListener();
                    _httpListener.Prefixes.Add($"http://localhost:{port}/gphys/");
                    _httpListener.Start();
                    _boundPort = port;
                    lastError = null;
                    break;
                }
                catch (Exception ex)
                {
                    lastError = ex;
                    _httpListener = null;
                    port++;        
                }
            }

            if (lastError != null)
            {
                Log.Error($"GPhys LocalHost Library failed to start after {_portRetryAttempts} attempts: {lastError.Message}");
                return;
            }

            _isRunning = true;
            _listenerThread = new Thread(HandleRequests) { IsBackground = true };
            _listenerThread.Start();

            Log.Info($"GPhys LocalHost Library started on port {_boundPort}");
        }

        public void StopServer()
        {
            if (!_isRunning) return;

            _isRunning = false;
            try { _httpListener?.Stop(); } catch (System.Exception swallowed) { Log.Chatty($"LocalHostLibrary.StopServer shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            try { _httpListener?.Close(); } catch (System.Exception swallowed) { Log.Chatty($"LocalHostLibrary.StopServer shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            _listenerThread?.Join(1000);
            Log.Info("GPhys LocalHost Library stopped");
        }

        private void HandleRequests()
        {
            while (_isRunning)
            {
                HttpListenerContext context;
                try
                {
                    context = _httpListener.GetContext();
                }
                catch (Exception)
                {
                    if (_isRunning)
                        Log.Warn("GPhys LocalHost Library: listener interrupted unexpectedly.");
                    continue;
                }

                ThreadPool.QueueUserWorkItem(_ => ProcessRequest(context));
            }
        }

        private void ProcessRequest(HttpListenerContext context)
        {
            var response = context.Response;
            try
            {
                var request = context.Request;

                response.Headers.Add("Access-Control-Allow-Origin", "*");
                response.Headers.Add("Access-Control-Allow-Methods", "POST, GET, OPTIONS");
                response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");

                if (request.HttpMethod == "OPTIONS")
                {
                    response.StatusCode = 200;
                    return;
                }

                string responseString = request.HttpMethod == "POST"
                    ? HandleMethodCall(request)
                    : GetAvailableMethods();

                WriteResponse(response, responseString);
            }
            catch (Exception ex)
            {
                Log.Error($"GPhys LocalHost Library request error: {ex.Message}");
                try { WriteResponse(response, JsonConvert.SerializeObject(new MethodCallResponse { Success = false, Error = "Internal server error" })); }
                catch (System.Exception swallowed) { Log.Chatty($"LocalHostLibrary.ProcessRequest shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            }
            finally
            {
                try { response.Close(); } catch (System.Exception swallowed) { Log.Chatty($"LocalHostLibrary.ProcessRequest shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            }
        }

        private void WriteResponse(HttpListenerResponse response, string body)
        {
            byte[] buffer = Encoding.UTF8.GetBytes(body);
            response.ContentType = "application/json";
            response.ContentLength64 = buffer.Length;
            response.OutputStream.Write(buffer, 0, buffer.Length);
        }

        private string HandleMethodCall(HttpListenerRequest request)
        {
            MethodCallRequest methodCall;
            try
            {
                using (var reader = new System.IO.StreamReader(request.InputStream, request.ContentEncoding))
                {
                    string requestBody = reader.ReadToEnd();
                    methodCall = JsonConvert.DeserializeObject<MethodCallRequest>(requestBody);
                }
            }
            catch (Exception ex)
            {
                return JsonConvert.SerializeObject(new MethodCallResponse { Success = false, Error = $"Invalid request body: {ex.Message}" });
            }

            if (methodCall == null || string.IsNullOrEmpty(methodCall.MethodName))
            {
                return JsonConvert.SerializeObject(new MethodCallResponse { Success = false, Error = "Request must include a non-empty 'MethodName'." });
            }

            if (!_registeredMethods.TryGetValue(methodCall.MethodName, out MethodInfo method))
            {
                return JsonConvert.SerializeObject(new MethodCallResponse { Success = false, Error = $"Method '{methodCall.MethodName}' not found or not exposed." });
            }

            object instance = null;
            if (!method.IsStatic)
            {
                if (!_registeredInstances.TryGetValue(methodCall.MethodName, out instance) || instance == null)
                {
                    return JsonConvert.SerializeObject(new MethodCallResponse
                    {
                        Success = false,
                        Error = $"Method '{methodCall.MethodName}' has no live instance in the scene right now."
                    });
                }
            }

            try
            {
                object[] parameters = ConvertParameters(methodCall.Parameters, method.GetParameters());
                object result = method.Invoke(instance, parameters);
                return JsonConvert.SerializeObject(new MethodCallResponse { Success = true, Result = result });
            }
            catch (TargetInvocationException tie)
            {
                string message = tie.InnerException?.Message ?? tie.Message;
                return JsonConvert.SerializeObject(new MethodCallResponse { Success = false, Error = message });
            }
            catch (Exception ex)
            {
                return JsonConvert.SerializeObject(new MethodCallResponse { Success = false, Error = ex.Message });
            }
        }

        private string GetAvailableMethods()
        {
            var methods = _registeredMethods.Select(kvp => new MethodDescriptor
            {
                Name = kvp.Key,
                IsStatic = kvp.Value.IsStatic,
                Available = kvp.Value.IsStatic || (_registeredInstances.TryGetValue(kvp.Key, out var inst) && inst != null),
                Parameters = kvp.Value.GetParameters()
                    .Select(p => new ParameterDescriptor { Name = p.Name, Type = p.ParameterType.Name })
                    .ToArray(),
                ReturnType = kvp.Value.ReturnType.Name
            }).OrderBy(m => m.Name).ToList();

            return JsonConvert.SerializeObject(new { Port = _boundPort, Count = methods.Count, Methods = methods }, Formatting.Indented);
        }

        private void RegisterGPhysMethods()
        {
            _registeredMethods.Clear();
            _registeredInstances.Clear();

            var types = Assembly.GetExecutingAssembly().GetTypes();

            foreach (var type in types)
            {
                var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance);

                foreach (var method in methods)
                {
                    string key = $"{type.FullName}.{method.Name}";
                    _registeredMethods[key] = method;

                    if (method.IsStatic)
                        continue;

                    object instance = ResolveInstance(type);
                    if (instance != null)
                    {
                        _registeredInstances[key] = instance;
                    }
                    else
                    {
                        Log.Warn($"GPhys LocalHost Library: no live instance found for '{key}' yet.");
                    }
                }
            }

            Log.Info($"GPhys LocalHost Library registered {_registeredMethods.Count} exposed methods.");
        }

        private object ResolveInstance(Type type)
        {
            if (type.FullName == "GPhys.Plugin")
            {
                var instanceProperty = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                return instanceProperty?.GetValue(null);
            }

            if (!type.IsAbstract && typeof(MonoBehaviour).IsAssignableFrom(type))
            {
#if UNITY_2023_1_OR_NEWER
                return FindFirstObjectByType(type);
#else
                return FindObjectOfType(type);
#endif
            }

            return null;
        }

        private object[] ConvertParameters(object[] parameters, ParameterInfo[] parameterInfos)
        {
            if (parameterInfos == null || parameterInfos.Length == 0) return Array.Empty<object>();
            parameters ??= Array.Empty<object>();

            object[] converted = new object[parameterInfos.Length];
            for (int i = 0; i < parameterInfos.Length; i++)
            {
                var paramType = parameterInfos[i].ParameterType;

                if (i >= parameters.Length || parameters[i] == null)
                {
                    converted[i] = paramType.IsValueType ? Activator.CreateInstance(paramType) : null;
                    continue;
                }

                var value = parameters[i];

                if (paramType.IsAssignableFrom(value.GetType()))
                {
                    converted[i] = value;
                }
                else if (paramType == typeof(Vector2) && value is JObject jVector2)
                {
                    converted[i] = new Vector2(jVector2.Value<float>("x"), jVector2.Value<float>("y"));
                }
                else if (paramType == typeof(Vector3) && value is JObject jVector3)
                {
                    converted[i] = new Vector3(jVector3.Value<float>("x"), jVector3.Value<float>("y"), jVector3.Value<float>("z"));
                }
                else if (paramType == typeof(Quaternion) && value is JObject jQuaternion)
                {
                    converted[i] = new Quaternion(
                        jQuaternion.Value<float>("x"),
                        jQuaternion.Value<float>("y"),
                        jQuaternion.Value<float>("z"),
                        jQuaternion.Value<float>("w"));
                }
                else if (paramType == typeof(Color) && value is JObject jColor)
                {
                    converted[i] = new Color(
                        jColor.Value<float>("r"),
                        jColor.Value<float>("g"),
                        jColor.Value<float>("b"),
                        jColor.Value<float?>("a") ?? 1f);
                }
                else if (paramType.IsEnum)
                {
                    converted[i] = Enum.Parse(paramType, value.ToString(), true);
                }
                else
                {
                    try
                    {
                        converted[i] = Convert.ChangeType(value, paramType);
                    }
                    catch
                    {
                        string json = JsonConvert.SerializeObject(value);
                        converted[i] = JsonConvert.DeserializeObject(json, paramType);
                    }
                }
            }
            return converted;
        }

        [Serializable]
        public class MethodCallRequest
        {
            public string MethodName { get; set; }
            public object[] Parameters { get; set; }
        }

        [Serializable]
        public class MethodCallResponse
        {
            public bool Success { get; set; }
            public object Result { get; set; }
            public string Error { get; set; }
        }

        [Serializable]
        public class MethodDescriptor
        {
            public string Name { get; set; }
            public bool IsStatic { get; set; }
            public bool Available { get; set; }
            public string ReturnType { get; set; }
            public ParameterDescriptor[] Parameters { get; set; }
        }

        [Serializable]
        public class ParameterDescriptor
        {
            public string Name { get; set; }
            public string Type { get; set; }
        }
    }
}