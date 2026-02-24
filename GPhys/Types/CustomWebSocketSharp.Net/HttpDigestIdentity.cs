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

using System.Collections.Specialized;
using System.Security.Principal;

namespace CustomWebSocketSharp.Net;

public class HttpDigestIdentity : GenericIdentity
{
	private NameValueCollection _parameters;

	public string Algorithm => _parameters["algorithm"];

	public string Cnonce => _parameters["cnonce"];

	public string Nc => _parameters["nc"];

	public string Nonce => _parameters["nonce"];

	public string Opaque => _parameters["opaque"];

	public string Qop => _parameters["qop"];

	public string Realm => _parameters["realm"];

	public string Response => _parameters["response"];

	public string Uri => _parameters["uri"];

	internal HttpDigestIdentity(NameValueCollection parameters)
		: base(parameters["username"], "Digest")
	{
		_parameters = parameters;
	}

	internal bool IsValid(string password, string realm, string method, string entity)
	{
		NameValueCollection nameValueCollection = new NameValueCollection(_parameters);
		nameValueCollection["password"] = password;
		nameValueCollection["realm"] = realm;
		nameValueCollection["method"] = method;
		nameValueCollection["entity"] = entity;
		return _parameters["response"] == AuthenticationResponse.CreateRequestDigest(nameValueCollection);
	}
}
