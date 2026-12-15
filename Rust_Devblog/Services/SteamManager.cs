using System;
using SteamKit2;

namespace Rust_Devblog;

public class SteamManager
{
	private SteamClient steamClient;

	private CallbackManager manager;

	private SteamUser steamUser;

	private bool isRunning;

	public Action<string>? OnLog;

	public Action? OnConnected;

	public bool IsConnected { get; private set; }

	public SteamClient Client => steamClient;

	public SteamManager()
	{
		steamClient = new SteamClient();
		if (steamClient.GetHandler<SteamContent>() == null)
		{
			try
			{
				steamClient.AddHandler(new SteamContent());
			}
			catch
			{
			}
		}
		manager = new CallbackManager(steamClient);
		steamUser = steamClient.GetHandler<SteamUser>();
		manager.Subscribe<SteamClient.ConnectedCallback>(OnConnectedCallback);
		manager.Subscribe<SteamClient.DisconnectedCallback>(OnDisconnected);
		manager.Subscribe<SteamUser.LoggedOnCallback>(OnLoggedOn);
	}

	public void Connect()
	{
		isRunning = true;
		OnLog?.Invoke(LocalizationManager.Get("LogSteamConnecting"));
		steamClient.Connect();
		while (isRunning)
		{
			manager.RunWaitCallbacks(TimeSpan.FromSeconds(1L));
		}
	}

	public void Disconnect()
	{
		isRunning = false;
		steamClient.Disconnect();
	}

	private void OnConnectedCallback(SteamClient.ConnectedCallback callback)
	{
		OnLog?.Invoke(LocalizationManager.Get("LogSteamConnectedLogon"));
		steamUser.LogOnAnonymous();
	}

	private void OnDisconnected(SteamClient.DisconnectedCallback callback)
	{
		OnLog?.Invoke(LocalizationManager.Get("LogSteamDisconnected"));
		IsConnected = false;
		isRunning = false;
	}

	private void OnLoggedOn(SteamUser.LoggedOnCallback callback)
	{
		if (callback.Result != EResult.OK)
		{
			OnLog?.Invoke(LocalizationManager.Get("LogSteamLoginError", callback.Result));
			isRunning = false;
		}
		else
		{
			OnLog?.Invoke(LocalizationManager.Get("LogSteamLogonSuccess"));
			IsConnected = true;
			OnConnected?.Invoke();
		}
	}
}
