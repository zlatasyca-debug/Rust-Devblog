using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Rust_Devblog;

public static class AppIdPatcher
{
	private static readonly byte[] RustTargetPattern = new byte[4] { 74, 218, 3, 0 }; // 252490

	private static readonly byte[] RustServerTargetPattern = new byte[4] { 246, 241, 3, 0 }; // 258550

	private static readonly byte[] SpacewarPattern = new byte[4] { 224, 1, 0, 0 }; // 480

	public static PatchInspectResult InspectFolder(string folderPath, bool isServer)
	{
		PatchInspectResult patchInspectResult = new PatchInspectResult();
		if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
		{
			patchInspectResult.StatusMessage = LocalizationManager.Get("PatcherFileNotFound");
			return patchInspectResult;
		}
		List<string> list = FindCandidateFiles(folderPath, isServer);
		if (list.Count == 0)
		{
			patchInspectResult.StatusMessage = LocalizationManager.Get("PatcherFileNotFound");
			return patchInspectResult;
		}
		bool flag = false;
		bool isServerAppId = false;
		bool flag2 = false;
		string filePath = list.First();
		foreach (string item in list)
		{
			try
			{
				byte[] source = File.ReadAllBytes(item);
				if (HasPattern(source, RustTargetPattern))
				{
					flag = true;
					filePath = item;
					break;
				}
				if (isServer && HasPattern(source, RustServerTargetPattern))
				{
					flag = true;
					isServerAppId = true;
					filePath = item;
					break;
				}
				if (HasPattern(source, SpacewarPattern))
				{
					flag2 = true;
					filePath = item;
				}
			}
			catch
			{
			}
		}
		patchInspectResult.FilePath = filePath;
		if (flag)
		{
			patchInspectResult.DetectedAppId = isServerAppId ? LocalizationManager.Get("PatcherDetectedServerId") : LocalizationManager.Get("PatcherDetectedClientId");
			patchInspectResult.IsAlreadyPatched = false;
			patchInspectResult.CanPatch = true;
			patchInspectResult.StatusMessage = (isServer ? LocalizationManager.Get("PatcherMsgServerDetected") : LocalizationManager.Get("PatcherMsgClientDetected"));
			return patchInspectResult;
		}
		bool flag3 = false;
		string path = Path.Combine(folderPath, "steam_appid.txt");
		if (File.Exists(path))
		{
			try
			{
				if (File.ReadAllText(path).Trim() == "480")
				{
					flag3 = true;
				}
			}
			catch
			{
			}
		}
		if (flag3 | flag2)
		{
			patchInspectResult.DetectedAppId = "480 (Spacewar / No-Steam)";
			patchInspectResult.IsAlreadyPatched = true;
			patchInspectResult.CanPatch = true;
			patchInspectResult.StatusMessage = LocalizationManager.Get("PatcherMsgAlreadyPatched");
			return patchInspectResult;
		}
		patchInspectResult.DetectedAppId = LocalizationManager.Get("PatcherUnknownAppId");
		patchInspectResult.IsAlreadyPatched = false;
		patchInspectResult.CanPatch = true;
		patchInspectResult.StatusMessage = LocalizationManager.Get("PatcherMsgUnknownDetected");
		return patchInspectResult;
	}

	public static (bool Success, string Message, string FilePath) PatchFolder(string folderPath, bool isServer)
	{
		try
		{
			if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
			{
				return (Success: false, Message: LocalizationManager.Get("PatcherFileNotFound"), FilePath: "");
			}
			List<string> list = FindCandidateFiles(folderPath, isServer);
			if (list.Count == 0)
			{
				return (Success: false, Message: LocalizationManager.Get("PatcherFileNotFound"), FilePath: "");
			}
			int num = 0;
			int num2 = 0;
			string text = "";
			foreach (string item in list)
			{
				byte[] array = File.ReadAllBytes(item);
				int replaced = ReplaceAllPatterns(array, RustTargetPattern, SpacewarPattern);
				if (isServer)
				{
					replaced += ReplaceAllPatterns(array, RustServerTargetPattern, SpacewarPattern);
				}
				if (replaced > 0)
				{
					File.WriteAllBytes(item, array);
					num++;
					text = item;
				}
				else if (HasPattern(array, SpacewarPattern))
				{
					num2++;
					if (string.IsNullOrEmpty(text))
					{
						text = item;
					}
				}
			}
			try
			{
				File.WriteAllText(Path.Combine(folderPath, "steam_appid.txt"), "480", Encoding.UTF8);
			}
			catch
			{
			}
			if (num > 0)
			{
				string fileName = Path.GetFileName(text);
				return (Success: true, Message: LocalizationManager.Get("PatcherSuccess", fileName), FilePath: text);
			}
			if (num2 > 0)
			{
				string fileName2 = Path.GetFileName(text);
				return (Success: true, Message: LocalizationManager.Get("PatcherAlreadyPatched", fileName2), FilePath: text);
			}
			return (Success: false, Message: LocalizationManager.Get("PatcherFileNotFound"), FilePath: list.First());
		}
		catch (Exception ex)
		{
			return (Success: false, Message: LocalizationManager.Get("LogErrorPrefix", ex.Message), FilePath: "");
		}
	}

	private static List<string> FindCandidateFiles(string folderPath, bool isServer)
	{
		List<string> list = new List<string>();
		if (isServer)
		{
			string text = Path.Combine(folderPath, "RustDedicated_Data", "Managed", "Assembly-CSharp.dll");
			if (File.Exists(text))
			{
				list.Add(text);
			}
			else
			{
				string[] array = new string[3]
				{
					Path.Combine(folderPath, "RustServer_Data", "Managed", "Assembly-CSharp.dll"),
					Path.Combine(folderPath, "Managed", "Assembly-CSharp.dll"),
					Path.Combine(folderPath, "Assembly-CSharp.dll")
				};
				foreach (string text2 in array)
				{
					if (File.Exists(text2) && !list.Contains(text2))
					{
						list.Add(text2);
					}
				}
				if (list.Count == 0)
				{
					try
					{
						List<string> collection = Directory.GetFiles(folderPath, "Assembly-CSharp.dll", SearchOption.AllDirectories).ToList();
						list.AddRange(collection);
					}
					catch
					{
					}
				}
			}
		}
		else
		{
			string text3 = Path.Combine(folderPath, "GameAssembly.dll");
			if (File.Exists(text3))
			{
				list.Add(text3);
			}
			else
			{
				string[] array = new string[3]
				{
					Path.Combine(folderPath, "RustClient_Data", "Managed", "Assembly-CSharp.dll"),
					Path.Combine(folderPath, "Managed", "Assembly-CSharp.dll"),
					Path.Combine(folderPath, "Assembly-CSharp.dll")
				};
				foreach (string text4 in array)
				{
					if (File.Exists(text4) && !list.Contains(text4))
					{
						list.Add(text4);
					}
				}
				if (list.Count == 0)
				{
					try
					{
						List<string> list2 = Directory.GetFiles(folderPath, "GameAssembly.dll", SearchOption.AllDirectories).ToList();
						if (list2.Count == 0)
						{
							list2 = Directory.GetFiles(folderPath, "Assembly-CSharp.dll", SearchOption.AllDirectories).ToList();
						}
						list.AddRange(list2);
					}
					catch
					{
					}
				}
			}
		}
		return list.Distinct().ToList();
	}

	private static int ReplaceAllPatterns(byte[] source, byte[] targetPattern, byte[] replacementPattern)
	{
		int num = 0;
		int num2 = targetPattern.Length;
		for (int i = 0; i <= source.Length - num2; i++)
		{
			bool flag = true;
			for (int j = 0; j < num2; j++)
			{
				if (source[i + j] != targetPattern[j])
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				for (int k = 0; k < replacementPattern.Length; k++)
				{
					source[i + k] = replacementPattern[k];
				}
				num++;
				i += num2 - 1;
			}
		}
		return num;
	}

	private static bool HasPattern(byte[] source, byte[] pattern)
	{
		int num = pattern.Length;
		for (int i = 0; i <= source.Length - num; i++)
		{
			bool flag = true;
			for (int j = 0; j < num; j++)
			{
				if (source[i + j] != pattern[j])
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				return true;
			}
		}
		return false;
	}
}
