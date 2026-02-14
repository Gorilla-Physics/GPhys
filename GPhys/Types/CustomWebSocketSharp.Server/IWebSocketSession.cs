using System;
using CustomWebSocketSharp.Net.WebSockets;

namespace CustomWebSocketSharp.Server;

public interface IWebSocketSession
{
	WebSocketContext Context { get; }

	string ID { get; }

	string Protocol { get; }

	DateTime StartTime { get; }

	WebSocketState State { get; }
}
