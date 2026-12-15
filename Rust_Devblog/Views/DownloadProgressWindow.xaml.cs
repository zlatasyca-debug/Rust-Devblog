#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SteamKit2;

namespace Rust_Devblog;

public partial class DownloadProgressWindow : Window, IComponentConnector
{
	private readonly BuildGroup _build;
	private readonly List<DownloadPlatformTask> _platformTasks;
	private readonly string _buildRootDirectory;
	private readonly SteamManager _steamManager;
	private readonly HttpClient _httpClient;
	private readonly CancellationTokenSource _cts = new CancellationTokenSource();
	private bool _isFinished;
	private bool _isCancelled;
	private bool _isError;
	private volatile bool _isClosed;

	// Метрики загрузки и таймер сглаживания скорости и точного расчёта времени (ETA)
	private DispatcherTimer? _speedTimer;
	private long _totalDevblogBytes;
	private long _currentOverallDownloaded;
	private long _lastMeasuredBytes;
	private DateTime _lastSpeedMeasureTime = DateTime.UtcNow;
	private DateTime _lastDataTime = DateTime.UtcNow;
	private double _smoothedSpeed;
	private bool _hasSpeedSample;

	// Троттлинг и пакетное обновление логов и прогресса при множественных окнах
	private readonly ConcurrentQueue<string> _logQueue = new ConcurrentQueue<string>();
	private int _logFlushScheduled;
	private int _progressFlushScheduled;
	private long _lastProgressUiTick;
	private string _pendingPrefix = "";
	private int _pendingDepotIndex;
	private int _pendingTotalDepots;
	private DownloadFileProgress? _pendingProgress;
	private double _pendingOverallPercent;

	public DownloadProgressWindow(BuildGroup build, List<DownloadPlatformTask> platformTasks, string buildRootDirectory, SteamManager steamManager, HttpClient httpClient)
	{
		InitializeComponent();
		_build = build;
		_platformTasks = platformTasks;
		_buildRootDirectory = buildRootDirectory;
		_steamManager = steamManager;
		_httpClient = httpClient;
		SetWindowIcon();
		LocalizationManager.OnLanguageChanged += OnLanguageChanged;
		UpdateLocalizedUI();
		PopulateBuildInfo();
		Loaded += (object s, RoutedEventArgs e) =>
		{
			StartDownloadTask();
		};
	}

	private void OnLanguageChanged()
	{
		if (_isClosed) return;
		Dispatcher.BeginInvoke(() =>
		{
			if (_isClosed) return;
			UpdateLocalizedUI();
			PopulateBuildInfo();
		}, DispatcherPriority.Normal);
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
		string text = (_build.HasDevblogTitle ? _build.DevblogTitle : _build.DateLabel);
		Title = LocalizationManager.Get("DownloadWindowTitle", text);
		TxtWindowTitle.Text = LocalizationManager.Get("DownloadWindowTitle", text);
		BtnCancel.Content = LocalizationManager.Get(_isFinished ? "BtnCloseWindow" : "BtnCancelDownload");
		BtnCopyLog.Content = LocalizationManager.Get("BtnCopyLog");
		BtnCopyLog.ToolTip = LocalizationManager.Get("BtnCopyLogToolTip");
		BtnClearLog.Content = LocalizationManager.Get("BtnClearLog");
		BtnClearLog.ToolTip = LocalizationManager.Get("BtnClearLogToolTip");
		BtnOpenFolder.Content = LocalizationManager.Get("BtnOpenDownloads");
		BtnOpenFolder.ToolTip = LocalizationManager.Get("BtnOpenDownloadsToolTip");

		if (LblTotalProgress != null) LblTotalProgress.Text = LocalizationManager.Get("DownloadTotalProgress");
		if (LblCurrentFile != null) LblCurrentFile.Text = LocalizationManager.Get("DownloadCurrentFile") + ":";
		if (LblSpeed != null) LblSpeed.Text = LocalizationManager.Get("DownloadSpeedLabel");
		if (LblRemaining != null) LblRemaining.Text = LocalizationManager.Get("DownloadRemainingLabel");
		if (LblDownloaded != null) LblDownloaded.Text = LocalizationManager.Get("DownloadDownloadedLabel");
		if (LblTime != null) LblTime.Text = LocalizationManager.Get("DownloadTimeLabel");
		if (LblDownloadLog != null) LblDownloadLog.Text = LocalizationManager.Get("DownloadLogHeader");

		if (_isFinished)
		{
			if (_isCancelled)
			{
				TxtTotalStatus.Text = LocalizationManager.Get("DownloadStatusCancelled");
				TxtStatusBadge.Text = LocalizationManager.Get("StatusBadgeCancelled");
			}
			else if (_isError)
			{
				TxtTotalStatus.Text = LocalizationManager.Get("StatusErrorShort");
				TxtStatusBadge.Text = LocalizationManager.Get("StatusBadgeError");
			}
			else
			{
				TxtTotalStatus.Text = LocalizationManager.Get("DownloadComplete");
				TxtStatusBadge.Text = LocalizationManager.Get("StatusBadgeCompleted");
				TxtRemainingTime.Text = LocalizationManager.Get("StatusBadgeCompleted");
				TxtRemainingBytes.Text = $"0 {LocalizationManager.Get("ByteUnitB")}";
			}
			TxtDownloadSpeed.Text = $"0.00 {LocalizationManager.Get("SpeedUnitMB")}";
		}
		else
		{
			if (TxtStatusBadge != null) TxtStatusBadge.Text = LocalizationManager.Get("StatusBadgeDownloading");
			if (TxtTotalStatus != null && _currentOverallDownloaded == 0) TxtTotalStatus.Text = LocalizationManager.Get("DownloadStatusInitializing");
			if (TxtCurrentFileName != null && _currentOverallDownloaded == 0) TxtCurrentFileName.Text = LocalizationManager.Get("DownloadWaitingStart");
		}
	}

	private void PopulateBuildInfo()
	{
		TxtBuildDate.Text = (_build.HasDevblogTitle ? (_build.DevblogTitle + " (" + _build.DateLabel + ")") : _build.DateLabel);
		if (_build.HasProtocol)
		{
			PnlProtocolBadge.Visibility = Visibility.Visible;
			TxtProtocol.Text = _build.ProtocolText;
		}
		else
		{
			PnlProtocolBadge.Visibility = Visibility.Collapsed;
		}
		TxtTargetFolder.Text = LocalizationManager.Get("DownloadWindowFolder", _buildRootDirectory);
		List<string> values = _platformTasks.Select((DownloadPlatformTask p) => p.LocalizedPlatformName).ToList();
		TxtDepotsList.Text = LocalizationManager.Get("DownloadWindowDepots", string.Join(", ", values));
	}

	private void AppendLog(string message)
	{
		if (_isClosed) return;
		_logQueue.Enqueue(message);
		if (Interlocked.CompareExchange(ref _logFlushScheduled, 1, 0) == 0)
		{
			Dispatcher.BeginInvoke(() =>
			{
				FlushLogs();
			}, DispatcherPriority.Background);
		}
	}

	private void FlushLogs()
	{
		try
		{
			if (_isClosed)
			{
				_logQueue.Clear();
				return;
			}
			var sb = new StringBuilder();
			int count = 0;
			while (count < 250 && _logQueue.TryDequeue(out string? line))
			{
				sb.AppendLine(line);
				count++;
			}
			if (sb.Length > 0)
			{
				if (TxtLog.Text.Length > 200000)
				{
					TxtLog.Text = TxtLog.Text.Substring(TxtLog.Text.Length - 100000);
				}
				TxtLog.AppendText(sb.ToString());
				TxtLog.ScrollToEnd();
			}
		}
		finally
		{
			Interlocked.Exchange(ref _logFlushScheduled, 0);
			if (!_isClosed && !_logQueue.IsEmpty && Interlocked.CompareExchange(ref _logFlushScheduled, 1, 0) == 0)
			{
				Dispatcher.BeginInvoke(() =>
				{
					FlushLogs();
				}, DispatcherPriority.Background);
			}
		}
	}

	private static string FormatBytes(long bytes)
	{
		string unitGb = LocalizationManager.Get("ByteUnitGB");
		string unitMb = LocalizationManager.Get("ByteUnitMB");
		string unitKb = LocalizationManager.Get("ByteUnitKB");
		string unitB  = LocalizationManager.Get("ByteUnitB");

		if (bytes >= 1073741824L)
			return $"{bytes / 1073741824.0:F2} {unitGb}";
		if (bytes >= 1048576L)
			return $"{bytes / 1048576.0:F1} {unitMb}";
		if (bytes >= 1024L)
			return $"{bytes / 1024.0:F0} {unitKb}";
		return $"{bytes} {unitB}";
	}

	private static string FormatSpeed(double bytesPerSecond)
	{
		string unitMb = LocalizationManager.Get("SpeedUnitMB");
		string unitKb = LocalizationManager.Get("SpeedUnitKB");
		string unitB  = LocalizationManager.Get("SpeedUnitB");

		if (bytesPerSecond >= 1048576.0)
			return $"{bytesPerSecond / 1048576.0:F2} {unitMb}";
		if (bytesPerSecond >= 1024.0)
			return $"{bytesPerSecond / 1024.0:F1} {unitKb}";
		if (bytesPerSecond > 0.0)
			return $"{bytesPerSecond:F0} {unitB}";
		return $"0.00 {unitMb}";
	}

	private static string FormatTime(TimeSpan time)
	{
		if (time.TotalDays >= 1)
			return LocalizationManager.Get("TimeDays", (int)time.TotalDays, time.Hours);
		if (time.TotalHours >= 1)
			return LocalizationManager.Get("TimeHours", (int)time.TotalHours, time.Minutes);
		if (time.TotalMinutes >= 1)
			return LocalizationManager.Get("TimeMinutes", (int)time.TotalMinutes, time.Seconds);
		return LocalizationManager.Get("TimeSeconds", Math.Max(1, time.Seconds));
	}

	private void SpeedTimer_Tick(object? sender, EventArgs e)
	{
		if (_isFinished) return;

		DateTime now = DateTime.UtcNow;
		double elapsed = (now - _lastSpeedMeasureTime).TotalSeconds;
		if (elapsed < 0.2) return;

		long current = Interlocked.Read(ref _currentOverallDownloaded);
		long delta = current - _lastMeasuredBytes;
		if (delta < 0) delta = 0;

		double instantSpeed = delta / elapsed;
		_lastSpeedMeasureTime = now;
		_lastMeasuredBytes = current;

		if (instantSpeed > 1000.0)
		{
			// Экспоненциальное скользящее среднее (EMA) для гладкого и точного отображения
			_smoothedSpeed = (_smoothedSpeed <= 0.0) ? instantSpeed : (_smoothedSpeed * 0.70 + instantSpeed * 0.30);
			_hasSpeedSample = true;
			_lastDataTime = now;
		}
		else if ((now - _lastDataTime).TotalSeconds > 2.0)
		{
			_smoothedSpeed *= 0.6;
			if (_smoothedSpeed < 1024.0) _smoothedSpeed = 0.0;
		}

		// 1. Отображение скорости
		TxtDownloadSpeed.Text = FormatSpeed(_smoothedSpeed);

		// 2. Отображение оставшихся байтов и общего прогресса
		long total = _totalDevblogBytes;
		long remaining = Math.Max(0L, total - current);
		TxtRemainingBytes.Text = FormatBytes(remaining);
		TxtDownloadedBytes.Text = $"{FormatBytes(current)} / {FormatBytes(total)}";

		// 3. Отображение времени (ETA)
		if (remaining == 0 && total > 0)
		{
			TxtRemainingTime.Text = LocalizationManager.Get("EtaCompleted");
		}
		else if (_smoothedSpeed >= 5000.0 && remaining > 0)
		{
			double secLeft = (double)remaining / _smoothedSpeed;
			if (secLeft > 0 && secLeft < 86400 * 30)
			{
				TxtRemainingTime.Text = FormatTime(TimeSpan.FromSeconds(secLeft));
			}
			else
			{
				TxtRemainingTime.Text = "—";
			}
		}
		else if (!_hasSpeedSample || (current == 0 && total > 0))
		{
			TxtRemainingTime.Text = LocalizationManager.Get("EtaCalculating");
		}
		else
		{
			TxtRemainingTime.Text = "—";
		}
	}

	private async Task<byte[]?> LoadOrDownloadManifestAsync(DepotInfo depot, CancellationToken ct)
	{
		string manifestFileName = $"{depot.DepotId}_{depot.ManifestId}.manifest";
		string tempManifestDir = Path.Combine(Path.GetTempPath(), "RustDevblog", "manifest");
		string path = Path.Combine(tempManifestDir, manifestFileName);
		if (!File.Exists(path))
		{
			string appDir = AppDomain.CurrentDomain.BaseDirectory;
			string[] searchPaths = new[]
			{
				Path.Combine(appDir, "data", "manifest", manifestFileName),
				Path.Combine(appDir, "..", "..", "..", "data", "manifest", manifestFileName),
				Path.Combine(appDir, "..", "..", "..", "..", "data", "manifest", manifestFileName)
			};
			foreach (string sp in searchPaths)
			{
				if (File.Exists(sp))
				{
					path = sp;
					break;
				}
			}
		}

		if (File.Exists(path))
		{
			try
			{
				byte[] bytes = await File.ReadAllBytesAsync(path, ct);
				AppendLog(LocalizationManager.Get("LogManifestLocal", bytes.Length));
				return bytes;
			}
			catch (Exception ex)
			{
				AppendLog(LocalizationManager.Get("LogManifestLocalError", ex.Message));
			}
		}

		string requestUri = "https://rustcore.top/api/manifest/" + manifestFileName;
		AppendLog(LocalizationManager.Get("LogManifestServerStart", manifestFileName));
		try
		{
			HttpResponseMessage response = await _httpClient.GetAsync(requestUri, ct);
			if (response.IsSuccessStatusCode)
			{
				byte[] bytes = await response.Content.ReadAsByteArrayAsync(ct);
				AppendLog(LocalizationManager.Get("LogManifestServerSuccess", bytes.Length));
				try
				{
					Directory.CreateDirectory(tempManifestDir);
					string tempFile = Path.Combine(tempManifestDir, manifestFileName);
					await File.WriteAllBytesAsync(tempFile, bytes, ct);
					ManifestCleanupManager.RegisterDownloadedManifest(tempFile);
				}
				catch
				{
				}
				return bytes;
			}
			else
			{
				AppendLog(LocalizationManager.Get("LogManifestServerNotFound", (int)response.StatusCode));
			}
		}
		catch (Exception ex2)
		{
			AppendLog(LocalizationManager.Get("LogManifestNetError", ex2.Message));
		}
		return null;
	}

	private void StartDownloadTask()
	{
		Task.Run(async () =>
		{
			try
			{
				Directory.CreateDirectory(_buildRootDirectory);
				AppendLog(LocalizationManager.Get("LogDownloadStart", _build.HeadingText));
				AppendLog(LocalizationManager.Get("LogBaseFolder", _buildRootDirectory));

				Dispatcher.BeginInvoke(() =>
				{
					if (_isClosed) return;
					TxtTotalStatus.Text = LocalizationManager.Get("DownloadStatusManifests");
					TxtRemainingTime.Text = LocalizationManager.Get("EtaCalculating");

					// Запуск таймера непрерывного мониторинга скорости и расчёта ETA
					_lastSpeedMeasureTime = DateTime.UtcNow;
					_lastDataTime = DateTime.UtcNow;
					_lastMeasuredBytes = 0L;
					_smoothedSpeed = 0.0;
					_hasSpeedSample = false;
					_speedTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
					_speedTimer.Tick += SpeedTimer_Tick;
					_speedTimer.Start();
				});

				// 1. Предварительная загрузка манифестов для расчёта общего объёма девблога
				Dictionary<string, byte[]> manifestCache = new();
				long totalDevblogBytes = 0L;
				int totalDevblogFiles = 0;
				int totalDepotsCount = _platformTasks.Sum(p => p.Depots.Count);

				foreach (DownloadPlatformTask pTask in _platformTasks)
				{
					foreach (DepotInfo depot in pTask.Depots)
					{
						if (_cts.Token.IsCancellationRequested) break;
						string key = $"{depot.DepotId}_{depot.ManifestId}";
						if (!manifestCache.ContainsKey(key))
						{
							byte[]? mb = await LoadOrDownloadManifestAsync(depot, _cts.Token);
							if (mb != null && mb.Length > 0)
							{
								manifestCache[key] = mb;
								try
								{
									DepotManifest manifest = DepotManifest.Deserialize(mb);
									if (!string.IsNullOrEmpty(depot.DecryptionKey))
									{
										try
										{
											byte[] keyBytes = DepotFileDownloader.HexStringToByteArray(depot.DecryptionKey);
											manifest.DecryptFilenames(keyBytes);
										}
										catch { }
									}
									if (manifest.Files != null)
									{
										totalDevblogBytes += manifest.Files.Sum(f => (long)f.TotalSize);
										totalDevblogFiles += manifest.Files.Count;
									}
								}
								catch { }
							}
						}
					}
				}

				_totalDevblogBytes = totalDevblogBytes;

				if (totalDevblogBytes > 0L)
				{
					AppendLog(LocalizationManager.Get("LogDevblogTotalSummary", FormatBytes(totalDevblogBytes), totalDevblogFiles, totalDepotsCount));
					Dispatcher.BeginInvoke(() =>
					{
						if (_isClosed) return;
						TxtRemainingBytes.Text = FormatBytes(totalDevblogBytes);
						TxtDownloadedBytes.Text = $"0 {LocalizationManager.Get("ByteUnitB")} / {FormatBytes(totalDevblogBytes)}";
						TxtTotalStatus.Text = LocalizationManager.Get("DownloadFilesSummary", totalDevblogFiles, FormatBytes(totalDevblogBytes));
					});
				}

				// 2. Скачивание файлов девблога
				int totalPlatforms = _platformTasks.Count;
				int platformIndex = 0;
				int globalDepotIndex = 0;
				long previouslyCompletedDepotsBytes = 0L;

				foreach (DownloadPlatformTask platformTask in _platformTasks)
				{
					if (_cts.Token.IsCancellationRequested) break;
					platformIndex++;
					AppendLog("");
					AppendLog($"=== [{platformIndex}/{totalPlatforms}] {platformTask.LocalizedPlatformName} ===");
					AppendLog(LocalizationManager.Get("LogPlatformFolder", platformTask.TargetDirectory));
					Directory.CreateDirectory(platformTask.TargetDirectory);

					foreach (DepotInfo depot in platformTask.Depots)
					{
						if (_cts.Token.IsCancellationRequested) break;
						globalDepotIndex++;
						AppendLog("");
						AppendLog(LocalizationManager.Get("LogDepotStart", globalDepotIndex, totalDepotsCount, depot.DepotId, depot.Type, depot.ManifestId));

						string key = $"{depot.DepotId}_{depot.ManifestId}";
						if (!manifestCache.TryGetValue(key, out byte[]? manifestBytes) || manifestBytes == null || manifestBytes.Length == 0)
						{
							manifestBytes = await LoadOrDownloadManifestAsync(depot, _cts.Token);
						}

						if (manifestBytes == null || manifestBytes.Length == 0)
						{
							AppendLog(LocalizationManager.Get("LogDepotSkipUnavailable", depot.DepotId));
							continue;
						}

						long currentDepotDownloadedBytes = 0L;
						long currentDepotTotalBytes = 0L;

						await new DepotFileDownloader(_httpClient, _steamManager.Client, depot.DepotId, depot.DecryptionKey)
							.DownloadFromManifestAsync(
								manifestBytes,
								platformTask.TargetDirectory,
								onProgress: (msg) => AppendLog(msg),
								onProgressPercent: (percent) => { },
								onFileStatus: (status) => { },
								onDetailedProgress: (p) =>
								{
									if (_isClosed) return;
									currentDepotDownloadedBytes = p.DepotBytesDownloaded;
									currentDepotTotalBytes = p.DepotTotalBytes;

									long currentOverall = previouslyCompletedDepotsBytes + currentDepotDownloadedBytes;
									Interlocked.Exchange(ref _currentOverallDownloaded, currentOverall);

									if (_totalDevblogBytes < currentOverall)
									{
										_totalDevblogBytes = currentOverall;
									}

									long overallTotal = Math.Max(_totalDevblogBytes, currentOverall);
									double overallPercent = (overallTotal > 0L)
										? (double)currentOverall / (double)overallTotal * 100.0
										: 0.0;

									_pendingPrefix = totalPlatforms > 1 ? $"[{platformTask.LocalizedPlatformName}] " : "";
									_pendingDepotIndex = globalDepotIndex;
									_pendingTotalDepots = totalDepotsCount;
									_pendingOverallPercent = overallPercent;
									_pendingProgress = p;

									long nowTicks = Environment.TickCount64;
									long lastTicks = Interlocked.Read(ref _lastProgressUiTick);
									if ((nowTicks - lastTicks >= 65 || p.FileIndex == p.TotalFiles) &&
									    Interlocked.CompareExchange(ref _progressFlushScheduled, 1, 0) == 0)
									{
										Interlocked.Exchange(ref _lastProgressUiTick, nowTicks);
										Dispatcher.BeginInvoke(() =>
										{
											FlushProgressUi();
										}, DispatcherPriority.Background);
									}
								},
								cancellationToken: _cts.Token
							);

						previouslyCompletedDepotsBytes += (currentDepotTotalBytes > 0L ? currentDepotTotalBytes : currentDepotDownloadedBytes);

						if (globalDepotIndex < totalDepotsCount && !_cts.Token.IsCancellationRequested)
						{
							AppendLog(LocalizationManager.Get("LogPauseDepot"));
							await Task.Delay(2000, _cts.Token);
						}
					}

					if (!_cts.Token.IsCancellationRequested && _build.Oxide != null)
					{
						await DownloadOxideAndCompilerAsync(platformTask, _build.Oxide, _cts.Token);
					}
				}

				Dispatcher.BeginInvoke(() =>
				{
					if (_isClosed) return;
					_speedTimer?.Stop();
					if (_cts.Token.IsCancellationRequested)
					{
						_isCancelled = true;
						TxtTotalStatus.Text = LocalizationManager.Get("DownloadStatusCancelled");
						TxtDownloadSpeed.Text = $"0.00 {LocalizationManager.Get("SpeedUnitMB")}";
						TxtRemainingTime.Text = "—";
						TxtStatusBadge.Text = LocalizationManager.Get("StatusBadgeCancelled");
						TxtStatusBadge.Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68));
						IconStatusBadge.Data = (Geometry)FindResource("IconStop");
						IconStatusBadge.Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68));
					}
					else
					{
						ProgressDownload.Value = 100.0;
						ProgressCurrentFile.Value = 100.0;
						TxtTotalPercent.Text = "100.0%";
						TxtDownloadSpeed.Text = $"0.00 {LocalizationManager.Get("SpeedUnitMB")}";
						TxtRemainingBytes.Text = $"0 {LocalizationManager.Get("ByteUnitB")}";
						TxtRemainingTime.Text = LocalizationManager.Get("StatusBadgeCompleted");
						TxtTotalStatus.Text = LocalizationManager.Get("DownloadComplete");
						TxtStatusBadge.Text = LocalizationManager.Get("StatusBadgeCompleted");
						TxtStatusBadge.Foreground = new SolidColorBrush(Color.FromRgb(16, 185, 129));
						IconStatusBadge.Data = (Geometry)FindResource("IconCheck");
						IconStatusBadge.Fill = new SolidColorBrush(Color.FromRgb(16, 185, 129));

						AppendLog("");
						AppendLog(LocalizationManager.Get("LogBuildComplete", _build.HeadingText));
						AppendLog(LocalizationManager.Get("LogFilesSaved", _buildRootDirectory));
					}
					_isFinished = true;
					BtnCancel.Content = LocalizationManager.Get("BtnCloseWindow");
					BtnCancel.Style = (Style)FindResource("ModernBtn");
					IconHelper.SetIcon(BtnCancel, (Geometry)FindResource("IconCross"));
				}, DispatcherPriority.Normal);
			}
			catch (OperationCanceledException)
			{
				Dispatcher.BeginInvoke(() =>
				{
					if (_isClosed) return;
					_speedTimer?.Stop();
					_isCancelled = true;
					TxtTotalStatus.Text = LocalizationManager.Get("DownloadStatusCancelled");
					TxtDownloadSpeed.Text = $"0.00 {LocalizationManager.Get("SpeedUnitMB")}";
					TxtRemainingTime.Text = "—";
					TxtStatusBadge.Text = LocalizationManager.Get("StatusBadgeCancelled");
					TxtStatusBadge.Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68));
					IconStatusBadge.Data = (Geometry)FindResource("IconStop");
					IconStatusBadge.Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68));
					_isFinished = true;
					BtnCancel.Content = LocalizationManager.Get("BtnCloseWindow");
					BtnCancel.Style = (Style)FindResource("ModernBtn");
					IconHelper.SetIcon(BtnCancel, (Geometry)FindResource("IconCross"));
				}, DispatcherPriority.Normal);
			}
			catch (Exception ex)
			{
				AppendLog("");
				AppendLog(LocalizationManager.Get("LogDownloadFailed", ex.GetType().Name, ex.Message));
				if (ex.InnerException != null)
				{
					AppendLog(LocalizationManager.Get("LogDownloadDetails", ex.InnerException.Message));
				}
				Dispatcher.BeginInvoke(() =>
				{
					if (_isClosed) return;
					_speedTimer?.Stop();
					_isError = true;
					TxtTotalStatus.Text = LocalizationManager.Get("StatusErrorShort");
					TxtDownloadSpeed.Text = $"0.00 {LocalizationManager.Get("SpeedUnitMB")}";
					TxtRemainingTime.Text = "—";
					TxtStatusBadge.Text = LocalizationManager.Get("StatusBadgeError");
					TxtStatusBadge.Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68));
					IconStatusBadge.Data = (Geometry)FindResource("IconError");
					IconStatusBadge.Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68));
					_isFinished = true;
					BtnCancel.Content = LocalizationManager.Get("BtnCloseWindow");
					BtnCancel.Style = (Style)FindResource("ModernBtn");
					IconHelper.SetIcon(BtnCancel, (Geometry)FindResource("IconCross"));
				}, DispatcherPriority.Normal);
			}
		});
	}

	private async Task DownloadOxideAndCompilerAsync(DownloadPlatformTask platformTask, OxideInfo oxide, CancellationToken ct)
	{
		if (platformTask.DownloadOxideWin && !string.IsNullOrEmpty(oxide.DownloadUrlWin))
		{
			await InstallPlatformOxideAsync(
				LocalizationManager.Get("LogOxideWinStart", _build.HeadingText, oxide.Tag),
				oxide.DownloadUrlWin,
				"Oxide.Rust.zip",
				oxide.CompilerUrlWin,
				oxide.CompilerFileWin,
				platformTask.TargetDirectory,
				ct);
		}

		if (platformTask.DownloadOxideLinux && !string.IsNullOrEmpty(oxide.DownloadUrlLinux))
		{
			await InstallPlatformOxideAsync(
				LocalizationManager.Get("LogOxideLinuxStart", _build.HeadingText, oxide.Tag),
				oxide.DownloadUrlLinux,
				"Oxide.Rust-linux.zip",
				oxide.CompilerUrlLinux,
				oxide.CompilerFileLinux,
				platformTask.TargetDirectory,
				ct);
		}
	}

	private async Task InstallPlatformOxideAsync(
		string startLog,
		string zipUrl,
		string zipFileName,
		string compilerUrl,
		string compilerFileName,
		string targetDirectory,
		CancellationToken ct)
	{
		AppendLog("");
		AppendLog(startLog);

		string zipDest = Path.Combine(targetDirectory, zipFileName);
		bool zipOk = await DownloadExtraFileSafeAsync(zipUrl, zipDest, zipFileName, ct);
		if (zipOk && !ct.IsCancellationRequested)
		{
			try
			{
				AppendLog(LocalizationManager.Get("LogOxideExtracting", targetDirectory));
				await Task.Run(() => ZipFile.ExtractToDirectory(zipDest, targetDirectory, overwriteFiles: true), ct);
				AppendLog(LocalizationManager.Get("LogOxideExtractedSuccess", targetDirectory));

				if (File.Exists(zipDest))
				{
					File.Delete(zipDest);
				}
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch (Exception ex)
			{
				AppendLog(LocalizationManager.Get("LogOxideError", $"{zipFileName}: {ex.Message}"));
			}
		}

		if (!ct.IsCancellationRequested && !string.IsNullOrEmpty(compilerUrl) && !string.IsNullOrEmpty(compilerFileName))
		{
			string compDest = Path.Combine(targetDirectory, compilerFileName);
			await DownloadExtraFileSafeAsync(compilerUrl, compDest, compilerFileName, ct);
		}
	}

	private async Task<bool> DownloadExtraFileSafeAsync(string url, string destPath, string displayName, CancellationToken ct)
	{
		string partPath = destPath + ".part";
		try
		{
			using HttpResponseMessage response = await _httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
			if (!response.IsSuccessStatusCode)
			{
				AppendLog(LocalizationManager.Get("LogOxideHttpError", (int)response.StatusCode) + $" ({displayName})");
				return false;
			}

			long totalBytes = response.Content.Headers.ContentLength ?? -1L;
			if (File.Exists(destPath) && totalBytes > 0L && new FileInfo(destPath).Length == totalBytes)
			{
				AppendLog(LocalizationManager.Get("LogOxideZipSaved", displayName, totalBytes));
				return true;
			}

			await using (Stream contentStream = await response.Content.ReadAsStreamAsync(ct))
			await using (FileStream fileStream = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true))
			{
				byte[] buffer = new byte[65536];
				long totalRead = 0L;
				DateTime lastUiUpdate = DateTime.MinValue;
				int read;
				while ((read = await contentStream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct)) > 0)
				{
					await fileStream.WriteAsync(buffer.AsMemory(0, read), ct);
					totalRead += read;

					DateTime now = DateTime.UtcNow;
					if ((now - lastUiUpdate).TotalMilliseconds >= 150)
					{
						lastUiUpdate = now;
						long snapshotRead = totalRead;
						Dispatcher.BeginInvoke(() =>
						{
							if (_isClosed) return;
							TxtCurrentFileName.Text = displayName;
							if (totalBytes > 0L)
							{
								double pct = (double)snapshotRead / (double)totalBytes * 100.0;
								ProgressCurrentFile.Value = pct;
								TxtFileProgressInfo.Text = $"{pct:F1}% ({FormatBytes(snapshotRead)} / {FormatBytes(totalBytes)})";
							}
							else
							{
								TxtFileProgressInfo.Text = FormatBytes(snapshotRead);
							}
						}, DispatcherPriority.Background);
					}
				}
			}

			if (File.Exists(destPath))
			{
				File.Delete(destPath);
			}
			File.Move(partPath, destPath);

			long finalSize = new FileInfo(destPath).Length;
			Dispatcher.BeginInvoke(() =>
			{
				if (_isClosed) return;
				TxtCurrentFileName.Text = displayName;
				ProgressCurrentFile.Value = 100.0;
				TxtFileProgressInfo.Text = $"100.0% ({FormatBytes(finalSize)} / {FormatBytes(finalSize)})";
			}, DispatcherPriority.Background);

			AppendLog(LocalizationManager.Get("LogOxideZipSaved", displayName, finalSize));
			return true;
		}
		catch (OperationCanceledException)
		{
			if (File.Exists(partPath))
			{
				try { File.Delete(partPath); } catch { }
			}
			throw;
		}
		catch (Exception ex)
		{
			if (File.Exists(partPath))
			{
				try { File.Delete(partPath); } catch { }
			}
			AppendLog(LocalizationManager.Get("LogOxideError", $"{displayName}: {ex.Message}"));
			return false;
		}
	}

	private void FlushProgressUi()
	{
		try
		{
			if (_isClosed || _isFinished) return;
			DownloadFileProgress? p = _pendingProgress;
			if (p == null) return;

			ProgressDownload.Value = _pendingOverallPercent;
			TxtTotalPercent.Text = $"{_pendingOverallPercent:F1}%";
			TxtTotalStatus.Text = LocalizationManager.Get("DownloadDepotProgress", _pendingPrefix, _pendingDepotIndex, _pendingTotalDepots, p.FileIndex, p.TotalFiles);

			TxtCurrentFileName.Text = p.RelativePath;
			TxtFileProgressInfo.Text = $"{p.FilePercent:F1}% ({FormatBytes(p.FileBytesDownloaded)} / {FormatBytes(p.FileTotalBytes)})";
			ProgressCurrentFile.Value = p.FilePercent;
		}
		finally
		{
			Interlocked.Exchange(ref _progressFlushScheduled, 0);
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

	protected override void OnClosing(CancelEventArgs e)
	{
		_isClosed = true;
		LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
		_speedTimer?.Stop();
		if (!_isFinished)
		{
			try
			{
				_cts.Cancel();
			}
			catch
			{
			}
		}
		base.OnClosing(e);
	}

	private void BtnCancel_Click(object sender, RoutedEventArgs e)
	{
		if (_isFinished)
		{
			Close();
			return;
		}
		_speedTimer?.Stop();
		_isCancelled = true;
		_cts.Cancel();
		AppendLog(LocalizationManager.Get("LogDownloadCancelled"));
		TxtTotalStatus.Text = LocalizationManager.Get("DownloadStatusCancelled");
		TxtDownloadSpeed.Text = $"0.00 {LocalizationManager.Get("SpeedUnitMB")}";
		TxtRemainingTime.Text = "—";
		TxtStatusBadge.Text = LocalizationManager.Get("StatusBadgeCancelled");
		TxtStatusBadge.Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68));
		IconStatusBadge.Data = (Geometry)FindResource("IconStop");
		IconStatusBadge.Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68));
		_isFinished = true;
		BtnCancel.Content = LocalizationManager.Get("BtnCloseWindow");
		BtnCancel.Style = (Style)FindResource("ModernBtn");
		IconHelper.SetIcon(BtnCancel, (Geometry)FindResource("IconCross"));
	}

	private void BtnCopyLog_Click(object sender, RoutedEventArgs e)
	{
		if (!string.IsNullOrEmpty(TxtLog.Text))
		{
			Clipboard.SetText(TxtLog.Text);
		}
	}

	private void BtnClearLog_Click(object sender, RoutedEventArgs e)
	{
		TxtLog.Clear();
	}

	private void BtnOpenFolder_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			Directory.CreateDirectory(_buildRootDirectory);
			Process.Start(new ProcessStartInfo
			{
				FileName = _buildRootDirectory,
				UseShellExecute = true
			});
		}
		catch
		{
		}
	}
}
