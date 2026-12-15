using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media.Imaging;

namespace Rust_Devblog;

public partial class RustMessageBox : Window, IComponentConnector
{
	public RustMessageBox()
	{
		InitializeComponent();
		SetWindowIcon();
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
		DialogResult = false;
		Close();
	}

	private void BtnOk_Click(object sender, RoutedEventArgs e)
	{
		DialogResult = true;
		Close();
	}

	private void BtnCancel_Click(object sender, RoutedEventArgs e)
	{
		DialogResult = false;
		Close();
	}

	public static bool? Show(string message, string? title = null, MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage icon = MessageBoxImage.Asterisk, Window? owner = null)
	{
		RustMessageBox rustMessageBox = new RustMessageBox();
		if (owner != null)
		{
			rustMessageBox.Owner = owner;
		}
		else if (Application.Current.MainWindow != null && Application.Current.MainWindow.IsVisible)
		{
			rustMessageBox.Owner = Application.Current.MainWindow;
		}
		if (string.IsNullOrEmpty(title))
		{
			title = LocalizationManager.Get("MsgBoxDefaultTitle");
		}
		rustMessageBox.TxtHeaderTitle.Text = title.ToUpperInvariant();
		rustMessageBox.TxtMessage.Text = message;
		rustMessageBox.BtnOk.Content = LocalizationManager.Get("BtnOk");
		rustMessageBox.BtnCancel.Content = LocalizationManager.Get("BtnCancel");
		switch (icon)
		{
		case MessageBoxImage.Hand:
			rustMessageBox.IconPath.Data = (System.Windows.Media.Geometry)rustMessageBox.FindResource("IconError");
			rustMessageBox.IconPath.Fill = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(239, 68, 68));
			break;
		case MessageBoxImage.Exclamation:
			rustMessageBox.IconPath.Data = (System.Windows.Media.Geometry)rustMessageBox.FindResource("IconAlertTriangle");
			rustMessageBox.IconPath.Fill = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(245, 158, 11));
			break;
		case MessageBoxImage.Asterisk:
			rustMessageBox.IconPath.Data = (System.Windows.Media.Geometry)rustMessageBox.FindResource("IconInfo");
			rustMessageBox.IconPath.Fill = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(56, 189, 248));
			break;
		default:
			rustMessageBox.IconPath.Data = (System.Windows.Media.Geometry)rustMessageBox.FindResource("IconInfo");
			rustMessageBox.IconPath.Fill = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(206, 66, 43));
			break;
		}
		if (buttons == MessageBoxButton.OKCancel || buttons == MessageBoxButton.YesNo)
		{
			rustMessageBox.BtnCancel.Visibility = Visibility.Visible;
			if (buttons == MessageBoxButton.YesNo)
			{
				rustMessageBox.BtnOk.Content = LocalizationManager.Get("BtnYes");
				rustMessageBox.BtnCancel.Content = LocalizationManager.Get("BtnNo");
			}
		}
		return rustMessageBox.ShowDialog();
	}
}
