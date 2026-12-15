using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using SteamKit2;
using SteamKit2.CDN;

namespace Rust_Devblog;

public class DepotFileDownloader
{
	private readonly HttpClient _httpClient;

	private readonly Client _cdnClient;

	private readonly SteamContent _steamContent;

	private readonly uint _depotId;

	private readonly byte[] _depotKey;

	public DepotFileDownloader(HttpClient httpClient, SteamClient steamClient, uint depotId, string hexDepotKey)
	{
		_httpClient = httpClient;
		_cdnClient = new Client(steamClient);
		lock (steamClient)
		{
			SteamContent steamContent = steamClient.GetHandler<SteamContent>();
			if (steamContent == null)
			{
				steamContent = new SteamContent();
				steamClient.AddHandler(steamContent);
			}
			_steamContent = steamContent;
		}
		_depotId = depotId;
		_depotKey = HexStringToByteArray(hexDepotKey);
	}

	public async Task DownloadFromManifestAsync(byte[] manifestData, string outputDirectory, Action<string> onProgress, Action<double> onProgressPercent, Action<string> onFileStatus, Action<DownloadFileProgress>? onDetailedProgress = null, CancellationToken cancellationToken = default(CancellationToken))
	{
		DepotManifest manifest;
		try
		{
			manifest = DepotManifest.Deserialize(manifestData);
			manifest.DecryptFilenames(_depotKey);
			onProgress?.Invoke(LocalizationManager.Get("LogManifestDecrypted"));
		}
		catch (Exception ex)
		{
			onProgress?.Invoke(LocalizationManager.Get("LogErrorDecryptManifest", ex.Message));
			return;
		}
		onProgress?.Invoke(LocalizationManager.Get("LogManifestFilesCount", manifest.Files.Count));
		IReadOnlyCollection<Server> servers;
		try
		{
			servers = await _steamContent.GetServersForSteamPipe(null, 20u);
			if (servers.Count == 0)
			{
				onProgress?.Invoke(LocalizationManager.Get("LogErrorNoCdnServers"));
				return;
			}
		}
		catch (Exception ex2)
		{
			onProgress?.Invoke(LocalizationManager.Get("LogErrorGetCdnServers", ex2.Message));
			return;
		}
		long totalBytesToDownload = manifest.Files.Sum((DepotManifest.FileData f) => (long)f.TotalSize);
		long totalBytesDownloaded = 0L;
		DateTime lastReportTime = DateTime.Now;
		long lastReportedBytes = 0L;
		double currentSpeed = 0.0;
		int totalFiles = manifest.Files.Count;
		List<DepotManifest.FileData> incompleteFiles = new List<DepotManifest.FileData>();
		for (int fileIndex = 0; fileIndex < totalFiles; fileIndex++)
		{
			cancellationToken.ThrowIfCancellationRequested();
			DepotManifest.FileData file = manifest.Files[fileIndex];
			string path = file.FileName.Replace('\\', Path.DirectorySeparatorChar);
			string safeRelativePath = SanitizeRelativePath(path);
			string fullPath = Path.Combine(outputDirectory, safeRelativePath);
			string directoryName = Path.GetDirectoryName(fullPath);
			if (!string.IsNullOrEmpty(directoryName))
			{
				if (File.Exists(directoryName))
				{
					string destFileName = directoryName + "_is_actually_a_file";
					File.Move(directoryName, destFileName);
				}
				Directory.CreateDirectory(directoryName);
			}
			if (Directory.Exists(fullPath))
			{
				onProgress?.Invoke(LocalizationManager.Get("LogFileSkippedDir", fileIndex + 1, totalFiles, safeRelativePath));
				totalBytesDownloaded += (long)file.TotalSize;
				continue;
			}
			if (file.TotalSize == 0L)
			{
				File.WriteAllBytes(fullPath, Array.Empty<byte>());
				onProgress?.Invoke(LocalizationManager.Get("LogFileEmpty", fileIndex + 1, totalFiles, safeRelativePath));
				continue;
			}
			if (File.Exists(fullPath) && new FileInfo(fullPath).Length == (long)file.TotalSize)
			{
				onProgress?.Invoke(LocalizationManager.Get("LogFileSkippedExists", fileIndex + 1, totalFiles, safeRelativePath));
				totalBytesDownloaded += (long)file.TotalSize;
				lastReportedBytes = totalBytesDownloaded;
				lastReportTime = DateTime.Now;
				double obj = ((totalBytesToDownload > 0) ? ((double)totalBytesDownloaded / (double)totalBytesToDownload * 100.0) : 100.0);
				onProgressPercent?.Invoke(obj);
				onDetailedProgress?.Invoke(new DownloadFileProgress
				{
					RelativePath = safeRelativePath,
					FileIndex = fileIndex + 1,
					TotalFiles = totalFiles,
					FileBytesDownloaded = (long)file.TotalSize,
					FileTotalBytes = (long)file.TotalSize,
					FilePercent = 100.0,
					DepotBytesDownloaded = totalBytesDownloaded,
					DepotTotalBytes = totalBytesToDownload,
					DepotPercent = obj,
					BytesPerSecond = currentSpeed
				});
				continue;
			}
			onProgress?.Invoke(LocalizationManager.Get("LogFileStart", fileIndex + 1, totalFiles, safeRelativePath, file.TotalSize));
			long fileBytesDownloaded = 0L;
			long fileSize = (long)file.TotalSize;
			bool fileHasError = false;
			using (FileStream fileStream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None))
			{
				foreach (DepotManifest.ChunkData chunk in file.Chunks)
				{
					cancellationToken.ThrowIfCancellationRequested();
					string chunkIdHex = BitConverter.ToString(chunk.ChunkID).Replace("-", "").ToLowerInvariant();
					byte[] array = await DownloadChunkWithRetryAsync(chunk, chunkIdHex, servers, onProgress, cancellationToken);
					if (array == null)
					{
						fileHasError = true;
						continue;
					}
					fileStream.Position = (long)chunk.Offset;
					fileStream.Write(array, 0, array.Length);
					fileBytesDownloaded += array.Length;
					totalBytesDownloaded += array.Length;
					DateTime now = DateTime.Now;
					double dt = (now - lastReportTime).TotalSeconds;
					if (dt >= 0.15 || fileBytesDownloaded >= fileSize)
					{
						double num = ((fileSize > 0) ? ((double)fileBytesDownloaded / (double)fileSize * 100.0) : 100.0);
						double num2 = ((totalBytesToDownload > 0) ? ((double)totalBytesDownloaded / (double)totalBytesToDownload * 100.0) : 100.0);
						if (dt > 0.0)
						{
							currentSpeed = (totalBytesDownloaded - lastReportedBytes) / dt;
						}
						double num3 = currentSpeed / 1048576.0;
						onFileStatus?.Invoke(LocalizationManager.Get("StatusDownloadingFile", safeRelativePath, num, num2, num3));
						onProgressPercent?.Invoke(num2);
						onDetailedProgress?.Invoke(new DownloadFileProgress
						{
							RelativePath = safeRelativePath,
							FileIndex = fileIndex + 1,
							TotalFiles = totalFiles,
							FileBytesDownloaded = fileBytesDownloaded,
							FileTotalBytes = fileSize,
							FilePercent = num,
							DepotBytesDownloaded = totalBytesDownloaded,
							DepotTotalBytes = totalBytesToDownload,
							DepotPercent = num2,
							BytesPerSecond = currentSpeed
						});
						lastReportTime = now;
						lastReportedBytes = totalBytesDownloaded;
					}
				}
				fileStream.SetLength(fileSize);
			}
			if (fileHasError || new FileInfo(fullPath).Length != fileSize)
			{
				incompleteFiles.Add(file);
				continue;
			}
			onDetailedProgress?.Invoke(new DownloadFileProgress
			{
				RelativePath = safeRelativePath,
				FileIndex = fileIndex + 1,
				TotalFiles = totalFiles,
				FileBytesDownloaded = fileSize,
				FileTotalBytes = fileSize,
				FilePercent = 100.0,
				DepotBytesDownloaded = totalBytesDownloaded,
				DepotTotalBytes = totalBytesToDownload,
				DepotPercent = ((totalBytesToDownload > 0) ? ((double)totalBytesDownloaded / (double)totalBytesToDownload * 100.0) : 100.0),
				BytesPerSecond = currentSpeed
			});
			onProgress?.Invoke(LocalizationManager.Get("LogFileFinished", fileIndex + 1, totalFiles, safeRelativePath));
		}
		if (incompleteFiles.Count > 0)
		{
			onProgress?.Invoke(LocalizationManager.Get("LogVerificationPass", incompleteFiles.Count));
			List<DepotManifest.FileData> list = incompleteFiles.ToList();
			foreach (DepotManifest.FileData file in list)
			{
				string path2 = file.FileName.Replace('\\', Path.DirectorySeparatorChar);
				string fullPath = SanitizeRelativePath(path2);
				string safeRelativePath = Path.Combine(outputDirectory, fullPath);
				long fileSize = (long)file.TotalSize;
				try
				{
					using (FileStream fileStream = new FileStream(safeRelativePath, FileMode.Create, FileAccess.Write, FileShare.None))
					{
						foreach (DepotManifest.ChunkData chunk in file.Chunks)
						{
							cancellationToken.ThrowIfCancellationRequested();
							string chunkIdHex2 = BitConverter.ToString(chunk.ChunkID).Replace("-", "").ToLowerInvariant();
							byte[] array2 = await DownloadChunkWithRetryAsync(chunk, chunkIdHex2, servers, onProgress, cancellationToken);
							if (array2 != null)
							{
								fileStream.Position = (long)chunk.Offset;
								fileStream.Write(array2, 0, array2.Length);
							}
						}
						fileStream.SetLength(fileSize);
					}
					if (new FileInfo(safeRelativePath).Length == fileSize)
					{
						incompleteFiles.Remove(file);
						onProgress?.Invoke(LocalizationManager.Get("LogFileFinished", 0, totalFiles, fullPath));
					}
				}
				catch
				{
				}
			}
			if (incompleteFiles.Count == 0)
			{
				onProgress?.Invoke(LocalizationManager.Get("LogVerificationSuccess"));
			}
			else
			{
				onProgress?.Invoke(LocalizationManager.Get("LogVerificationWarning", incompleteFiles.Count));
			}
		}
		onProgressPercent?.Invoke(100.0);
		onFileStatus?.Invoke(LocalizationManager.Get("StatusDepotCompleted"));
		onProgress?.Invoke(LocalizationManager.Get("LogDepotFinished", _depotId));
	}

	private static string SanitizeRelativePath(string path)
	{
		char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
		string[] segments = path.Split(new char[2] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
		List<string> list = new List<string>(segments.Length);
		foreach (string text in segments)
		{
			if (text == "." || text == "..")
			{
				continue;
			}
			string text2 = new string(text.Select(c => (!invalidFileNameChars.Contains(c)) ? c : '_').ToArray()).TrimEnd(' ', '.');
			if (string.IsNullOrEmpty(text2))
			{
				text2 = "_";
			}
			string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(text2);
			bool isReserved = fileNameWithoutExtension.Equals("CON", StringComparison.OrdinalIgnoreCase)
				|| fileNameWithoutExtension.Equals("PRN", StringComparison.OrdinalIgnoreCase)
				|| fileNameWithoutExtension.Equals("AUX", StringComparison.OrdinalIgnoreCase)
				|| fileNameWithoutExtension.Equals("NUL", StringComparison.OrdinalIgnoreCase)
				|| (fileNameWithoutExtension.Length == 4
					&& (fileNameWithoutExtension.StartsWith("LPT", StringComparison.OrdinalIgnoreCase) || fileNameWithoutExtension.StartsWith("COM", StringComparison.OrdinalIgnoreCase))
					&& char.IsBetween(fileNameWithoutExtension[3], '1', '9'));

			if (isReserved)
			{
				text2 = "_" + text2;
			}
			list.Add(text2);
		}
		if (list.Count != 0)
		{
			return Path.Combine(list.ToArray());
		}
		return "_";
	}

	private async Task<byte[]?> DownloadChunkWithRetryAsync(DepotManifest.ChunkData chunk, string chunkIdHex, IReadOnlyCollection<Server> servers, Action<string> onProgress, CancellationToken cancellationToken = default(CancellationToken))
	{
		foreach (Server server in servers)
		{
			for (int attempt = 1; attempt <= 3; attempt++)
			{
				cancellationToken.ThrowIfCancellationRequested();
				try
				{
					byte[] decryptedChunk = new byte[chunk.UncompressedLength];
					await _cdnClient.DownloadDepotChunkAsync(_depotId, chunk, server, decryptedChunk, _depotKey);
					return decryptedChunk;
				}
				catch (HttpRequestException ex) when (ex.InnerException is SocketException)
				{
					onProgress?.Invoke(LocalizationManager.Get("LogCdnNetworkError", server.Host, ex.Message));
				}
				catch (Exception ex2)
				{
					if (attempt == 3)
					{
						onProgress?.Invoke(LocalizationManager.Get("LogCdnError", server.Host, ex2.Message));
					}
					else
					{
						await Task.Delay(1000, cancellationToken);
					}
					continue;
				}
				break;
			}
		}
		return null;
	}

	public static byte[] HexStringToByteArray(string hex)
	{
		hex = hex.Replace(" ", "").Trim();
		if (hex.Length % 2 != 0)
		{
			throw new ArgumentException(LocalizationManager.Get("HexKeyInvalidLength"));
		}
		byte[] array = new byte[hex.Length / 2];
		for (int i = 0; i < hex.Length; i += 2)
		{
			array[i / 2] = Convert.ToByte(hex.Substring(i, 2), 16);
		}
		return array;
	}
}
