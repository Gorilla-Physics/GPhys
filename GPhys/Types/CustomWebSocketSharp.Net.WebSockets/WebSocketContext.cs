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
using System.Collections.Specialized;
using System.Net;
using System.Security.Principal;

namespace CustomWebSocketSharp.Net.WebSockets;

public abstract class WebSocketContext
{
	public abstract CookieCollection CookieCollection { get; }

	public abstract NameValueCollection Headers { get; }

	public abstract string Host { get; }

	public abstract bool IsAuthenticated { get; }

	public abstract bool IsLocal { get; }

	public abstract bool IsSecureConnection { get; }

	public abstract bool IsWebSocketRequest { get; }

	public abstract string Origin { get; }

	public abstract NameValueCollection QueryString { get; }

	public abstract Uri RequestUri { get; }

	public abstract string SecWebSocketKey { get; }

	public abstract IEnumerable<string> SecWebSocketProtocols { get; }

	public abstract string SecWebSocketVersion { get; }

	public abstract IPEndPoint ServerEndPoint { get; }

	public abstract IPrincipal User { get; }

	public abstract IPEndPoint UserEndPoint { get; }

	public abstract WebSocket WebSocket { get; }
}
