using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;

public static class DiscordRPCClient
{
    private static RpcClient _client;
    private static readonly object _lockObj = new object();

    public static bool Init(string clientId, Action<string> onEvent = null)
    {
        lock (_lockObj)
        {
            if (_client != null)
            {
                Log("Client already initialized.");
                return true;
            }
            _client = new RpcClient(clientId, onEvent);
            bool connected = _client.Connect();
            if (connected)
                Log($"Successfully connected to Discord RPC with client ID: {clientId}");
            else
                Log($"Failed to connect to Discord RPC. Is Discord running?");
            return connected;
        }
    }

    public static bool UpdateActivity(
        string state = null,
        string details = null,
        long startTimestamp = 0,
        long endTimestamp = 0,
        string partyId = null,
        int partySize = 0,
        int partyMax = 0,
        string largeImageKey = null,
        string largeImageText = null,
        string smallImageKey = null,
        string smallImageText = null)
    {
        if (_client == null || !_client.Connected)
        {
            Log("Cannot update activity: client not connected.");
            return false;
        }

        var pid = Process.GetCurrentProcess().Id;
        var sb = new StringBuilder();
        sb.Append("{");

        if (!string.IsNullOrEmpty(state))
        {
            sb.Append("\"state\":"); sb.Append(JsonEscapeAndQuote(state)); sb.Append(",");
        }
        if (!string.IsNullOrEmpty(details))
        {
            sb.Append("\"details\":"); sb.Append(JsonEscapeAndQuote(details)); sb.Append(",");
        }

        if (startTimestamp != 0 || endTimestamp != 0)
        {
            sb.Append("\"timestamps\":{");
            if (startTimestamp != 0)
            {
                sb.Append("\"start\":"); sb.Append(startTimestamp);
                if (endTimestamp != 0) sb.Append(",");
            }
            if (endTimestamp != 0)
            {
                sb.Append("\"end\":"); sb.Append(endTimestamp);
            }
            sb.Append("},");
        }

        if (!string.IsNullOrEmpty(partyId) || (partySize > 0 && partyMax > 0))
        {
            sb.Append("\"party\":{");
            if (!string.IsNullOrEmpty(partyId))
            {
                sb.Append("\"id\":"); sb.Append(JsonEscapeAndQuote(partyId));
                if (partySize > 0 && partyMax > 0) sb.Append(",");
            }
            if (partySize > 0 && partyMax > 0)
            {
                sb.Append("\"size\":["); sb.Append(partySize); sb.Append(","); sb.Append(partyMax); sb.Append("]");
            }
            sb.Append("},");
        }

        if (!string.IsNullOrEmpty(largeImageKey) || !string.IsNullOrEmpty(largeImageText) ||
            !string.IsNullOrEmpty(smallImageKey) || !string.IsNullOrEmpty(smallImageText))
        {
            sb.Append("\"assets\":{");
            bool wrote = false;
            if (!string.IsNullOrEmpty(largeImageKey))
            {
                sb.Append("\"large_image\":"); sb.Append(JsonEscapeAndQuote(largeImageKey)); wrote = true;
            }
            if (!string.IsNullOrEmpty(largeImageText))
            {
                if (wrote) sb.Append(",");
                sb.Append("\"large_text\":"); sb.Append(JsonEscapeAndQuote(largeImageText)); wrote = true;
            }
            if (!string.IsNullOrEmpty(smallImageKey))
            {
                if (wrote) sb.Append(",");
                sb.Append("\"small_image\":"); sb.Append(JsonEscapeAndQuote(smallImageKey)); wrote = true;
            }
            if (!string.IsNullOrEmpty(smallImageText))
            {
                if (wrote) sb.Append(",");
                sb.Append("\"small_text\":"); sb.Append(JsonEscapeAndQuote(smallImageText)); wrote = true;
            }
            sb.Append("},");
        }

        if (sb.Length > 1 && sb[sb.Length - 1] == ',')
        {
            sb.Length--;
        }
        sb.Append("}");

        var argsJson = $"{{\"pid\":{pid},\"activity\":{sb.ToString()}}}";
        var envelope = $"{{\"cmd\":\"SET_ACTIVITY\",\"args\":{argsJson},\"nonce\":\"{GenerateNonce()}\"}}";

        bool result = _client.SendFrame(1, envelope);
        if (result)
            Log($"Activity updated: state='{state}', details='{details}'");
        else
            Log("Failed to send activity update frame.");
        return result;
    }

    public static bool ClearPresence()
    {
        if (_client == null || !_client.Connected)
        {
            Log("Cannot clear presence: client not connected.");
            return false;
        }

        var pid = Process.GetCurrentProcess().Id;
        var argsJson = $"{{\"pid\":{pid},\"activity\":null}}";
        var envelope = $"{{\"cmd\":\"SET_ACTIVITY\",\"args\":{argsJson},\"nonce\":\"{GenerateNonce()}\"}}";

        bool result = _client.SendFrame(1, envelope);
        Log(result ? "Presence cleared." : "Failed to clear presence.");
        return result;
    }

    public static void Shutdown()
    {
        lock (_lockObj)
        {
            if (_client == null)
            {
                Log("Client already null, nothing to shutdown.");
                return;
            }
            _client.Close();
            _client = null;
            Log("Client shutdown complete.");
        }
    }

    private class RpcClient
    {
        private readonly string _clientId;
        private readonly Action<string> _onEvent;
        private NamedPipeClientStream _pipe;
        private Thread _readThread;
        private volatile bool _running;
        public static readonly Random _rng = new Random();

        public bool Connected => _pipe != null && _pipe.IsConnected;

        public RpcClient(string clientId, Action<string> onEvent)
        {
            _clientId = clientId;
            _onEvent = onEvent;
        }

        public bool Connect()
        {
            for (int i = 0; i < 10; i++)
            {
                try
                {
                    Log($"Attempting to connect to discord-ipc-{i}...");
                    _pipe = new NamedPipeClientStream(".", $"discord-ipc-{i}", PipeDirection.InOut);
                    _pipe.Connect(1000);

                    if (!_pipe.IsConnected)
                    {
                        Log($"discord-ipc-{i} not connected after timeout.");
                        _pipe.Dispose();
                        _pipe = null;
                        continue;
                    }

                    Log($"Connected to discord-ipc-{i}. Performing handshake...");
                    if (!PerformHandshake())
                    {
                        Log($"Handshake failed on discord-ipc-{i}.");
                        _pipe.Dispose();
                        _pipe = null;
                        continue;
                    }

                    Log($"Handshake successful. Starting reader thread.");
                    StartReader();
                    return true;
                }
                catch (TimeoutException ex)
                {
                    Log($"Timeout on discord-ipc-{i}: {ex.Message}");
                }
                catch (IOException ex)
                {
                    Log($"IO error on discord-ipc-{i}: {ex.Message}");
                }
                catch (Exception ex)
                {
                    Log($"Unexpected error on discord-ipc-{i}: {ex.Message}");
                }
            }
            Log("Failed to connect to any Discord IPC pipe.");
            return false;
        }

        private bool PerformHandshake()
        {
            var payload = $"{{\"v\":1,\"client_id\":\"{_clientId}\"}}";
            Log($"Sending handshake payload: {payload}");

            if (!SendFrameInternal(0, payload))
            {
                Log("Failed to send handshake frame.");
                return false;
            }

            try
            {
                var (opcode, data) = ReadFrameBlocking(5000);
                if (data == null)
                {
                    Log("Handshake response data is null.");
                    return false;
                }
                Log($"Handshake response received with opcode {opcode}: {data}");
                return true;
            }
            catch (Exception ex)
            {
                Log($"Handshake read failed: {ex.Message}");
                return false;
            }
        }

        public bool SendFrame(int opcode, string payload)
        {
            if (_pipe == null || !_pipe.IsConnected)
            {
                Log("Cannot send frame: pipe not connected.");
                return false;
            }

            try
            {
                lock (_pipe)
                {
                    return SendFrameInternal(opcode, payload);
                }
            }
            catch (IOException ex)
            {
                Log($"Pipe broke during SendFrame: {ex.Message}");
                _running = false;
                return false;
            }
            catch (ObjectDisposedException)
            {
                Log("Pipe was disposed during SendFrame.");
                _running = false;
                return false;
            }
            catch (Exception ex)
            {
                Log($"Unexpected SendFrame exception: {ex.Message}");
                _running = false;
                return false;
            }
        }

        private bool SendFrameInternal(int opcode, string payload)
        {
            try
            {
                var payloadBytes = Encoding.UTF8.GetBytes(payload ?? "");
                var header = new byte[8];
                BitConverter.GetBytes((uint)opcode).CopyTo(header, 0);
                BitConverter.GetBytes((uint)payloadBytes.Length).CopyTo(header, 4);

                Log($"Sending frame: opcode={opcode}, length={payloadBytes.Length}");
                _pipe.Write(header, 0, 8);
                if (payloadBytes.Length > 0)
                {
                    _pipe.Write(payloadBytes, 0, payloadBytes.Length);
                }
                _pipe.Flush();
                Log($"Frame sent successfully.");
                return true;
            }
            catch (Exception ex)
            {
                Log($"SendFrameInternal failed: {ex.Message}");
                return false;
            }
        }

        private void StartReader()
        {
            _running = true;
            _readThread = new Thread(ReadLoop) { IsBackground = true, Name = "DiscordRPCReader" };
            _readThread.Start();
            Log("Reader thread started.");
        }

        private void ReadLoop()
        {
            while (_running)
            {
                try
                {
                    var (opcode, data) = ReadFrameBlocking(-1);
                    if (!_running) break;

                    if (data != null)
                    {
                        Log($"Received frame with opcode {opcode}: {data}");
                        _onEvent?.Invoke(data);
                    }
                }
                catch (IOException ex)
                {
                    Log($"IO error in read loop: {ex.Message}");
                    _running = false;
                    return;
                }
                catch (TimeoutException)
                {
                    continue;
                }
                catch (Exception ex)
                {
                    Log($"Unexpected error in read loop: {ex.Message}");
                    _running = false;
                }
            }

            try
            {
                _pipe?.Close();
                _pipe?.Dispose();
                Log("Pipe closed and disposed.");
            }
            catch (Exception ex)
            {
                Log($"Error closing pipe: {ex.Message}");
            }
        }

        private (uint opcode, string data) ReadFrameBlocking(int timeoutMs)
        {
            if (_pipe == null || !_pipe.IsConnected)
                throw new IOException("Pipe not connected.");

            var header = new byte[8];
            int totalRead = 0;
            var start = Environment.TickCount;

            while (totalRead < 8)
            {
                if (!_pipe.IsConnected)
                    throw new IOException("Pipe disconnected while reading header.");
                if (timeoutMs >= 0 && Environment.TickCount - start > timeoutMs)
                    throw new TimeoutException();

                int read = _pipe.Read(header, totalRead, 8 - totalRead);
                if (read == 0)
                    throw new IOException("Pipe closed during header read.");
                totalRead += read;
            }

            uint opcode = BitConverter.ToUInt32(header, 0);
            uint length = BitConverter.ToUInt32(header, 4);

            Log($"Header read: opcode={opcode}, length={length}");

            if (length > 1024 * 1024)
                throw new IOException($"Payload too large: {length} bytes.");

            var payload = new byte[length];
            totalRead = 0;
            start = Environment.TickCount;

            while (totalRead < length)
            {
                if (!_pipe.IsConnected)
                    throw new IOException("Pipe disconnected while reading payload.");
                if (timeoutMs >= 0 && Environment.TickCount - start > timeoutMs)
                    throw new TimeoutException();

                int read = _pipe.Read(payload, totalRead, (int)(length - totalRead));
                if (read == 0)
                    throw new IOException("Pipe closed during payload read.");
                totalRead += read;
            }

            var s = Encoding.UTF8.GetString(payload);
            return (opcode, s);
        }

        public void Close()
        {
            _running = false;
            try
            {
                _pipe?.Close();
                _pipe?.Dispose();
            }
            catch { }
            _pipe = null;
            try
            {
                if (_readThread != null && _readThread.IsAlive)
                {
                    _readThread.Join(1000);
                }
            }
            catch { }
        }
    }

    private static string JsonEscapeAndQuote(string s)
    {
        if (s == null) return "null";
        var sb = new StringBuilder();
        sb.Append('"');
        foreach (var c in s)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 32 || c > 0x7F)
                    {
                        sb.Append("\\u");
                        sb.Append(((int)c).ToString("x4"));
                    }
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }

    private static string GenerateNonce()
    {
        return DateTime.UtcNow.Ticks.ToString() + "_" + RpcClient._rng.Next(100000, 999999).ToString();
    }

    private static void Log(string message)
    {
        string timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff");
        string logEntry = $"[{timestamp}] [DiscordRPC] {message}";
        System.Diagnostics.Debug.WriteLine(logEntry);
        Console.WriteLine(logEntry);
    }
}