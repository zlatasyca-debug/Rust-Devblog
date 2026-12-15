using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Rust_Devblog;

public partial class MainWindow : Window, IComponentConnector, IStyleConnector
{
	private List<BuildGroup> _serverBuilds = new List<BuildGroup>();

	private List<BuildGroup> _clientBuilds = new List<BuildGroup>();

	private SteamManager _steamManager;

	private readonly HttpClient _httpClient;

	private bool _isDownloading;

	private bool _isInitializingCombo;

	private string _customDownloadPath = "";

	public MainWindow()
	{
		InitializeComponent();
		SetWindowIcon();
		LoadAndGroupJsonData();
		_httpClient = new HttpClient();
		_httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) SteamDepotDownloader/1.0");
		_httpClient.Timeout = TimeSpan.FromMinutes(5L);
		LocalizationManager.OnLanguageChanged += UpdateLocalizedUI;
		_steamManager = new SteamManager();
		SteamManager steamManager = _steamManager;
		steamManager.OnLog = (Action<string>)Delegate.Combine(steamManager.OnLog, new Action<string>(AppendLog));
		_steamManager.OnConnected = () =>
		{
			((DispatcherObject)this).Dispatcher.BeginInvoke((Delegate)(Action)(() =>
			{
				UpdateSelectionUI();
				DotSteamStatus.Fill = new SolidColorBrush(Color.FromRgb(16, 185, 129));
				TxtSteamBadge.Text = LocalizationManager.Get("SteamStatusConnected");
			}), (DispatcherPriority)4, Array.Empty<object>());
		};
		Task.Run(() =>
		{
			_steamManager.Connect();
		});
		UpdateLocalizedUI();
	}

	private void SetWindowIcon()
	{
		try
		{
			try
			{
				Icon = BitmapFrame.Create(new Uri("pack://application:,,,/rc.ico", UriKind.Absolute));
				return;
			}
			catch
			{
			}

			string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
			string[] candidatePaths = new[]
			{
				Path.Combine(baseDirectory, "rc.ico"),
				Path.Combine(baseDirectory, "RC.ico"),
				Path.Combine(baseDirectory, "..", "..", "..", "rc.ico"),
				Path.Combine(baseDirectory, "..", "..", "..", "RC.ico"),
				Path.Combine(baseDirectory, "..", "..", "..", "Rust_Devblog", "rc.ico")
			};

			foreach (string candidate in candidatePaths)
			{
				if (File.Exists(candidate))
				{
					Icon = BitmapFrame.Create(new Uri(candidate, UriKind.Absolute));
					return;
				}
			}
		}
		catch
		{
		}
	}

	private void UpdateLocalizedUI()
	{
		Title = LocalizationManager.Get("WindowTitleMain");
		if (BtnOpenDownloads != null)
		{
			BtnOpenDownloads.Content = LocalizationManager.Get("BtnOpenDownloads");
			BtnOpenDownloads.ToolTip = LocalizationManager.Get("BtnOpenDownloadsToolTip");
		}
		if (BtnStartBatGenerator != null)
		{
			BtnStartBatGenerator.Content = LocalizationManager.Get("BtnStartBatGenerator");
			BtnStartBatGenerator.ToolTip = LocalizationManager.Get("StartBatTitle");
		}
		if (BtnDiscord != null)
		{
			BtnDiscord.Content = LocalizationManager.Get("BtnDiscord");
			BtnDiscord.ToolTip = LocalizationManager.Get("BtnDiscordToolTip");
		}
		if (BtnPatchAppId != null)
		{
			BtnPatchAppId.Content = LocalizationManager.Get("BtnPatchAppId");
			BtnPatchAppId.ToolTip = LocalizationManager.Get("BtnPatchAppIdToolTip");
		}
		if (BtnOxide != null)
		{
			BtnOxide.Content = LocalizationManager.Get("BtnOxide");
			BtnOxide.ToolTip = LocalizationManager.Get("BtnOxideToolTip");
		}
		if (BtnRustCoreSite != null)
		{
			BtnRustCoreSite.Content = LocalizationManager.Get("BtnRustCoreSite");
			BtnRustCoreSite.ToolTip = LocalizationManager.Get("BtnRustCoreSiteToolTip");
		}
		if (TxtFooterSignature != null)
		{
			TxtFooterSignature.Text = LocalizationManager.Get("FooterSignature");
		}
		if (TxtBuildsHeader != null)
		{
			TxtBuildsHeader.Text = LocalizationManager.Get("BuildsHeader");
			TxtBuildsHeader.ToolTip = LocalizationManager.Get("BuildsHeaderToolTip");
		}
		if (ListBuilds != null)
		{
			ListBuilds.ToolTip = LocalizationManager.Get("BuildsHeaderToolTip");
		}
		if (TxtSearchBuilds != null)
		{
			TxtSearchBuilds.ToolTip = LocalizationManager.Get("SearchToolTip");
			TxtSearchBuilds.Tag = LocalizationManager.Get("SearchPlaceholder");
		}
		if (TxtTerminalHeader != null)
		{
			TxtTerminalHeader.Text = LocalizationManager.Get("TerminalHeader");
		}
		if (BtnCopyLog != null)
		{
			BtnCopyLog.Content = LocalizationManager.Get("BtnCopyLog");
			BtnCopyLog.ToolTip = LocalizationManager.Get("BtnCopyLogToolTip");
		}
		if (BtnClearLog != null)
		{
			BtnClearLog.Content = LocalizationManager.Get("BtnClearLog");
			BtnClearLog.ToolTip = LocalizationManager.Get("BtnClearLogToolTip");
		}
		if (CmbDownloadDrive != null)
		{
			CmbDownloadDrive.ToolTip = LocalizationManager.Get("DownloadPathToolTip");
		}
		if (ChkServerWin != null)
		{
			ChkServerWin.Content = LocalizationManager.Get("ChkServerWin");
		}
		if (ChkServerLinux != null)
		{
			ChkServerLinux.Content = LocalizationManager.Get("ChkServerLinux");
		}
		if (ChkClientWin != null)
		{
			ChkClientWin.Content = LocalizationManager.Get("ChkClientWin");
		}
		if (ChkClientMac != null)
		{
			ChkClientMac.Content = LocalizationManager.Get("ChkClientMac");
		}
		if (TabServer != null)
		{
			TabServer.Content = LocalizationManager.Get("TabServer");
		}
		if (TabClient != null)
		{
			TabClient.Content = LocalizationManager.Get("TabClient");
		}
		if (TxtDownloadPathLabel != null)
		{
			TxtDownloadPathLabel.Text = LocalizationManager.Get("DownloadPathLabel");
		}
		InitializeDownloadDriveCombo();
		UpdateDisplayedBuilds();
		ListBuilds?.Items.Refresh();
		if (TxtSteamBadge != null)
		{
			if (_steamManager != null && _steamManager.IsConnected)
			{
				TxtSteamBadge.Text = LocalizationManager.Get("SteamStatusConnected");
			}
			else
			{
				TxtSteamBadge.Text = LocalizationManager.Get("SteamStatusConnecting");
			}
		}
		UpdateSelectionUI();
	}

	private void SetControlsEnabled(bool enabled)
	{
		if (BtnDownload != null)
		{
			BtnDownload.IsEnabled = enabled && CanDownloadSelected();
		}
		if (ListBuilds != null)
		{
			ListBuilds.IsEnabled = enabled;
		}
		if (BtnOpenDownloads != null)
		{
			BtnOpenDownloads.IsEnabled = enabled;
		}
		if (BtnStartBatGenerator != null)
		{
			BtnStartBatGenerator.IsEnabled = enabled;
		}
		if (BtnPatchAppId != null)
		{
			BtnPatchAppId.IsEnabled = enabled;
		}
		if (TxtSearchBuilds != null)
		{
			TxtSearchBuilds.IsEnabled = enabled;
		}
		if (CmbLanguage != null)
		{
			CmbLanguage.IsEnabled = enabled;
		}
		if (ChkServerWin != null)
		{
			ChkServerWin.IsEnabled = enabled;
		}
		if (ChkServerLinux != null)
		{
			ChkServerLinux.IsEnabled = enabled;
		}
		if (ChkClientWin != null)
		{
			ChkClientWin.IsEnabled = enabled;
		}
		if (ChkClientMac != null)
		{
			ChkClientMac.IsEnabled = enabled;
		}
		if (CmbDownloadDrive != null)
		{
			CmbDownloadDrive.IsEnabled = enabled;
		}
	}

	private bool CanDownloadSelected()
	{
		if (_isDownloading)
		{
			return false;
		}
		if (ListBuilds == null)
		{
			return false;
		}
		if (!((TabServer == null || TabServer.IsChecked != true) ? ((ChkClientWin != null && ChkClientWin.IsChecked == true) || (ChkClientMac != null && ChkClientMac.IsChecked == true)) : ((ChkServerWin != null && ChkServerWin.IsChecked == true) || (ChkServerLinux != null && ChkServerLinux.IsChecked == true))))
		{
			return false;
		}
		if (ListBuilds.SelectedItems.Cast<BuildGroup>().ToList().Count > 0 && _steamManager != null)
		{
			return _steamManager.IsConnected;
		}
		return false;
	}

	private void UpdateSelectionUI()
	{
		if (ListBuilds == null || BtnDownload == null)
		{
			return;
		}
		if (_isDownloading)
		{
			BtnDownload.IsEnabled = false;
			return;
		}
		bool flag = ((TabServer == null || TabServer.IsChecked != true) ? ((ChkClientWin != null && ChkClientWin.IsChecked == true) || (ChkClientMac != null && ChkClientMac.IsChecked == true)) : ((ChkServerWin != null && ChkServerWin.IsChecked == true) || (ChkServerLinux != null && ChkServerLinux.IsChecked == true)));
		List<BuildGroup> list = ListBuilds.SelectedItems.Cast<BuildGroup>().ToList();
		if (!flag)
		{
			BtnDownload.IsEnabled = false;
			return;
		}
		bool isServerTab = TabServer != null && TabServer.IsChecked == true;
		bool isEnabled = list.Count > 0 && _steamManager != null && _steamManager.IsConnected;
		BtnDownload.IsEnabled = isEnabled;
		if (list.Count <= 1)
		{
			BtnDownload.Content = LocalizationManager.Get(isServerTab ? "BtnDownloadServer" : "BtnDownload");
			return;
		}
		BtnDownload.Content = LocalizationManager.Get(isServerTab ? "BtnDownloadServerMultiple" : "BtnDownloadMultiple", list.Count);
	}

	private void ChkPlatform_Changed(object sender, RoutedEventArgs e)
	{
		UpdateSelectionUI();
	}

	private void CmbLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (CmbLanguage.SelectedItem is ComboBoxItem { Tag: string tag })
		{
			LocalizationManager.SetLanguage(tag);
		}
	}

	private void BtnDiscord_Click(object sender, RoutedEventArgs e)
	{
		string fileName = "https://discord.gg/3GpsR6dxVM";
		try
		{
			Process.Start(new ProcessStartInfo
			{
				FileName = fileName,
				UseShellExecute = true
			});
			AppendLog(LocalizationManager.Get("LogDiscordOpened"));
		}
		catch (Exception ex)
		{
			AppendLog(LocalizationManager.Get("LogDiscordError", ex.Message));
		}
	}

	private void BtnPatchAppId_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			PatcherWindow patcherWindow = new PatcherWindow();
			patcherWindow.Owner = this;
			patcherWindow.OnLog = (string msg) =>
			{
				AppendLog(msg);
			};
			patcherWindow.ShowDialog();
		}
		catch (Exception ex)
		{
			AppendLog(LocalizationManager.Get("LogPatcherOpenError", ex.Message));
		}
	}

	private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
	{
		if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed && Mouse.LeftButton == MouseButtonState.Pressed)
		{
			e.Handled = true;
			try
			{
				DragMove();
			}
			catch
			{
			}
		}
	}

	private void BtnMinimize_Click(object sender, RoutedEventArgs e)
	{
		WindowState = WindowState.Minimized;
	}

	protected override void OnClosing(CancelEventArgs e)
	{
		LocalizationManager.OnLanguageChanged -= UpdateLocalizedUI;
		base.OnClosing(e);
	}

	private void BtnClose_Click(object sender, RoutedEventArgs e)
	{
		Close();
	}

	private void BtnOxide_Click(object sender, RoutedEventArgs e)
	{
		string fileName = "https://github.com/OxideMod/Oxide.Rust/releases";
		try
		{
			Process.Start(new ProcessStartInfo
			{
				FileName = fileName,
				UseShellExecute = true
			});
			AppendLog(LocalizationManager.Get("LogOxideOpen"));
		}
		catch (Exception ex)
		{
			AppendLog(LocalizationManager.Get("LogOxideOpenError", ex.Message));
		}
	}

	private void BtnRustCoreSite_Click(object sender, RoutedEventArgs e)
	{
		string fileName = "https://rustcore.top";
		try
		{
			Process.Start(new ProcessStartInfo
			{
				FileName = fileName,
				UseShellExecute = true
			});
			AppendLog(LocalizationManager.Get("LogRustCoreOpen"));
		}
		catch (Exception ex)
		{
			AppendLog(LocalizationManager.Get("LogRustCoreOpenError", ex.Message));
		}
	}

	private void OxideBadge_MouseDown(object sender, MouseButtonEventArgs e)
	{
		e.Handled = true;
		if (sender is FrameworkElement { DataContext: BuildGroup { HasOxide: not false, Oxide: not null } dataContext })
		{
			string tag = dataContext.Oxide.Tag;
			string fileName = ((string.IsNullOrWhiteSpace(tag) || tag == "latest") ? "https://github.com/OxideMod/Oxide.Rust/releases/latest" : ("https://github.com/OxideMod/Oxide.Rust/releases/tag/" + tag));
			try
			{
				Process.Start(new ProcessStartInfo
				{
					FileName = fileName,
					UseShellExecute = true
				});
				AppendLog(LocalizationManager.Get("LogOxideTagOpen", tag));
			}
			catch (Exception ex)
			{
				AppendLog(LocalizationManager.Get("LogOxideOpenError", ex.Message));
			}
		}
	}

	private string GetSelectedDownloadPath()
	{
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
		if (CmbDownloadDrive != null && CmbDownloadDrive.SelectedItem is ComboBoxItem { Tag: string tag } && !string.IsNullOrWhiteSpace(tag))
		{
			if (tag == "CUSTOM")
			{
				if (string.IsNullOrWhiteSpace(_customDownloadPath) || !Directory.Exists(_customDownloadPath))
				{
					return folderPath;
				}
				return _customDownloadPath;
			}
			return tag;
		}
		return folderPath;
	}

	private void InitializeDownloadDriveCombo()
	{
		if (CmbDownloadDrive == null)
		{
			return;
		}
		_isInitializingCombo = true;
		try
		{
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
			int selectedIndex = CmbDownloadDrive.SelectedIndex;
			CmbDownloadDrive.Items.Clear();
			ComboBoxItem newItem = new ComboBoxItem
			{
				Content = LocalizationManager.Get("DesktopOption"),
				Tag = folderPath
			};
			CmbDownloadDrive.Items.Add(newItem);
			try
			{
				DriveInfo[] drives = DriveInfo.GetDrives();
				foreach (DriveInfo driveInfo in drives)
				{
					if (driveInfo.IsReady)
					{
						string text = driveInfo.Name.TrimEnd('\\');
						ComboBoxItem comboBoxItem = new ComboBoxItem();
						comboBoxItem.Content = LocalizationManager.Get("DriveOption", text);
						comboBoxItem.Tag = driveInfo.RootDirectory.FullName;
						ComboBoxItem newItem2 = comboBoxItem;
						CmbDownloadDrive.Items.Add(newItem2);
					}
				}
			}
			catch
			{
			}
			ComboBoxItem newItem3 = new ComboBoxItem
			{
				Content = (string.IsNullOrWhiteSpace(_customDownloadPath) ? LocalizationManager.Get("BrowseOption") : Path.GetFileName(_customDownloadPath.TrimEnd('\\'))),
				Tag = "CUSTOM"
			};
			CmbDownloadDrive.Items.Add(newItem3);
			if (selectedIndex >= 0 && selectedIndex < CmbDownloadDrive.Items.Count)
			{
				CmbDownloadDrive.SelectedIndex = selectedIndex;
			}
			else
			{
				CmbDownloadDrive.SelectedIndex = 0;
			}
		}
		finally
		{
			_isInitializingCombo = false;
		}
	}

	private void CmbDownloadDrive_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_isInitializingCombo || CmbDownloadDrive == null || !(CmbDownloadDrive.SelectedItem is ComboBoxItem { Tag: string tag } comboBoxItem) || !(tag == "CUSTOM"))
		{
			return;
		}
		try
		{
			OpenFolderDialog openFolderDialog = new OpenFolderDialog
			{
				Title = LocalizationManager.Get("DownloadPathToolTip")
			};
			if (openFolderDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(openFolderDialog.FolderName))
			{
				_customDownloadPath = openFolderDialog.FolderName;
				comboBoxItem.Content = Path.GetFileName(_customDownloadPath.TrimEnd('\\'));
			}
			else if (string.IsNullOrWhiteSpace(_customDownloadPath))
			{
				CmbDownloadDrive.SelectedIndex = 0;
			}
		}
		catch
		{
			CmbDownloadDrive.SelectedIndex = 0;
		}
	}

	private void BtnOpenDownloads_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			string text = GetSelectedDownloadPath();
			if (string.IsNullOrWhiteSpace(text) || !Directory.Exists(text))
			{
				text = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
			}
			string text2 = (text.EndsWith("Downloads", StringComparison.OrdinalIgnoreCase) ? text : Path.Combine(text, "Downloads"));
			Directory.CreateDirectory(text2);
			Process.Start(new ProcessStartInfo
			{
				FileName = text2,
				UseShellExecute = true
			});
			AppendLog(LocalizationManager.Get("LogDownloadsOpened"));
		}
		catch (Exception ex)
		{
			AppendLog(LocalizationManager.Get("LogFolderOpenError", ex.Message));
		}
	}

	private void BtnStartBatGenerator_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			StartBatWindow startBatWindow = new StartBatWindow();
			startBatWindow.Owner = this;
			startBatWindow.OnLog = (string msg) =>
			{
				AppendLog(msg);
			};
			startBatWindow.ShowDialog();
		}
		catch (Exception ex)
		{
			AppendLog(LocalizationManager.Get("LogStartBatOpenError", ex.Message));
		}
	}

	private void UpdateDisplayedBuilds()
	{
		if (ListBuilds == null)
		{
			return;
		}
		bool flag = TabServer != null && TabServer.IsChecked == true;
		List<BuildGroup> list = (flag ? _serverBuilds : _clientBuilds) ?? new List<BuildGroup>();
		if (TxtBuildsHeader != null)
		{
			TxtBuildsHeader.Text = (flag ? LocalizationManager.Get("BuildsHeaderServer") : LocalizationManager.Get("BuildsHeaderClient"));
		}
		if (PnlServerPlatforms != null)
		{
			PnlServerPlatforms.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
		}
		if (PnlClientPlatforms != null)
		{
			PnlClientPlatforms.Visibility = (flag ? Visibility.Collapsed : Visibility.Visible);
		}
		string query = TxtSearchBuilds?.Text?.Trim().ToLowerInvariant() ?? "";
		if (string.IsNullOrEmpty(query))
		{
			ListBuilds.ItemsSource = list;
		}
		else
		{
			ListBuilds.ItemsSource = list.Where((BuildGroup b) => b != null && ((!string.IsNullOrEmpty(b.DateLabel) && b.DateLabel.ToLowerInvariant().Contains(query)) || (!string.IsNullOrEmpty(b.DevblogTitle) && b.DevblogTitle.ToLowerInvariant().Contains(query)) || (!string.IsNullOrEmpty(b.DevblogDate) && b.DevblogDate.ToLowerInvariant().Contains(query)) || (!string.IsNullOrEmpty(b.Protocol) && b.Protocol.ToLowerInvariant().Contains(query)))).ToList();
		}
		UpdateSelectionUI();
	}

	private void Tab_SelectionChanged(object sender, RoutedEventArgs e)
	{
		UpdateDisplayedBuilds();
	}

	private void LoadAndGroupJsonData()
	{
		try
		{
			string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
			string serverJson = ReadDataFile(baseDirectory, "Server.json", "{}");
			string oxideJson = ReadDataFile(baseDirectory, "Oxide.json", "{}");
			string clientJson = ReadDataFile(baseDirectory, "Client.json", "{}");
			string protocolJson = ReadDataFile(baseDirectory, "Protocol.json", "{}");
			string devblogsJson = ReadDataFile(baseDirectory, "Devblogs.json", "[]");

			_serverBuilds = JsonParser.ParseServerBuilds(serverJson, oxideJson, protocolJson, devblogsJson);
			_clientBuilds = JsonParser.ParseClientBuilds(clientJson, protocolJson, devblogsJson);
			UpdateDisplayedBuilds();
			AppendLog(LocalizationManager.Get("LogLoadedData", _serverBuilds.Count + _clientBuilds.Count));
		}
		catch (Exception ex)
		{
			AppendLog(LocalizationManager.Get("LogDataReadError", ex.Message));
		}
	}

	private static string ReadDataFile(string baseDirectory, string fileName, string fallback)
	{
		// 1. Все базы данных встроены непосредственно внутрь EXE (Embedded Resources)
		try
		{
			Assembly assembly = Assembly.GetExecutingAssembly();
			string[] resourceNames = assembly.GetManifestResourceNames();
			string? resName = resourceNames.FirstOrDefault(n => n.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));
			if (resName != null)
			{
				using Stream? stream = assembly.GetManifestResourceStream(resName);
				if (stream != null)
				{
					using StreamReader reader = new StreamReader(stream);
					return reader.ReadToEnd();
				}
			}
		}
		catch { }

		// 2. Если запуск в режиме разработки - проверка внешнего файла
		string path = ResolveDataFilePath(baseDirectory, fileName);
		if (File.Exists(path))
		{
			try
			{
				return File.ReadAllText(path);
			}
			catch { }
		}

		return fallback;
	}

	private static string ResolveDataFilePath(string baseDirectory, string fileName)
	{
		string[] searchPaths = new[]
		{
			Path.Combine(baseDirectory, "data", fileName),
			Path.Combine(baseDirectory, "..", "..", "..", "data", fileName),
			Path.Combine(baseDirectory, "..", "..", "..", "..", "data", fileName),
			Path.Combine(Directory.GetCurrentDirectory(), "data", fileName),
			Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", fileName)
		};

		foreach (string p in searchPaths)
		{
			if (File.Exists(p))
			{
				return Path.GetFullPath(p);
			}
		}

		return Path.Combine(baseDirectory, "data", fileName);
	}

	private void TxtSearchBuilds_TextChanged(object sender, TextChangedEventArgs e)
	{
		UpdateDisplayedBuilds();
	}

	private void ListBuilds_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		UpdateSelectionUI();
	}

	private void BtnCopyLog_Click(object sender, RoutedEventArgs e)
	{
		if (!string.IsNullOrEmpty(TxtLog.Text))
		{
			Clipboard.SetText(TxtLog.Text);
			AppendLog(LocalizationManager.Get("LogCopy"));
		}
	}

	private void BtnClearLog_Click(object sender, RoutedEventArgs e)
	{
		TxtLog.Clear();
	}

	private void BtnDownload_Click(object sender, RoutedEventArgs e)
	{
		List<BuildGroup> list = ListBuilds.SelectedItems.Cast<BuildGroup>().ToList();
		if (list.Count == 0)
		{
			return;
		}
		if (!_steamManager.IsConnected)
		{
			RustMessageBox.Show(LocalizationManager.Get("NoSteamConnection"), LocalizationManager.Get("ErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Exclamation, this);
			return;
		}
		string text = GetSelectedDownloadPath();
		if (string.IsNullOrWhiteSpace(text) || !Directory.Exists(text))
		{
			text = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
		}
		string path = (text.EndsWith("Downloads", StringComparison.OrdinalIgnoreCase) ? text : Path.Combine(text, "Downloads"));
		bool flag = TabServer != null && TabServer.IsChecked == true;
		bool flag2 = flag && ChkServerWin.IsChecked == true;
		bool flag3 = flag && ChkServerLinux.IsChecked == true;
		bool flag4 = !flag && ChkClientWin.IsChecked == true;
		bool flag5 = !flag && ChkClientMac.IsChecked == true;
		foreach (BuildGroup item in list)
		{
			string shortDate = ExtractDateOnly(item.DateLabel);
			string text2 = (item.HasDevblogTitle ? item.DevblogTitle : shortDate);
			string path2 = SanitizeBuildFolderName(text2, shortDate);
			string text3 = Path.Combine(path, path2);
			List<DownloadPlatformTask> list2 = new List<DownloadPlatformTask>();
			if (flag)
			{
				if (flag2)
				{
					List<DepotInfo> list3 = (from d in item.Depots
						where d.Type == "Server" || d.Type == "ServerCommon"
						group d by d.DepotId into g
						select g.First()).ToList();
					if (list3.Count > 0)
					{
						list2.Add(new DownloadPlatformTask
						{
							PlatformName = "Windows Server",
							PlatformKey = "PlatformWindowsServer",
							TargetDirectory = Path.Combine(text3, "Windows Server"),
							Depots = list3,
							DownloadOxideWin = item.HasOxide
						});
					}
				}
				if (flag3)
				{
					List<DepotInfo> list4 = (from d in item.Depots
						where d.Type == "ServerLinux" || d.Type == "ServerCommon"
						group d by d.DepotId into g
						select g.First()).ToList();
					if (list4.Count > 0)
					{
						list2.Add(new DownloadPlatformTask
						{
							PlatformName = "Linux Server",
							PlatformKey = "PlatformLinuxServer",
							TargetDirectory = Path.Combine(text3, "Linux Server"),
							Depots = list4,
							DownloadOxideLinux = item.HasOxide
						});
					}
				}
			}
			else
			{
				if (flag4)
				{
					List<DepotInfo> list5 = (from d in item.Depots
						where d.Type == "Client" || d.Type == "ClientCommon"
						group d by d.DepotId into g
						select g.First()).ToList();
					if (list5.Count > 0)
					{
						list2.Add(new DownloadPlatformTask
						{
							PlatformName = "Windows Client",
							PlatformKey = "PlatformWindowsClient",
							TargetDirectory = Path.Combine(text3, "Windows Client"),
							Depots = list5
						});
					}
				}
				if (flag5)
				{
					List<DepotInfo> list6 = (from d in item.Depots
						where d.Type == "ClientMacOs" || d.Type == "ClientCommon"
						group d by d.DepotId into g
						select g.First()).ToList();
					if (list6.Count > 0)
					{
						list2.Add(new DownloadPlatformTask
						{
							PlatformName = "Mac OS Client",
							PlatformKey = "PlatformMacClient",
							TargetDirectory = Path.Combine(text3, "Mac OS Client"),
							Depots = list6
						});
					}
				}
			}
			if (list2.Count != 0)
			{
				DownloadProgressWindow downloadProgressWindow = new DownloadProgressWindow(item, list2, text3, _steamManager, _httpClient);
				downloadProgressWindow.Owner = this;
				downloadProgressWindow.Show();
				AppendLog(LocalizationManager.Get("LogDownloadSpawned", item.HeadingText));
			}
		}
	}

	private static string ExtractDateOnly(string dateLabel)
	{
		if (string.IsNullOrWhiteSpace(dateLabel))
		{
			return "";
		}

		// Формат DateLabel: "8 May 2026 – 10:53:18 UTC" -> "8 May 2026"
		int sepIdx = dateLabel.IndexOfAny(new[] { '\u2013', '\u2014' });
		if (sepIdx < 0)
		{
			sepIdx = dateLabel.IndexOf(" - ", StringComparison.Ordinal);
		}
		if (sepIdx > 0)
		{
			return dateLabel.Substring(0, sepIdx).Trim();
		}

		return dateLabel.Trim();
	}

	private static string SanitizeBuildFolderName(string rawName, string fallbackDate)
	{
		// Unity/Mono (get_code_base) падает на non-ASCII (напр. длинное тире '–' или эмодзи),
		// а Oxide.Compiler падает при наличии апострофа '\'' в пути.
		string normalized = rawName
			.Replace('\u2013', '-')
			.Replace('\u2014', '-')
			.Replace("'", "");

		char[] invalid = Path.GetInvalidFileNameChars();
		var sb = new System.Text.StringBuilder(normalized.Length);
		foreach (char c in normalized)
		{
			if (c < 32 || c > 126 || Array.IndexOf(invalid, c) >= 0)
			{
				if (Array.IndexOf(invalid, c) >= 0)
				{
					sb.Append('_');
				}
				continue;
			}
			sb.Append(c);
		}

		string cleaned = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), @"\s+", " ").Trim(' ', '.');
		if (!string.IsNullOrWhiteSpace(cleaned))
		{
			return cleaned;
		}

		string fallback = fallbackDate.Replace('\u2013', '-').Replace('\u2014', '-').Replace(':', '_');
		return string.IsNullOrWhiteSpace(fallback) ? "Rust_Build" : fallback.Trim();
	}

	private void AppendLog(string message)
	{
		((DispatcherObject)this).Dispatcher.BeginInvoke((Delegate)(Action)(() =>
		{
			TxtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\n");
			TxtLog.ScrollToEnd();
		}), (DispatcherPriority)4, Array.Empty<object>());
	}
}
