using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Rust_Devblog;

public partial class StartBatWindow : Window, IComponentConnector
{
	private readonly List<string> _foundServerPaths = new List<string>();

	public Action<string>? OnLog;

	public StartBatWindow()
	{
		InitializeComponent();
		SetWindowIcon();
		ScanServerFolders();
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
		Title = LocalizationManager.Get("StartBatTitle");
		TxtTitle.Text = LocalizationManager.Get("StartBatTitle");
		TxtSectionServer.Text = LocalizationManager.Get("StartBatSecServer");
		LblHostname.Text = LocalizationManager.Get("StartBatLblHostname");
		LblDescription.Text = LocalizationManager.Get("StartBatLblDescription");
		LblHeaderImage.Text = LocalizationManager.Get("StartBatLblHeaderImage");
		LblServerUrl.Text = LocalizationManager.Get("StartBatLblServerUrl");
		TxtSectionNetwork.Text = LocalizationManager.Get("StartBatSecNetwork");
		LblServerIp.Text = LocalizationManager.Get("StartBatLblServerIp");
		LblServerPort.Text = LocalizationManager.Get("StartBatLblServerPort");
		LblRconIp.Text = LocalizationManager.Get("StartBatLblRconIp");
		LblRconPort.Text = LocalizationManager.Get("StartBatLblRconPort");
		LblRconPassword.Text = LocalizationManager.Get("StartBatLblRconPassword");
		LblMaxPlayers.Text = LocalizationManager.Get("StartBatLblMaxPlayers");
		TxtSectionMap.Text = LocalizationManager.Get("StartBatSecMap");
		LblIdentity.Text = LocalizationManager.Get("StartBatLblIdentity");
		LblLevel.Text = LocalizationManager.Get("StartBatLblLevel");
		LblSeed.Text = LocalizationManager.Get("StartBatLblSeed");
		LblWorldSize.Text = LocalizationManager.Get("StartBatLblWorldSize");
		LblSaveInterval.Text = LocalizationManager.Get("StartBatLblSaveInterval");
		LblEncryption.Text = LocalizationManager.Get("StartBatLblEncryption");
		LblLogFile.Text = LocalizationManager.Get("StartBatLblLogFile");
		TxtTargetHeader.Text = LocalizationManager.Get("StartBatSecTarget");
		BtnBrowseFolder.Content = LocalizationManager.Get("StartBatBtnBrowse");
		BtnSave.Content = LocalizationManager.Get("StartBatBtnSave");
		BtnCancel.Content = LocalizationManager.Get("StartBatBtnCancel");
		PopulateTargetComboBox();
	}

	private void ScanServerFolders()
	{
		_foundServerPaths.Clear();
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
					string text2 = Path.Combine(text, "Server");
					if (Directory.Exists(text2))
					{
						if (!_foundServerPaths.Contains(text2))
						{
							_foundServerPaths.Add(text2);
						}
					}
					else if (Path.GetFileName(text).Equals("Server", StringComparison.OrdinalIgnoreCase) && !_foundServerPaths.Contains(text))
					{
						_foundServerPaths.Add(text);
					}
				}
			}
			catch
			{
			}
		}
	}

	private void PopulateTargetComboBox()
	{
		int num = Math.Max(0, CmbTargetServers.SelectedIndex);
		CmbTargetServers.Items.Clear();
		if (_foundServerPaths.Count > 0)
		{
			CmbTargetServers.Items.Add(LocalizationManager.Get("StartBatAllServers", _foundServerPaths.Count));
			foreach (string foundServerPath in _foundServerPaths)
			{
				string fileName = Path.GetFileName(Path.GetDirectoryName(foundServerPath) ?? "");
				string newItem = (string.IsNullOrEmpty(fileName) ? foundServerPath : (fileName + " / Server (" + foundServerPath + ")"));
				CmbTargetServers.Items.Add(newItem);
			}
		}
		else
		{
			CmbTargetServers.Items.Add(LocalizationManager.Get("StartBatCustomFolder"));
		}
		if (num < CmbTargetServers.Items.Count)
		{
			CmbTargetServers.SelectedIndex = num;
		}
		else
		{
			CmbTargetServers.SelectedIndex = 0;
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

	private void BtnClose_Click(object sender, RoutedEventArgs e)
	{
		Close();
	}

	private void BtnCancel_Click(object sender, RoutedEventArgs e)
	{
		Close();
	}

	private void CmbTargetServers_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
	}

	private void BtnBrowseFolder_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			OpenFolderDialog openFolderDialog = new OpenFolderDialog
			{
				Title = LocalizationManager.Get("StartBatTargetLabel")
			};
			if (openFolderDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(openFolderDialog.FolderName))
			{
				string folderName = openFolderDialog.FolderName;
				if (!CmbTargetServers.Items.Contains(folderName))
				{
					CmbTargetServers.Items.Add(folderName);
				}
				CmbTargetServers.SelectedItem = folderName;
			}
		}
		catch (Exception ex)
		{
			RustMessageBox.Show(ex.Message, LocalizationManager.Get("ErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Hand, this);
		}
	}

	private void BtnSave_Click(object sender, RoutedEventArgs e)
	{
		string text = TxtHostname.Text.Trim();
		string text2 = TxtDescription.Text.Trim();
		string text3 = TxtHeaderImage.Text.Trim();
		string text4 = TxtServerUrl.Text.Trim();
		string text5 = TxtServerIp.Text.Trim();
		string text6 = TxtServerPort.Text.Trim();
		string text7 = TxtRconIp.Text.Trim();
		string text8 = TxtRconPort.Text.Trim();
		string text9 = TxtRconPassword.Text.Trim();
		string text10 = TxtMaxPlayers.Text.Trim();
		string text11 = TxtIdentity.Text.Trim();
		string text12 = TxtLevel.Text.Trim();
		string value = TxtSeed.Text.Trim();
		string value2 = TxtWorldSize.Text.Trim();
		string text13 = TxtSaveInterval.Text.Trim();
		string text14 = TxtEncryption.Text.Trim();
		string text15 = TxtLogFile.Text.Trim();
		string contents = "@echo off\r\nchcp 65001\r\n:start\r\n\r\ncls\r\necho Starting Server...\r\necho This may take a while... If it takes longer than 2 minutes to pass this message please make sure RustDedicated.exe is not running in the task manager or Try clicking in CMD and press enter a few times\r\nRustDedicated.exe -batchmode -nographics ^\r\n+server.hostname \"" + text + "\" ^\r\n+server.description \"" + text2 + "\" ^\r\n+server.headerimage \"" + text3 + "\" ^\r\n+server.url \"" + text4 + "\" ^\r\n+server.ip " + text5 + " ^\r\n+server.port " + text6 + " ^\r\n+server.maxplayers " + text10 + " ^\r\n+rcon.ip " + text7 + " ^\r\n+rcon.port " + text8 + " ^\r\n+rcon.password \"" + text9 + "\" ^\r\n+server.identity \"" + text11 + "\" ^\r\n+server.level \"" + text12 + "\" ^\r\n" + $"+server.seed {value}  +server.worldsize {value2}  ^\r\n" + "+server.saveinterval " + text13 + " ^\r\n+server.encryption " + text14 + " ^\r\n-LogFile \"" + text15 + "\"\r\ncls\r\necho Restarting Server...\r\ntimeout /t 10\r\ngoto start\r\n";
		List<string> selectedTargetFolders = GetSelectedTargetFolders();
		if (selectedTargetFolders.Count == 0)
		{
			RustMessageBox.Show(LocalizationManager.Get("StartBatNoServersFound"), LocalizationManager.Get("ErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Exclamation, this);
			return;
		}
		int num = 0;
		List<string> list = new List<string>();
		foreach (string item in selectedTargetFolders)
		{
			try
			{
				Directory.CreateDirectory(item);
				string text16 = Path.Combine(item, "@default-start.bat");
				File.WriteAllText(text16, contents, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				num++;
				list.Add(text16);
			}
			catch (Exception ex)
			{
				OnLog?.Invoke(LocalizationManager.Get("LogErrorPrefix", ex.Message));
			}
		}
		if (num > 0)
		{
			string text17 = LocalizationManager.Get("StartBatSavedSuccess", string.Join("\n", list));
			OnLog?.Invoke(text17);
			RustMessageBox.Show(text17, LocalizationManager.Get("SuccessTitle"), MessageBoxButton.OK, MessageBoxImage.Asterisk, this);
			Close();
		}
	}

	private List<string> GetSelectedTargetFolders()
	{
		List<string> list = new List<string>();
		int selectedIndex = CmbTargetServers.SelectedIndex;
		if (selectedIndex < 0)
		{
			return list;
		}
		if (_foundServerPaths.Count > 0 && selectedIndex == 0)
		{
			list.AddRange(_foundServerPaths);
		}
		else if (_foundServerPaths.Count > 0 && selectedIndex <= _foundServerPaths.Count)
		{
			list.Add(_foundServerPaths[selectedIndex - 1]);
		}
		else if (CmbTargetServers.SelectedItem is string text && Directory.Exists(text))
		{
			list.Add(text);
		}
		else if (CmbTargetServers.SelectedItem is string text2 && !string.IsNullOrWhiteSpace(text2))
		{
			list.Add(text2);
		}
		return list;
	}
}
