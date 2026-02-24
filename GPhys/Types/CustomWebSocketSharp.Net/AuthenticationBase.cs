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
using System.Collections.Specialized;
using System.Text;

namespace CustomWebSocketSharp.Net;

internal abstract class AuthenticationBase
{
	private AuthenticationSchemes _scheme;

	internal NameValueCollection Parameters;

	public string Algorithm => Parameters["algorithm"];

	public string Nonce => Parameters["nonce"];

	public string Opaque => Parameters["opaque"];

	public string Qop => Parameters["qop"];

	public string Realm => Parameters["realm"];

	public AuthenticationSchemes Scheme => _scheme;

	protected AuthenticationBase(AuthenticationSchemes scheme, NameValueCollection parameters)
	{
		_scheme = scheme;
		Parameters = parameters;
	}

	internal static string CreateNonceValue()
	{
		byte[] array = new byte[16];
		new Random().NextBytes(array);
		StringBuilder stringBuilder = new StringBuilder(32);
		byte[] array2 = array;
		foreach (byte b in array2)
		{
			stringBuilder.Append(b.ToString("x2"));
		}
		return stringBuilder.ToString();
	}

	internal static NameValueCollection ParseParameters(string value)
	{
		NameValueCollection nameValueCollection = new NameValueCollection();
		foreach (string item in value.SplitHeaderValue(','))
		{
			int num = item.IndexOf('=');
			string name = ((num > 0) ? item.Substring(0, num).Trim() : null);
			string value2 = ((num < 0) ? item.Trim().Trim('"') : ((num < item.Length - 1) ? item.Substring(num + 1).Trim().Trim('"') : string.Empty));
			nameValueCollection.Add(name, value2);
		}
		return nameValueCollection;
	}

	internal abstract string ToBasicString();

	internal abstract string ToDigestString();

	public override string ToString()
	{
		if (_scheme != AuthenticationSchemes.Basic)
		{
			if (_scheme != AuthenticationSchemes.Digest)
			{
				return string.Empty;
			}
			return ToDigestString();
		}
		return ToBasicString();
	}
}
