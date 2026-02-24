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

using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;

namespace CustomWebSocketSharp.Net;

public class ServerSslConfiguration : SslConfiguration
{
	private X509Certificate2 _cert;

	private bool _clientCertRequired;

	public bool ClientCertificateRequired
	{
		get
		{
			return _clientCertRequired;
		}
		set
		{
			_clientCertRequired = value;
		}
	}

	public RemoteCertificateValidationCallback ClientCertificateValidationCallback
	{
		get
		{
			return base.CertificateValidationCallback;
		}
		set
		{
			base.CertificateValidationCallback = value;
		}
	}

	public X509Certificate2 ServerCertificate
	{
		get
		{
			return _cert;
		}
		set
		{
			_cert = value;
		}
	}

	public ServerSslConfiguration(X509Certificate2 serverCertificate)
		: this(serverCertificate, clientCertificateRequired: false, SslProtocols.Default, checkCertificateRevocation: false)
	{
	}

	public ServerSslConfiguration(X509Certificate2 serverCertificate, bool clientCertificateRequired, SslProtocols enabledSslProtocols, bool checkCertificateRevocation)
		: base(enabledSslProtocols, checkCertificateRevocation)
	{
		_cert = serverCertificate;
		_clientCertRequired = clientCertificateRequired;
	}
}
