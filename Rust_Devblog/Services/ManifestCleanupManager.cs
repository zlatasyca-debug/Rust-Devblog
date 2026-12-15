using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;

namespace Rust_Devblog;

public static class ManifestCleanupManager
{
	private static readonly ConcurrentBag<string> DownloadedManifestFiles;

	static ManifestCleanupManager()
	{
		DownloadedManifestFiles = new ConcurrentBag<string>();
		AppDomain.CurrentDomain.ProcessExit += (object? s, EventArgs e) =>
		{
			CleanupDownloadedManifests();
		};
	}

	public static void RegisterDownloadedManifest(string filePath)
	{
		if (!string.IsNullOrWhiteSpace(filePath) && !DownloadedManifestFiles.Contains(filePath))
		{
			DownloadedManifestFiles.Add(filePath);
		}
	}

	public static void CleanupDownloadedManifests()
	{
		foreach (string downloadedManifestFile in DownloadedManifestFiles)
		{
			try
			{
				if (File.Exists(downloadedManifestFile))
				{
					File.Delete(downloadedManifestFile);
				}
			}
			catch
			{
			}
		}
		try
		{
			string tempPath = Path.Combine(Path.GetTempPath(), "RustDevblog", "manifest");
			if (Directory.Exists(tempPath))
			{
				string[] files = Directory.GetFiles(tempPath, "*.manifest");
				foreach (string path2 in files)
				{
					try { File.Delete(path2); } catch { }
				}
				if (Directory.GetFileSystemEntries(tempPath).Length == 0)
				{
					try { Directory.Delete(tempPath, recursive: false); } catch { }
				}
			}

			// Очистка устаревших папок data/manifest если они были созданы ранее
			string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "manifest");
			if (Directory.Exists(path))
			{
				string[] files = Directory.GetFiles(path, "*.manifest");
				foreach (string path2 in files)
				{
					try { File.Delete(path2); } catch { }
				}
				if (Directory.GetFileSystemEntries(path).Length == 0)
				{
					try { Directory.Delete(path, recursive: false); } catch { }
				}
			}
			string dataDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
			if (Directory.Exists(dataDir) && Directory.GetFileSystemEntries(dataDir).Length == 0)
			{
				try { Directory.Delete(dataDir, recursive: false); } catch { }
			}
		}
		catch
		{
		}
	}
}
