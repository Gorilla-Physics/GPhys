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

namespace CustomWebSocketSharp.Net;

public class NetworkCredential
{
	private string _domain;

	private string _password;

	private string[] _roles;

	private string _userName;

	public string Domain
	{
		get
		{
			return _domain ?? string.Empty;
		}
		internal set
		{
			_domain = value;
		}
	}

	public string Password
	{
		get
		{
			return _password ?? string.Empty;
		}
		internal set
		{
			_password = value;
		}
	}

	public string[] Roles
	{
		get
		{
			return _roles ?? (_roles = new string[0]);
		}
		internal set
		{
			_roles = value;
		}
	}

	public string UserName
	{
		get
		{
			return _userName;
		}
		internal set
		{
			_userName = value;
		}
	}

	public NetworkCredential(string userName, string password)
		: this(userName, password, (string)null, (string[])null)
	{
	}

	public NetworkCredential(string userName, string password, string domain, params string[] roles)
	{
		if (userName == null)
		{
			throw new ArgumentNullException("userName");
		}
		if (userName.Length == 0)
		{
			throw new ArgumentException("An empty string.", "userName");
		}
		_userName = userName;
		_password = password;
		_domain = domain;
		_roles = roles;
	}
}
