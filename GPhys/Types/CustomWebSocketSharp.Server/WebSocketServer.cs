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
using System.Net;
using System.Net.Sockets;
using System.Security.Principal;
using System.Threading;
using CustomWebSocketSharp.Net;
using CustomWebSocketSharp.Net.WebSockets;

namespace CustomWebSocketSharp.Server;

public class WebSocketServer
{
	private IPAddress _address;

	private bool _allowForwardedRequest;

	private CustomWebSocketSharp.Net.AuthenticationSchemes _authSchemes;

	private static readonly string _defaultRealm;

	private bool _dnsStyle;

	private string _hostname;

	private TcpListener _listener;

	private Logger _log;

	private int _port;

	private string _realm;

	private string _realmInUse;

	private Thread _receiveThread;

	private bool _reuseAddress;

	private bool _secure;

	private WebSocketServiceManager _services;

	private ServerSslConfiguration _sslConfig;

	private ServerSslConfiguration _sslConfigInUse;

	private volatile ServerState _state;

	private object _sync;

	private Func<IIdentity, CustomWebSocketSharp.Net.NetworkCredential> _userCredFinder;

	public IPAddress Address => _address;

	public bool AllowForwardedRequest
	{
		get
		{
			return _allowForwardedRequest;
		}
		set
		{
			if (!canSet(out var message))
			{
				_log.Warn(message);
				return;
			}
			lock (_sync)
			{
				if (!canSet(out message))
				{
					_log.Warn(message);
				}
				else
				{
					_allowForwardedRequest = value;
				}
			}
		}
	}

	public CustomWebSocketSharp.Net.AuthenticationSchemes AuthenticationSchemes
	{
		get
		{
			return _authSchemes;
		}
		set
		{
			if (!canSet(out var message))
			{
				_log.Warn(message);
				return;
			}
			lock (_sync)
			{
				if (!canSet(out message))
				{
					_log.Warn(message);
				}
				else
				{
					_authSchemes = value;
				}
			}
		}
	}

	public bool IsListening => _state == ServerState.Start;

	public bool IsSecure => _secure;

	public bool KeepClean
	{
		get
		{
			return _services.KeepClean;
		}
		set
		{
			if (!canSet(out var message))
			{
				_log.Warn(message);
				return;
			}
			lock (_sync)
			{
				if (!canSet(out message))
				{
					_log.Warn(message);
				}
				else
				{
					_services.KeepClean = value;
				}
			}
		}
	}

	public Logger Log => _log;

	public int Port => _port;

	public string Realm
	{
		get
		{
			return _realm;
		}
		set
		{
			if (!canSet(out var message))
			{
				_log.Warn(message);
				return;
			}
			lock (_sync)
			{
				if (!canSet(out message))
				{
					_log.Warn(message);
				}
				else
				{
					_realm = value;
				}
			}
		}
	}

	public bool ReuseAddress
	{
		get
		{
			return _reuseAddress;
		}
		set
		{
			if (!canSet(out var message))
			{
				_log.Warn(message);
				return;
			}
			lock (_sync)
			{
				if (!canSet(out message))
				{
					_log.Warn(message);
				}
				else
				{
					_reuseAddress = value;
				}
			}
		}
	}

	public ServerSslConfiguration SslConfiguration
	{
		get
		{
			if (_sslConfig == null)
			{
				_sslConfig = new ServerSslConfiguration(null);
			}
			return _sslConfig;
		}
	}

	public Func<IIdentity, CustomWebSocketSharp.Net.NetworkCredential> UserCredentialsFinder
	{
		get
		{
			return _userCredFinder;
		}
		set
		{
			if (!canSet(out var message))
			{
				_log.Warn(message);
				return;
			}
			lock (_sync)
			{
				if (!canSet(out message))
				{
					_log.Warn(message);
				}
				else
				{
					_userCredFinder = value;
				}
			}
		}
	}

	public TimeSpan WaitTime
	{
		get
		{
			return _services.WaitTime;
		}
		set
		{
			if (!value.CheckWaitTime(out var message))
			{
				throw new ArgumentException(message, "value");
			}
			if (!canSet(out message))
			{
				_log.Warn(message);
				return;
			}
			lock (_sync)
			{
				if (!canSet(out message))
				{
					_log.Warn(message);
				}
				else
				{
					_services.WaitTime = value;
				}
			}
		}
	}

	public WebSocketServiceManager WebSocketServices => _services;

	static WebSocketServer()
	{
		_defaultRealm = "SECRET AREA";
	}

	public WebSocketServer()
	{
		IPAddress any = IPAddress.Any;
		init(any.ToString(), any, 80, secure: false);
	}

	public WebSocketServer(int port)
		: this(port, port == 443)
	{
	}

	public WebSocketServer(string url)
	{
		if (url == null)
		{
			throw new ArgumentNullException("url");
		}
		if (url.Length == 0)
		{
			throw new ArgumentException("An empty string.", "url");
		}
		if (!tryCreateUri(url, out var result, out var message))
		{
			throw new ArgumentException(message, "url");
		}
		string dnsSafeHost = result.DnsSafeHost;
		IPAddress iPAddress = dnsSafeHost.ToIPAddress();
		if (iPAddress == null)
		{
			message = "The host part could not be converted to an IP address.";
			throw new ArgumentException(message, "url");
		}
		if (!iPAddress.IsLocal())
		{
			message = "The IP address is not a local IP address.";
			throw new ArgumentException(message, "url");
		}
		init(dnsSafeHost, iPAddress, result.Port, result.Scheme == "wss");
	}

	public WebSocketServer(int port, bool secure)
	{
		if (!port.IsPortNumber())
		{
			string message = "It is less than 1 or greater than 65535.";
			throw new ArgumentOutOfRangeException("port", message);
		}
		IPAddress any = IPAddress.Any;
		init(any.ToString(), any, port, secure);
	}

	public WebSocketServer(IPAddress address, int port)
		: this(address, port, port == 443)
	{
	}

	public WebSocketServer(IPAddress address, int port, bool secure)
	{
		if (address == null)
		{
			throw new ArgumentNullException("address");
		}
		if (!address.IsLocal())
		{
			throw new ArgumentException("Not a local IP address.", "address");
		}
		if (!port.IsPortNumber())
		{
			string message = "It is less than 1 or greater than 65535.";
			throw new ArgumentOutOfRangeException("port", message);
		}
		init(address.ToString(), address, port, secure);
	}

	private void abort()
	{
		lock (_sync)
		{
			if (_state != ServerState.Start)
			{
				return;
			}
			_state = ServerState.ShuttingDown;
		}
		try
		{
			try
			{
				_listener.Stop();
			}
			finally
			{
				_services.Stop(1006, string.Empty);
			}
		}
		catch
		{
		}
		_state = ServerState.Stop;
	}

	private bool canSet(out string message)
	{
		message = null;
		if (_state == ServerState.Start)
		{
			message = "The server has already started.";
			return false;
		}
		if (_state == ServerState.ShuttingDown)
		{
			message = "The server is shutting down.";
			return false;
		}
		return true;
	}

	private bool checkHostNameForRequest(string name)
	{
		if (_dnsStyle && Uri.CheckHostName(name) == UriHostNameType.Dns)
		{
			return name == _hostname;
		}
		return true;
	}

	private bool checkSslConfiguration(ServerSslConfiguration configuration, out string message)
	{
		message = null;
		if (!_secure)
		{
			return true;
		}
		if (configuration == null)
		{
			message = "There is no configuration.";
			return false;
		}
		if (configuration.ServerCertificate == null)
		{
			message = "The configuration has no server certificate.";
			return false;
		}
		return true;
	}

	private string getRealm()
	{
		string realm = _realm;
		if (realm == null || realm.Length <= 0)
		{
			return _defaultRealm;
		}
		return realm;
	}

	private ServerSslConfiguration getSslConfiguration()
	{
		ServerSslConfiguration sslConfig = _sslConfig;
		if (sslConfig == null)
		{
			return null;
		}
		return new ServerSslConfiguration(sslConfig.ServerCertificate, sslConfig.ClientCertificateRequired, sslConfig.EnabledSslProtocols, sslConfig.CheckCertificateRevocation)
		{
			ClientCertificateValidationCallback = sslConfig.ClientCertificateValidationCallback
		};
	}

	private void init(string hostname, IPAddress address, int port, bool secure)
	{
		_hostname = hostname;
		_address = address;
		_port = port;
		_secure = secure;
		_authSchemes = CustomWebSocketSharp.Net.AuthenticationSchemes.Anonymous;
		_dnsStyle = Uri.CheckHostName(hostname) == UriHostNameType.Dns;
		_listener = new TcpListener(address, port);
		_log = new Logger();
		_services = new WebSocketServiceManager(_log);
		_sync = new object();
	}

	private void processRequest(TcpListenerWebSocketContext context)
	{
		Uri requestUri = context.RequestUri;
		if (requestUri == null)
		{
			context.Close(CustomWebSocketSharp.Net.HttpStatusCode.BadRequest);
			return;
		}
		if (!_allowForwardedRequest)
		{
			if (requestUri.Port != _port)
			{
				context.Close(CustomWebSocketSharp.Net.HttpStatusCode.BadRequest);
				return;
			}
			if (!checkHostNameForRequest(requestUri.DnsSafeHost))
			{
				context.Close(CustomWebSocketSharp.Net.HttpStatusCode.NotFound);
				return;
			}
		}
		if (!_services.InternalTryGetServiceHost(requestUri.AbsolutePath, out var host))
		{
			context.Close(CustomWebSocketSharp.Net.HttpStatusCode.NotImplemented);
		}
		else
		{
			host.StartSession(context);
		}
	}

	private void receiveRequest()
	{
		while (true)
		{
			TcpClient cl = null;
			try
			{
				cl = _listener.AcceptTcpClient();
				ThreadPool.QueueUserWorkItem(delegate
				{
					try
					{
						TcpListenerWebSocketContext webSocketContext = cl.GetWebSocketContext(null, _secure, _sslConfigInUse, _log);
						if (webSocketContext.Authenticate(_authSchemes, _realmInUse, _userCredFinder))
						{
							processRequest(webSocketContext);
						}
					}
					catch (Exception ex3)
					{
						_log.Fatal(ex3.Message);
						_log.Debug(ex3.ToString());
						cl.Close();
					}
				});
			}
			catch (SocketException ex)
			{
				if (_state == ServerState.ShuttingDown)
				{
					_log.Info("The receiving is stopped.");
					break;
				}
				_log.Fatal(ex.Message);
				_log.Debug(ex.ToString());
				break;
			}
			catch (Exception ex2)
			{
				_log.Fatal(ex2.Message);
				_log.Debug(ex2.ToString());
				if (cl != null)
				{
					cl.Close();
				}
				break;
			}
		}
		if (_state != ServerState.ShuttingDown)
		{
			abort();
		}
	}

	private void start(ServerSslConfiguration sslConfig)
	{
		if (_state == ServerState.Start)
		{
			_log.Info("The server has already started.");
			return;
		}
		if (_state == ServerState.ShuttingDown)
		{
			_log.Warn("The server is shutting down.");
			return;
		}
		lock (_sync)
		{
			if (_state == ServerState.Start)
			{
				_log.Info("The server has already started.");
				return;
			}
			if (_state == ServerState.ShuttingDown)
			{
				_log.Warn("The server is shutting down.");
				return;
			}
			_sslConfigInUse = sslConfig;
			_realmInUse = getRealm();
			_services.Start();
			try
			{
				startReceiving();
			}
			catch
			{
				_services.Stop(1011, string.Empty);
				throw;
			}
			_state = ServerState.Start;
		}
	}

	private void startReceiving()
	{
		if (_reuseAddress)
		{
			_listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, optionValue: true);
		}
		_listener.Start();
		_receiveThread = new Thread(receiveRequest);
		_receiveThread.IsBackground = true;
		_receiveThread.Start();
	}

	private void stop(ushort code, string reason)
	{
		if (_state == ServerState.Ready)
		{
			_log.Info("The server is not started.");
			return;
		}
		if (_state == ServerState.ShuttingDown)
		{
			_log.Info("The server is shutting down.");
			return;
		}
		if (_state == ServerState.Stop)
		{
			_log.Info("The server has already stopped.");
			return;
		}
		lock (_sync)
		{
			if (_state == ServerState.ShuttingDown)
			{
				_log.Info("The server is shutting down.");
				return;
			}
			if (_state == ServerState.Stop)
			{
				_log.Info("The server has already stopped.");
				return;
			}
			_state = ServerState.ShuttingDown;
		}
		try
		{
			bool flag = false;
			try
			{
				stopReceiving(5000);
			}
			catch
			{
				flag = true;
				throw;
			}
			finally
			{
				try
				{
					_services.Stop(code, reason);
				}
				catch
				{
					if (!flag)
					{
						throw;
					}
				}
			}
		}
		finally
		{
			_state = ServerState.Stop;
		}
	}

	private void stopReceiving(int millisecondsTimeout)
	{
		_listener.Stop();
		_receiveThread.Join(millisecondsTimeout);
	}

	private static bool tryCreateUri(string uriString, out Uri result, out string message)
	{
		if (!uriString.TryCreateWebSocketUri(out result, out message))
		{
			return false;
		}
		if (result.PathAndQuery != "/")
		{
			result = null;
			message = "It includes the path or query component.";
			return false;
		}
		return true;
	}

	[Obsolete("This method will be removed. Use added one instead.")]
	public void AddWebSocketService<TBehavior>(string path, Func<TBehavior> creator) where TBehavior : WebSocketBehavior
	{
		if (path == null)
		{
			throw new ArgumentNullException("path");
		}
		if (creator == null)
		{
			throw new ArgumentNullException("creator");
		}
		if (path.Length == 0)
		{
			throw new ArgumentException("An empty string.", "path");
		}
		if (path[0] != '/')
		{
			throw new ArgumentException("Not an absolute path.", "path");
		}
		if (path.IndexOfAny(new char[2] { '?', '#' }) > -1)
		{
			throw new ArgumentException("It includes either or both query and fragment components.", "path");
		}
		_services.Add(path, creator);
	}

	public void AddWebSocketService<TBehaviorWithNew>(string path) where TBehaviorWithNew : WebSocketBehavior, new()
	{
		_services.AddService<TBehaviorWithNew>(path, null);
	}

	public void AddWebSocketService<TBehaviorWithNew>(string path, Action<TBehaviorWithNew> initializer) where TBehaviorWithNew : WebSocketBehavior, new()
	{
		_services.AddService(path, initializer);
	}

	public bool RemoveWebSocketService(string path)
	{
		return _services.RemoveService(path);
	}

	public void Start()
	{
		ServerSslConfiguration sslConfiguration = getSslConfiguration();
		if (!checkSslConfiguration(sslConfiguration, out var message))
		{
			throw new InvalidOperationException(message);
		}
		start(sslConfiguration);
	}

	public void Stop()
	{
		stop(1005, string.Empty);
	}

	public void Stop(ushort code, string reason)
	{
		if (!WebSocket.CheckParametersForClose(code, reason, client: false, out var message))
		{
			_log.Error(message);
		}
		else
		{
			stop(code, reason);
		}
	}

	public void Stop(CloseStatusCode code, string reason)
	{
		if (!WebSocket.CheckParametersForClose(code, reason, client: false, out var message))
		{
			_log.Error(message);
		}
		else
		{
			stop((ushort)code, reason);
		}
	}
}
