using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Diagnostics;

public static class DiscordRPCClient
{
    private static RpcClient _client;

    public static bool Init(string clientId, Action<string> onEvent = null)
    {
        if (_client != null) return true;
        _client = new RpcClient(clientId, onEvent);
        return _client.Connect();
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
        if (_client == null || !_client.Connected) return false;

        var pid = Process.GetCurrentProcess().Id;
        var sb = new StringBuilder();
        sb.Append("{");
        if (!string.IsNullOrEmpty(state)) { sb.Append("\"state\":"); sb.Append(JsonEscapeAndQuote(state)); sb.Append(","); }
        if (!string.IsNullOrEmpty(details)) { sb.Append("\"details\":"); sb.Append(JsonEscapeAndQuote(details)); sb.Append(","); }

        if (startTimestamp != 0 || endTimestamp != 0)
        {
            sb.Append("\"timestamps\":{");
            if (startTimestamp != 0) { sb.Append("\"start\":"); sb.Append(startTimestamp); if (endTimestamp != 0) sb.Append(","); }
            if (endTimestamp != 0) { sb.Append("\"end\":"); sb.Append(endTimestamp); }
            sb.Append("},");
        }

        if (!string.IsNullOrEmpty(partyId) || (partySize > 0 && partyMax > 0))
        {
            sb.Append("\"party\":{");
            if (!string.IsNullOrEmpty(partyId)) { sb.Append("\"id\":"); sb.Append(JsonEscapeAndQuote(partyId)); if (partySize > 0 && partyMax > 0) sb.Append(","); }
            if (partySize > 0 && partyMax > 0) { sb.Append("\"size\":["); sb.Append(partySize); sb.Append(","); sb.Append(partyMax); sb.Append("]"); }
            sb.Append("},");
        }

        if (!string.IsNullOrEmpty(largeImageKey) || !string.IsNullOrEmpty(smallImageKey) || !string.IsNullOrEmpty(largeImageText) || !string.IsNullOrEmpty(smallImageText))
        {
            sb.Append("\"assets\":{");
            var wroteAsset = false;
            if (!string.IsNullOrEmpty(largeImageKey)) { sb.Append("\"large_image\":"); sb.Append(JsonEscapeAndQuote(largeImageKey)); wroteAsset = true; }
            if (!string.IsNullOrEmpty(largeImageText)) { if (wroteAsset) sb.Append(","); sb.Append("\"large_text\":"); sb.Append(JsonEscapeAndQuote(largeImageText)); wroteAsset = true; }
            if (!string.IsNullOrEmpty(smallImageKey)) { if (wroteAsset) sb.Append(","); sb.Append("\"small_image\":"); sb.Append(JsonEscapeAndQuote(smallImageKey)); wroteAsset = true; }
            if (!string.IsNullOrEmpty(smallImageText)) { if (wroteAsset) sb.Append(","); sb.Append("\"small_text\":"); sb.Append(JsonEscapeAndQuote(smallImageText)); wroteAsset = true; }
            sb.Append("},");
        }

        if (sb.Length > 1 && sb[sb.Length - 1] == ',') sb.Length--;

        sb.Append("}");

        var argsJson = $"{{\"pid\":{pid},\"activity\":{sb.ToString()}}}";

        var envelope = $"{{\"cmd\":\"SET_ACTIVITY\",\"args\":{argsJson},\"nonce\":\"{GenerateNonce()}\"}}";

        return _client.SendFrame(1, envelope);     
    }

    public static void Shutdown()
    {
        if (_client == null) return;
        _client.Close();
        _client = null;
    }

    private class RpcClient
    {
        private readonly string _clientId;
        private readonly Action<string> _onEvent;
        private NamedPipeClientStream _pipe;
        private Thread _readThread;
        private volatile bool _running;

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
                var name = $@"\\.\pipe\discord-ipc-{i}";
                try
                {
                    var pipe = new NamedPipeClientStream(".", $"discord-ipc-{i}", PipeDirection.InOut, PipeOptions.Asynchronous);
                    pipe.Connect(100);    
                    if (!pipe.IsConnected) { pipe.Dispose(); continue; }

                    _pipe = pipe;
                    if (!PerformHandshake()) { _pipe.Dispose(); _pipe = null; continue; }
                    StartReader();
                    return true;
                }
                catch (TimeoutException) {     }
                catch (IOException) {     }
                catch (Exception) {     }
            }

            return false;
        }

        private bool PerformHandshake()
        {
            var payload = $"{{\"v\":1,\"client_id\":\"{_clientId}\"}}";
            var ok = SendFrameInternal(0, payload);
            if (!ok) return false;

            try
            {
                var (opcode, data) = ReadFrameBlocking(1000);
                return data != null;
            }
            catch { return false; }
        }

        public bool SendFrame(int opcode, string payload)
        {
            if (_pipe == null || !_pipe.IsConnected) return false;
            return SendFrameInternal(opcode, payload);
        }

        private bool SendFrameInternal(int opcode, string payload)
        {
            try
            {
                var payloadBytes = Encoding.UTF8.GetBytes(payload ?? "");
                var header = new byte[8];
                var opBytes = BitConverter.GetBytes((uint)opcode);
                var lenBytes = BitConverter.GetBytes((uint)payloadBytes.Length);
                Buffer.BlockCopy(opBytes, 0, header, 0, 4);
                Buffer.BlockCopy(lenBytes, 0, header, 4, 4);

                _pipe.Write(header, 0, header.Length);
                if (payloadBytes.Length > 0) _pipe.Write(payloadBytes, 0, payloadBytes.Length);
                _pipe.Flush();
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void StartReader()
        {
            _running = true;
            _readThread = new Thread(ReadLoop) { IsBackground = true };
            _readThread.Start();
        }

        private void ReadLoop()
        {
            while (_running)
            {
                try
                {
                    var frame = ReadFrameBlocking(-1);   
                    if (frame.data == null) { Thread.Sleep(10); continue; }
                    _onEvent?.Invoke(frame.data);
                }
                catch
                {
                    _running = false;
                    break;
                }
            }
        }

        private (uint opcode, string data) ReadFrameBlocking(int timeoutMs)
        {
            var header = new byte[8];
            int totalRead = 0;
            int toRead = 8;
            var start = Environment.TickCount;
            while (totalRead < toRead)
            {
                if (timeoutMs >= 0 && Environment.TickCount - start > timeoutMs) throw new TimeoutException();
                int read = _pipe.Read(header, totalRead, toRead - totalRead);
                if (read == 0) throw new IOException("Pipe closed.");
                totalRead += read;
            }

            uint opcode = BitConverter.ToUInt32(header, 0);
            uint length = BitConverter.ToUInt32(header, 4);

            var payload = new byte[length];
            totalRead = 0;
            toRead = (int)length;
            start = Environment.TickCount;
            while (totalRead < toRead)
            {
                if (timeoutMs >= 0 && Environment.TickCount - start > timeoutMs) throw new TimeoutException();
                int read = _pipe.Read(payload, totalRead, toRead - totalRead);
                if (read == 0) throw new IOException("Pipe closed while reading payload.");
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
            }
            catch { }
            _pipe = null;
            try
            {
                if (_readThread != null && _readThread.IsAlive) _readThread.Join(200);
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
        return DateTime.UtcNow.Ticks.ToString() + "_" + new Random().Next(100000, 999999).ToString();
    }
}