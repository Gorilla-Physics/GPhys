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
using CustomWebSocketSharp.Net;

namespace CustomWebSocketSharp.Server;

public class HttpRequestEventArgs : EventArgs
{
	private HttpListenerRequest _request;

	private HttpListenerResponse _response;

	public HttpListenerRequest Request => _request;

	public HttpListenerResponse Response => _response;

	internal HttpRequestEventArgs(HttpListenerContext context)
	{
		_request = context.Request;
		_response = context.Response;
	}
}
