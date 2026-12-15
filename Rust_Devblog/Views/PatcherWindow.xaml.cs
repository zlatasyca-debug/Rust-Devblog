using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Rust_Devblog;

public partial class PatcherWindow : Window, IComponentConnector
{
	private readonly List<string> _discoveredServerPaths = new List<string>();

	private readonly List<string> _discoveredClientPaths = new List<string>();

	public Action<string>? OnLog;

	public PatcherWindow()
	{
		InitializeComponent();
		SetWindowIcon();
		ScanFolders();
		UpdateLocalizedUI();
		LocalizationManager.OnLanguageChanged += UpdateLocalizedUI;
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
		Title = LocalizationManager.Get("PatcherWindowTitle");
		TxtTitle.Text = LocalizationManager.Get("PatcherWindowTitle");
		TabServer.Content = LocalizationManager.Get("TabServer");
		TabClient.Content = LocalizationManager.Get("TabClient");
		bool isServer = TabServer != null && TabServer.IsChecked == true;
		TxtSelectLabel.Text = isServer ? LocalizationManager.Get("PatcherHeaderServer") : LocalizationManager.Get("PatcherHeaderClient");
		BtnApplyPatch.Content = LocalizationManager.Get("PatcherBtnPatch");
		BtnCancel.Content = LocalizationManager.Get("StartBatBtnCancel");
		BtnBrowseFolder.Content = LocalizationManager.Get("StartBatBtnBrowse");
		if (LblDetectedAppId != null) LblDetectedAppId.Text = LocalizationManager.Get("PatcherDetectedAppId");
		PopulateComboBox();
	}

	private void ScanFolders()
	{
		_discoveredServerPaths.Clear();
		_discoveredClientPaths.Clear();
		List<string> list = new List<string>();
		try
		{
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
			list.Add(Path.Combine(folderPath, "Downloads"));
		}
		catch
		{
		}
		try
		{
			DriveInfo[] drives = DriveInfo.GetDrives();
			foreach (DriveInfo driveInfo in drives)
			{
				if (driveInfo.IsReady)
				{
					list.Add(Path.Combine(driveInfo.Name, "Downloads"));
				}
			}
		}
		catch
		{
		}
		foreach (string item in list.Distinct())
		{
			try
			{
				if (!Directory.Exists(item))
				{
					continue;
				}
				string[] directories = Directory.GetDirectories(item);
				foreach (string text in directories)
				{
					string[] array = new string[3]
					{
						Path.Combine(text, "Windows Server"),
						Path.Combine(text, "Linux Server"),
						Path.Combine(text, "Server")
					};
					foreach (string text2 in array)
					{
						if (Directory.Exists(text2) && HasServerDll(text2) && !_discoveredServerPaths.Contains(text2))
						{
							_discoveredServerPaths.Add(text2);
						}
					}
					array = new string[3]
					{
						Path.Combine(text, "Windows Client"),
						Path.Combine(text, "Mac OS Client"),
						Path.Combine(text, "Client")
					};
					foreach (string text3 in array)
					{
						if (Directory.Exists(text3) && HasClientDll(text3) && !_discoveredClientPaths.Contains(text3))
						{
							_discoveredClientPaths.Add(text3);
						}
					}
					string fileName = Path.GetFileName(text);
					if (fileName.Contains("Server", StringComparison.OrdinalIgnoreCase) && HasServerDll(text))
					{
						if (!_discoveredServerPaths.Contains(text))
						{
							_discoveredServerPaths.Add(text);
						}
					}
					else if (fileName.Contains("Client", StringComparison.OrdinalIgnoreCase) && HasClientDll(text))
					{
						if (!_discoveredClientPaths.Contains(text))
						{
							_discoveredClientPaths.Add(text);
						}
					}
					else
					{
						if (!HasDllFile(text))
						{
							continue;
						}
						if (File.Exists(Path.Combine(text, "RustDedicated.exe")) || File.Exists(Path.Combine(text, "RustDedicated")))
						{
							if (!_discoveredServerPaths.Contains(text))
							{
								_discoveredServerPaths.Add(text);
							}
						}
						else if (!_discoveredClientPaths.Contains(text))
						{
							_discoveredClientPaths.Add(text);
						}
					}
				}
			}
			catch
			{
			}
		}
	}

	private static bool HasServerDll(string directory)
	{
		if (!Directory.Exists(directory))
		{
			return false;
		}
		try
		{
			return Directory.GetFiles(directory, "Assembly-CSharp.dll", SearchOption.AllDirectories).Length != 0 || Directory.GetFiles(directory, "GameAssembly.dll", SearchOption.AllDirectories).Length != 0;
		}
		catch
		{
			return false;
		}
	}

	private static bool HasClientDll(string directory)
	{
		if (!Directory.Exists(directory))
		{
			return false;
		}
		try
		{
			return Directory.GetFiles(directory, "GameAssembly.dll", SearchOption.AllDirectories).Length != 0 || Directory.GetFiles(directory, "Assembly-CSharp.dll", SearchOption.AllDirectories).Length != 0;
		}
		catch
		{
			return false;
		}
	}

	private static bool HasDllFile(string directory)
	{
		if (!Directory.Exists(directory))
		{
			return false;
		}
		try
		{
			return Directory.GetFiles(directory, "GameAssembly.dll", SearchOption.AllDirectories).Length != 0 || Directory.GetFiles(directory, "Assembly-CSharp.dll", SearchOption.AllDirectories).Length != 0;
		}
		catch
		{
			return false;
		}
	}

	private void Tab_SelectionChanged(object sender, RoutedEventArgs e)
	{
		if (TxtSelectLabel != null && CmbFolders != null)
		{
			bool flag = TabServer != null && TabServer.IsChecked == true;
			TxtSelectLabel.Text = (flag ? LocalizationManager.Get("PatcherHeaderServer") : LocalizationManager.Get("PatcherHeaderClient"));
			PopulateComboBox();
		}
	}

	private void PopulateComboBox()
	{
		if (CmbFolders == null)
		{
			return;
		}
		List<string> list = ((TabServer != null && TabServer.IsChecked == true) ? _discoveredServerPaths : _discoveredClientPaths);
		CmbFolders.Items.Clear();
		if (list.Count > 0)
		{
			foreach (string item in list)
			{
				string fileName = Path.GetFileName(Path.GetDirectoryName(item) ?? "");
				string fileName2 = Path.GetFileName(item);
				string content = (string.IsNullOrEmpty(fileName) ? item : $"{fileName} / {fileName2} ({item})");
				CmbFolders.Items.Add(new ComboBoxItem
				{
					Content = content,
					Tag = item
				});
			}
		}
		else
		{
			CmbFolders.Items.Add(new ComboBoxItem
			{
				Content = LocalizationManager.Get("StartBatCustomFolder"),
				Tag = ""
			});
		}
		CmbFolders.SelectedIndex = 0;
		InspectSelectedFolder();
	}

	private void CmbFolders_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		InspectSelectedFolder();
	}

	private void InspectSelectedFolder()
	{
		if (TxtDetectedAppId == null || BadgeAppIdStatus == null || TxtAppIdStatus == null || TxtFileLocation == null)
		{
			return;
		}
		if (PnlResultNotification != null)
		{
			PnlResultNotification.Visibility = Visibility.Collapsed;
		}
		string text = "";
		if (CmbFolders.SelectedItem is ComboBoxItem { Tag: string tag })
		{
			text = tag;
		}
		if (string.IsNullOrWhiteSpace(text) || !Directory.Exists(text))
		{
			TxtDetectedAppId.Text = LocalizationManager.Get("PatcherFolderNotSelected");
			TxtDetectedAppId.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));
			TxtAppIdStatus.Text = LocalizationManager.Get("PatcherFolderNotSpecified");
			BadgeAppIdStatus.Background = new SolidColorBrush(Color.FromRgb(30, 41, 59));
			TxtFileLocation.Text = LocalizationManager.Get("PatcherFileNotFoundShort");
			return;
		}
		bool isServer = TabServer != null && TabServer.IsChecked == true;
		PatchInspectResult patchInspectResult = AppIdPatcher.InspectFolder(text, isServer);
		TxtDetectedAppId.Text = patchInspectResult.DetectedAppId;
		TxtFileLocation.Text = (string.IsNullOrEmpty(patchInspectResult.FilePath) ? LocalizationManager.Get("PatcherFileNotFoundShort") : LocalizationManager.Get("PatcherFileLocation", patchInspectResult.FilePath));
		if (patchInspectResult.IsAlreadyPatched)
		{
			TxtDetectedAppId.Foreground = new SolidColorBrush(Color.FromRgb(16, 185, 129));
			TxtAppIdStatus.Text = LocalizationManager.Get("PatcherStatusPatched");
			TxtAppIdStatus.Foreground = new SolidColorBrush(Color.FromRgb(16, 185, 129));
			BadgeAppIdStatus.Background = new SolidColorBrush(Color.FromRgb(6, 78, 59));
		}
		else
		{
			TxtDetectedAppId.Foreground = new SolidColorBrush(Color.FromRgb(0, 229, byte.MaxValue));
			TxtAppIdStatus.Text = LocalizationManager.Get("PatcherStatusNeedsPatch");
			TxtAppIdStatus.Foreground = new SolidColorBrush(Color.FromRgb(245, 158, 11));
			BadgeAppIdStatus.Background = new SolidColorBrush(Color.FromRgb(120, 53, 15));
		}
	}

	private void ShowNotificationBanner(bool success, string message)
	{
		if (PnlResultNotification != null && IconNotification != null && TxtNotificationMessage != null)
		{
			PnlResultNotification.Visibility = Visibility.Visible;
			TxtNotificationMessage.Text = message;
			if (success)
			{
				IconNotification.Data = (Geometry)FindResource("IconCheck");
				IconNotification.Fill = new SolidColorBrush(Color.FromRgb(16, 185, 129));
				PnlResultNotification.Background = new SolidColorBrush(Color.FromRgb(6, 78, 59));
				PnlResultNotification.BorderBrush = new SolidColorBrush(Color.FromRgb(16, 185, 129));
				PnlResultNotification.BorderThickness = new Thickness(1.0);
			}
			else
			{
				IconNotification.Data = (Geometry)FindResource("IconError");
				IconNotification.Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68));
				PnlResultNotification.Background = new SolidColorBrush(Color.FromRgb(127, 29, 29));
				PnlResultNotification.BorderBrush = new SolidColorBrush(Color.FromRgb(239, 68, 68));
				PnlResultNotification.BorderThickness = new Thickness(1.0);
			}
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

	private void BtnClose_Click(object sender, RoutedEventArgs e)
	{
		Close();
	}

	private void BtnCancel_Click(object sender, RoutedEventArgs e)
	{
		Close();
	}

	private void BtnBrowseFolder_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			OpenFolderDialog openFolderDialog = new OpenFolderDialog
			{
				Title = LocalizationManager.Get("PatcherSelectLabel")
			};
			if (openFolderDialog.ShowDialog() != true || string.IsNullOrWhiteSpace(openFolderDialog.FolderName))
			{
				return;
			}
			string folderName = openFolderDialog.FolderName;
			bool flag = false;
			foreach (ComboBoxItem item in (IEnumerable)CmbFolders.Items)
			{
				if (item.Tag is string text && text.Equals(folderName, StringComparison.OrdinalIgnoreCase))
				{
					CmbFolders.SelectedItem = item;
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				ComboBoxItem comboBoxItem2 = new ComboBoxItem
				{
					Content = folderName,
					Tag = folderName
				};
				CmbFolders.Items.Add(comboBoxItem2);
				CmbFolders.SelectedItem = comboBoxItem2;
			}
			InspectSelectedFolder();
		}
		catch (Exception ex)
		{
			ShowNotificationBanner(success: false, ex.Message);
		}
	}

	private void BtnApplyPatch_Click(object sender, RoutedEventArgs e)
	{
		string text = "";
		if (CmbFolders.SelectedItem is ComboBoxItem { Tag: string tag })
		{
			text = tag;
		}
		if (string.IsNullOrWhiteSpace(text))
		{
			BtnBrowseFolder_Click(sender, e);
			if (CmbFolders.SelectedItem is ComboBoxItem { Tag: string tag2 })
			{
				text = tag2;
			}
		}
		if (string.IsNullOrWhiteSpace(text) || !Directory.Exists(text))
		{
			ShowNotificationBanner(success: false, LocalizationManager.Get("PatcherFileNotFound"));
			return;
		}
		bool isServer = TabServer != null && TabServer.IsChecked == true;
		(bool, string, string) tuple = AppIdPatcher.PatchFolder(text, isServer);
		OnLog?.Invoke(tuple.Item2);
		ShowNotificationBanner(tuple.Item1, tuple.Item2);
		InspectSelectedFolder();
	}
}
