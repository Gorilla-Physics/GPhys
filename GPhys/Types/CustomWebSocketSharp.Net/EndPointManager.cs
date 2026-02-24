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
using System.Collections;
using System.Collections.Generic;
using System.Net;

namespace CustomWebSocketSharp.Net;

internal sealed class EndPointManager
{
	private static readonly Dictionary<IPEndPoint, EndPointListener> _endpoints;

	static EndPointManager()
	{
		_endpoints = new Dictionary<IPEndPoint, EndPointListener>();
	}

	private EndPointManager()
	{
	}

	private static void addPrefix(string uriPrefix, HttpListener listener)
	{
		HttpListenerPrefix httpListenerPrefix = new HttpListenerPrefix(uriPrefix);
		IPAddress address = convertToIPAddress(httpListenerPrefix.Host);
		if (!address.IsLocal())
		{
			throw new HttpListenerException(87, "Includes an invalid host.");
		}
		if (!int.TryParse(httpListenerPrefix.Port, out var result))
		{
			throw new HttpListenerException(87, "Includes an invalid port.");
		}
		if (!result.IsPortNumber())
		{
			throw new HttpListenerException(87, "Includes an invalid port.");
		}
		string path = httpListenerPrefix.Path;
		if (path.IndexOf('%') != -1)
		{
			throw new HttpListenerException(87, "Includes an invalid path.");
		}
		if (path.IndexOf("//", StringComparison.Ordinal) != -1)
		{
			throw new HttpListenerException(87, "Includes an invalid path.");
		}
		IPEndPoint iPEndPoint = new IPEndPoint(address, result);
		if (_endpoints.TryGetValue(iPEndPoint, out var value))
		{
			if (value.IsSecure ^ httpListenerPrefix.IsSecure)
			{
				throw new HttpListenerException(87, "Includes an invalid scheme.");
			}
		}
		else
		{
			value = new EndPointListener(iPEndPoint, httpListenerPrefix.IsSecure, listener.CertificateFolderPath, listener.SslConfiguration, listener.ReuseAddress);
			_endpoints.Add(iPEndPoint, value);
		}
		value.AddPrefix(httpListenerPrefix, listener);
	}

	private static IPAddress convertToIPAddress(string hostname)
	{
		if (!(hostname == "*") && !(hostname == "+"))
		{
			return hostname.ToIPAddress();
		}
		return IPAddress.Any;
	}

	private static void removePrefix(string uriPrefix, HttpListener listener)
	{
		HttpListenerPrefix httpListenerPrefix = new HttpListenerPrefix(uriPrefix);
		IPAddress address = convertToIPAddress(httpListenerPrefix.Host);
		if (!address.IsLocal() || !int.TryParse(httpListenerPrefix.Port, out var result) || !result.IsPortNumber())
		{
			return;
		}
		string path = httpListenerPrefix.Path;
		if (path.IndexOf('%') == -1 && path.IndexOf("//", StringComparison.Ordinal) == -1)
		{
			IPEndPoint key = new IPEndPoint(address, result);
			if (_endpoints.TryGetValue(key, out var value) && !(value.IsSecure ^ httpListenerPrefix.IsSecure))
			{
				value.RemovePrefix(httpListenerPrefix, listener);
			}
		}
	}

	internal static bool RemoveEndPoint(IPEndPoint endpoint)
	{
		lock (((ICollection)_endpoints).SyncRoot)
		{
			if (!_endpoints.TryGetValue(endpoint, out var value))
			{
				return false;
			}
			_endpoints.Remove(endpoint);
			value.Close();
			return true;
		}
	}

	public static void AddListener(HttpListener listener)
	{
		List<string> list = new List<string>();
		lock (((ICollection)_endpoints).SyncRoot)
		{
			try
			{
				foreach (string prefix in listener.Prefixes)
				{
					addPrefix(prefix, listener);
					list.Add(prefix);
				}
			}
			catch
			{
				foreach (string item in list)
				{
					removePrefix(item, listener);
				}
				throw;
			}
		}
	}

	public static void AddPrefix(string uriPrefix, HttpListener listener)
	{
		lock (((ICollection)_endpoints).SyncRoot)
		{
			addPrefix(uriPrefix, listener);
		}
	}

	public static void RemoveListener(HttpListener listener)
	{
		lock (((ICollection)_endpoints).SyncRoot)
		{
			foreach (string prefix in listener.Prefixes)
			{
				removePrefix(prefix, listener);
			}
		}
	}

	public static void RemovePrefix(string uriPrefix, HttpListener listener)
	{
		lock (((ICollection)_endpoints).SyncRoot)
		{
			removePrefix(uriPrefix, listener);
		}
	}
}
