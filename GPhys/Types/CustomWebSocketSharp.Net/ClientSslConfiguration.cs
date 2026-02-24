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

public class ClientSslConfiguration : SslConfiguration
{
	private X509CertificateCollection _certs;

	private string _host;

	public X509CertificateCollection ClientCertificates
	{
		get
		{
			return _certs;
		}
		set
		{
			_certs = value;
		}
	}

	public LocalCertificateSelectionCallback ClientCertificateSelectionCallback
	{
		get
		{
			return base.CertificateSelectionCallback;
		}
		set
		{
			base.CertificateSelectionCallback = value;
		}
	}

	public RemoteCertificateValidationCallback ServerCertificateValidationCallback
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

	public string TargetHost
	{
		get
		{
			return _host;
		}
		set
		{
			_host = value;
		}
	}

	public ClientSslConfiguration(string targetHost)
		: this(targetHost, null, SslProtocols.Default, checkCertificateRevocation: false)
	{
	}

	public ClientSslConfiguration(string targetHost, X509CertificateCollection clientCertificates, SslProtocols enabledSslProtocols, bool checkCertificateRevocation)
		: base(enabledSslProtocols, checkCertificateRevocation)
	{
		_host = targetHost;
		_certs = clientCertificates;
	}
}
