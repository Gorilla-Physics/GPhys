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
using System.Text;
using UnityEngine;
using System.Net;
using System.Net.Sockets;
using System.IO;
using System.Threading;
using System.Reflection;
using System.Linq;
using Newtonsoft.Json;

namespace GPhys.Types
{
    public class LocalHostLibrary : MonoBehaviour
    {
        private HttpListener _httpListener;
        private Thread _listenerThread;
        private bool _isRunning = false;
        private int _port = 8080;

        private Dictionary<string, MethodInfo> _registeredMethods = new Dictionary<string, MethodInfo>();
        private Dictionary<string, object> _registeredInstances = new Dictionary<string, object>();

        public void Init()
        {
            StartServer();
            RegisterGPhysMethods();
        }

        private void OnDestroy()
        {
            StopServer();
        }

        public void StartServer()
        {
            if (_isRunning) return;

            _httpListener = new HttpListener();
            _httpListener.Prefixes.Add($"http://localhost:{_port}/gphys/");
            _httpListener.Start();
            _isRunning = true;

            _listenerThread = new Thread(HandleRequests)
            {
                IsBackground = true
            };
            _listenerThread.Start();

            Debug.Log($"GPhys LocalHost Library started on port {_port}");
        }

        public void StopServer()
        {
            if (!_isRunning) return;

            _isRunning = false;
            _httpListener?.Stop();
            _listenerThread?.Join(1000);
            Debug.Log("GPhys LocalHost Library stopped");
        }

        private void HandleRequests()
        {
            while (_isRunning)
            {
                try
                {
                    var context = _httpListener.GetContext();
                    ThreadPool.QueueUserWorkItem(_ => ProcessRequest(context));
                }
                catch (Exception ex)
                {
                    if (_isRunning)
                        Debug.LogError($"LocalHost error: {ex.Message}");
                }
            }
        }

        private void ProcessRequest(HttpListenerContext context)
        {
            try
            {
                var request = context.Request;
                var response = context.Response;

                response.Headers.Add("Access-Control-Allow-Origin", "*");
                response.Headers.Add("Access-Control-Allow-Methods", "POST, GET, OPTIONS");
                response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");

                if (request.HttpMethod == "OPTIONS")
                {
                    response.StatusCode = 200;
                    response.Close();
                    return;
                }

                string responseString = "";

                if (request.HttpMethod == "POST")
                {
                    responseString = HandleMethodCall(request);
                }
                else if (request.HttpMethod == "GET")
                {
                    responseString = GetAvailableMethods();
                }

                byte[] buffer = Encoding.UTF8.GetBytes(responseString);
                response.ContentType = "application/json";
                response.ContentLength64 = buffer.Length;
                response.OutputStream.Write(buffer, 0, buffer.Length);
                response.Close();
            }
            catch (Exception ex)
            {
                Debug.LogError($"Request processing error: {ex.Message}");
            }
        }

        private string HandleMethodCall(HttpListenerRequest request)
        {
            try
            {
                using (var reader = new StreamReader(request.InputStream, request.ContentEncoding))
                {
                    string requestBody = reader.ReadToEnd();
                    var methodCall = JsonConvert.DeserializeObject<MethodCallRequest>(requestBody);

                    if (_registeredMethods.TryGetValue(methodCall.MethodName, out MethodInfo method))
                    {
                        object instance = null;
                        if (!method.IsStatic)
                        {
                            _registeredInstances.TryGetValue(methodCall.MethodName, out instance);
                        }

                        object[] parameters = ConvertParameters(methodCall.Parameters, method.GetParameters());
                        object result = method.Invoke(instance, parameters);

                        return JsonConvert.SerializeObject(new MethodCallResponse
                        {
                            Success = true,
                            Result = result
                        });
                    }
                    else
                    {
                        return JsonConvert.SerializeObject(new MethodCallResponse
                        {
                            Success = false,
                            Error = $"Method '{methodCall.MethodName}' not found"
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                return JsonConvert.SerializeObject(new MethodCallResponse
                {
                    Success = false,
                    Error = ex.Message
                });
            }
        }

        private string GetAvailableMethods()
        {
            var methods = _registeredMethods.Keys.ToList();
            return JsonConvert.SerializeObject(new { Methods = methods });
        }

        private void RegisterGPhysMethods()
        {
            var allTypes = Assembly.GetExecutingAssembly().GetTypes();

            var gphysTypes = new List<Type>();
            for (int i = 0; i < allTypes.Length; i++)
            {
                // ik its dogshit
                gphysTypes.Add(allTypes[i]);
            }

            for (int i = 0; i < gphysTypes.Count; i++)
            {
                Type type = gphysTypes[i];
                Debug.Log($"GPhys type: {type.FullName}");

                object instance = null;
                if (!type.IsAbstract && typeof(MonoBehaviour).IsAssignableFrom(type))
                {
                    // Special handling for Plugin class using full type name
                    if (type.FullName == "GPhys.Plugin")
                    {
                        // Use reflection to get the Plugin.Instance property
                        var instanceProperty = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                        if (instanceProperty != null)
                        {
                            instance = instanceProperty.GetValue(null);
                        }
                    }
                    else
                    {
                        instance = FindObjectOfType(type);
                    }
                }

                var methods = type.GetMethods(
                    BindingFlags.Public |
                    BindingFlags.Static |
                    BindingFlags.Instance
                );

                for (int j = 0; j < methods.Length; j++)
                {
                    var method = methods[j];
                    string key = $"{type.FullName}.{method.Name}";
                    _registeredMethods[key] = method;

                    if (!method.IsStatic && instance != null)
                    {
                        _registeredInstances[key] = instance;
                    }
                }
            }

            Debug.Log($"Registered {_registeredMethods.Count} GPhys methods for localhost access");
        }

        private object[] ConvertParameters(object[] parameters, ParameterInfo[] parameterInfos)
        {
            if (parameters == null || parameterInfos == null) return new object[0];

            object[] converted = new object[parameterInfos.Length];
            for (int i = 0; i < Math.Min(parameters.Length, parameterInfos.Length); i++)
            {
                var paramType = parameterInfos[i].ParameterType;
                var value = parameters[i];

                if (value == null)
                {
                    converted[i] = null;
                }
                else if (paramType.IsAssignableFrom(value.GetType()))
                {
                    converted[i] = value;
                }
                else if (paramType == typeof(Vector3) && value is Newtonsoft.Json.Linq.JObject jVector3)
                {
                    var x = jVector3.Value<float>("x");
                    var y = jVector3.Value<float>("y");
                    var z = jVector3.Value<float>("z");
                    converted[i] = new Vector3(x, y, z);
                }
                else if (paramType == typeof(Quaternion) && value is Newtonsoft.Json.Linq.JObject jQuaternion)
                {
                    var x = jQuaternion.Value<float>("x");
                    var y = jQuaternion.Value<float>("y");
                    var z = jQuaternion.Value<float>("z");
                    var w = jQuaternion.Value<float>("w");
                    converted[i] = new Quaternion(x, y, z, w);
                }
                else if (paramType.IsEnum && (value is long || value is int || value is string))
                {
                    converted[i] = Enum.ToObject(paramType, value);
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
    }
}
