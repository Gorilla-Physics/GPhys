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
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace GPhys.Types.Networking
{
    public class GPhysNetworkWS : Singleton<GPhysNetworkWS>
    {
        private ClientWebSocket ws;
        private readonly CancellationTokenSource lifetime = new();
        private readonly SemaphoreSlim sendGate = new(1, 1);
        private string channel, joinedChannel;
        private DateTime nextConnectAttempt;
        public Action<string> onMessage;
        internal Func<string[]> CreateChannelJoinMessages;
        internal const string ServerUrl = "wss://gphysnetworking.quantumleapstudios.org";
        private string serverUrl = ServerUrl;
        public bool debugLogs = false;
        public bool includeUpdateLogs = false;

        public Task Connect() => Send(null, channel);

        private async Task<bool> EnsureConnected()
        {
            if (ws?.State == WebSocketState.Open) return true;
            if (DateTime.UtcNow < nextConnectAttempt) return false;

            nextConnectAttempt = DateTime.UtcNow.AddSeconds(2);
            ws?.Dispose();
            joinedChannel = null;
            var socket = new ClientWebSocket();
            ws = socket;
            await socket.ConnectAsync(new Uri(serverUrl), lifetime.Token);
            if (debugLogs) Log.Info("[NETW] Connected.");
            _ = ReceiveLoop(socket);
            return true;
        }

        private async Task ReceiveLoop(ClientWebSocket socket)
        {
            var buffer = new byte[4096];
            using var message = new MemoryStream();

            try
            {
                while (socket.State == WebSocketState.Open)
                {
                    var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), lifetime.Token);
                    if (result.MessageType == WebSocketMessageType.Close) break;
                    message.Write(buffer, 0, result.Count);
                    if (message.Length > 4 * 1024 * 1024)
                    {
                        socket.Abort();
                        throw new InvalidDataException("WebSocket message exceeds the receive limit.");
                    }
                    if (!result.EndOfMessage) continue;
                    if (result.MessageType == WebSocketMessageType.Text && socket == ws && joinedChannel != null)
                    {
                        string text = Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
                        try { onMessage?.Invoke(text); }
                        catch (Exception handler) { Log.Warn($"[NETW] Handler for a {text.Length} byte message failed: {handler}"); }
                    }
                    message.SetLength(0);
                }
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
            catch (Exception ex)
            {
                if (!lifetime.IsCancellationRequested && socket == ws)
                {
                    socket.Abort();
                    Log.Warn($"[NETW] Receive failed: {ex.Message}");
                }
            }
        }

        private const int MaxQueued = 512, BacklogWarning = 64;

        private static readonly HashSet<string> UrgentCommands = new()
        {
            WeaponNetworkMessage.Selection, WeaponNetworkMessage.Action, WeaponNetworkMessage.Shot, WeaponNetworkMessage.Request,
            "create", "createsync", "createrequest", "deleteid", "npcdeath", "iamusinggphys", "playergrab", "gphysmode",
        };
        private readonly Queue<(string Message, string Channel)> urgentOutbox = new();
        private readonly Queue<(string Message, string Channel)> outbox = new();
        private bool pumping;
        private int dropped, peakQueued;
        private DateTime nextBacklogLog;

        private int QueuedCount => urgentOutbox.Count + outbox.Count;

        internal int PendingSends
        {
            get { lock (outbox) return QueuedCount + (pumping ? 1 : 0); }
        }

        private static bool IsUrgent(string message)
        {
            int end = message.IndexOf("[/]", StringComparison.Ordinal);
            string command = end < 0 ? message : message.Substring(0, end);
            return UrgentCommands.Contains(command);
        }

        public void SendMessage(string message)
        {
            if (channel == null || message == null) return;
            lock (outbox)
            {
                if (QueuedCount >= MaxQueued)
                {
                    if (outbox.Count > 0) outbox.Dequeue();
                    else urgentOutbox.Dequeue();
                    dropped++;
                }
                if (IsUrgent(message)) urgentOutbox.Enqueue((message, channel));
                else outbox.Enqueue((message, channel));
                if (QueuedCount > peakQueued) peakQueued = QueuedCount;
                if (pumping) return;
                pumping = true;
            }
            _ = Pump();
        }

        private async Task Pump()
        {
            try
            {
                while (true)
                {
                    (string Message, string Channel) next;
                    lock (outbox)
                    {
                        if (QueuedCount == 0)
                        {
                            pumping = false;
                            return;
                        }
                        next = urgentOutbox.Count > 0 ? urgentOutbox.Dequeue() : outbox.Dequeue();
                    }
                    await Send(next.Message, next.Channel);
                }
            }
            catch (Exception ex)
            {
                lock (outbox) pumping = false;
                if (!lifetime.IsCancellationRequested) Log.Warn($"[NETW] Send queue stopped: {ex.Message}");
            }
        }

        internal bool TrySendSnapshot(string message)
        {
            if (channel == null || ws?.State != WebSocketState.Open || sendGate.CurrentCount == 0) return false;
            lock (outbox)
                if (pumping || QueuedCount > 0) return false;
            SendMessage(message);
            return true;
        }

        private void LogBacklog()
        {
            if (DateTime.UtcNow < nextBacklogLog) return;
            int queued, lost, peak;
            lock (outbox)
            {
                queued = QueuedCount;
                lost = dropped;
                peak = peakQueued;
                if (lost == 0 && peak < BacklogWarning) return;
                dropped = 0;
                peakQueued = queued;
            }
            nextBacklogLog = DateTime.UtcNow.AddSeconds(5);
            Log.Warn($"[NETW] Send backlog: {queued} waiting (peak {peak} in the last 5 s)" +
                (lost > 0 ? $", {lost} oldest dropped at the {MaxQueued} limit." : "."));
        }

        private async Task Send(string message, string destination)
        {
            await sendGate.WaitAsync();
            try
            {
                if (lifetime.IsCancellationRequested || channel != destination || !await EnsureConnected()) return;
                if (channel != destination) return;
                if (destination != null && joinedChannel != destination)
                {
                    await SendText($"connect;{destination}");
                    if (channel != destination) return;
                    joinedChannel = destination;
                    var joinMessages = CreateChannelJoinMessages?.Invoke();
                    if (joinMessages != null)
                    {
                        foreach (var joinMessage in joinMessages)
                        {
                            if (channel != destination) return;
                            await SendText(joinMessage);
                        }
                    }
                }
                if (message != null && channel == destination) await SendText(message);
            }
            catch (Exception ex)
            {
                if (!lifetime.IsCancellationRequested) Log.Warn($"[NETW] Send failed: {ex.Message}");
                ws?.Abort();
                joinedChannel = null;
            }
            finally
            {
                sendGate.Release();
            }
        }

        private Task SendText(string message)
        {
            if (debugLogs && (includeUpdateLogs || !message.StartsWith("update[/]", StringComparison.Ordinal)))
                Log.Info($"[NETW] Sending: {message}");
            return ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(message)),
                WebSocketMessageType.Text, true, lifetime.Token);
        }

        public void ConnectToChannel(string room)
        {
            if (channel == room) return;
            channel = room;
            joinedChannel = null;
            if (room != null) _ = Connect();
        }

        private void Update()
        {
            LogBacklog();
            if (channel != null && ws?.State != WebSocketState.Open && sendGate.CurrentCount > 0 &&
                DateTime.UtcNow >= nextConnectAttempt)
                _ = Connect();
        }

        protected override void OnApplicationQuit()
        {
            base.OnApplicationQuit();
            lifetime.Cancel();
            ws?.Dispose();
        }
    }
}
