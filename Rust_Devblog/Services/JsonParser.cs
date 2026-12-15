using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Rust_Devblog;

public static class JsonParser
{
	public static List<BuildGroup> ParseServerBuilds(string serverJson, string oxideJson = "", string protocolJson = "", string devblogsJson = "")
	{
		Dictionary<DateTime, DevblogEntry> devblogMap = ParseDevblogsJson(devblogsJson);
		(Dictionary<string, string> stringMap, List<KeyValuePair<DateTime, string>> sortedDateMap) tuple = ParseProtocolMaps(protocolJson);
		Dictionary<string, string> item = tuple.stringMap;
		List<KeyValuePair<DateTime, string>> item2 = tuple.sortedDateMap;
		List<BuildGroup> list = ParseDepotJson(serverJson, 258550u, isServer: true, item, item2, devblogMap);
		Dictionary<string, OxideInfo> dictionary = ParseOxideJson(oxideJson);
		DateTime minOxideDate = DateTime.MaxValue;
		foreach (string k in dictionary.Keys)
		{
			if (DateTime.TryParseExact(k, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsedKeyDate) && parsedKeyDate.Date < minOxideDate)
			{
				minOxideDate = parsedKeyDate.Date;
			}
		}
		foreach (BuildGroup item3 in list)
		{
			if (item3.Oxide == null || (string.IsNullOrEmpty(item3.Oxide.DownloadUrlWin) && string.IsNullOrEmpty(item3.Oxide.DownloadUrlLinux)))
			{
				string key = ExtractMonthYear(item3.DateLabel);
				DateTime tsDate = ParseTimestamp(item3.DateLabel);
				string tsDateKey = ((tsDate != DateTime.MinValue) ? tsDate.Date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) : "");
				if (!string.IsNullOrEmpty(tsDateKey) && dictionary.TryGetValue(tsDateKey, out var valueTs))
				{
					item3.Oxide = valueTs;
					continue;
				}
				if (!string.IsNullOrEmpty(item3.DevblogDate) && dictionary.TryGetValue(item3.DevblogDate, out var value))
				{
					item3.Oxide = value;
					continue;
				}
				if (!string.IsNullOrEmpty(item3.DevblogTitle) && dictionary.TryGetValue(item3.DevblogTitle, out var value2))
				{
					item3.Oxide = value2;
					continue;
				}
				if (dictionary.TryGetValue(item3.DateLabel, out var value3))
				{
					item3.Oxide = value3;
					continue;
				}
				if (dictionary.TryGetValue(key, out var value4))
				{
					item3.Oxide = value4;
					continue;
				}
				if (dictionary.Count == 0 || (tsDate != DateTime.MinValue && minOxideDate != DateTime.MaxValue && tsDate.Date >= minOxideDate))
				{
					item3.Oxide = new OxideInfo
					{
						Tag = "latest",
						DownloadUrlWin = "https://github.com/OxideMod/Oxide.Rust/releases/latest/download/Oxide.Rust.zip",
						DownloadUrlLinux = "https://github.com/OxideMod/Oxide.Rust/releases/latest/download/Oxide.Rust-linux.zip",
						CompilerUrlWin = "https://downloads.oxidemod.com/artifacts/Oxide.Compiler/master/win-x64.Compiler.exe",
						CompilerFileWin = "Oxide.Compiler.exe",
						CompilerUrlLinux = "https://downloads.oxidemod.com/artifacts/Oxide.Compiler/master/linux-x64.Compiler",
						CompilerFileLinux = "Oxide.Compiler"
					};
				}
			}
		}
		return list;
	}

	public static List<BuildGroup> ParseClientBuilds(string clientJson, string protocolJson = "", string devblogsJson = "")
	{
		Dictionary<DateTime, DevblogEntry> devblogMap = ParseDevblogsJson(devblogsJson);
		var (protocolStringMap, sortedDateMap) = ParseProtocolMaps(protocolJson);
		return ParseDepotJson(clientJson, 252490u, isServer: false, protocolStringMap, sortedDateMap, devblogMap);
	}

	private static List<BuildGroup> ParseDepotJson(string json, uint appId, bool isServer, Dictionary<string, string> protocolStringMap, List<KeyValuePair<DateTime, string>> sortedDateMap, Dictionary<DateTime, DevblogEntry> devblogMap)
	{
		Dictionary<string, BuildGroup> dictionary = new Dictionary<string, BuildGroup>();
		if (string.IsNullOrWhiteSpace(json) || json == "{}")
		{
			return new List<BuildGroup>();
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(Regex.Replace(json, "(?<=\")\\s+(?=\")", ""));
			JsonElement rootElement = jsonDocument.RootElement;
			Dictionary<string, string> dictionary2 = new Dictionary<string, string>();
			if (rootElement.TryGetProperty("DecryptionKey", out var value))
			{
				foreach (JsonProperty item in value.EnumerateObject())
				{
					string value2 = "";
					JsonElement value4;
					if (item.Value.TryGetProperty("Key", out var value3))
					{
						value2 = value3.GetString()?.Trim() ?? "";
					}
					else if (item.Value.TryGetProperty("DecryptionKey", out value4))
					{
						value2 = value4.GetString()?.Trim() ?? "";
					}
					dictionary2[item.Name.Trim()] = value2;
				}
			}
			Dictionary<string, string> dictionary3 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			if ((rootElement.TryGetProperty("Protocol", out var value5) || rootElement.TryGetProperty("protocols", out value5)) && value5.ValueKind == JsonValueKind.Object)
			{
				foreach (JsonProperty item2 in value5.EnumerateObject())
				{
					string key = item2.Name.Trim();
					string value6 = ((item2.Value.ValueKind != JsonValueKind.String) ? item2.Value.GetRawText().Trim() : (item2.Value.GetString()?.Trim() ?? ""));
					if (!string.IsNullOrEmpty(value6))
					{
						dictionary3[key] = value6;
					}
				}
			}
			if (rootElement.TryGetProperty("depot", out var value7))
			{
				foreach (JsonProperty item3 in value7.EnumerateObject())
				{
					string text = item3.Name.Trim();
					if (!uint.TryParse(text, out var depotId))
					{
						continue;
					}
					string decryptionKey = (dictionary2.ContainsKey(text) ? dictionary2[text] : "");
					string type = MapDepotType(depotId, isServer);
					foreach (JsonProperty item4 in item3.Value.EnumerateObject())
					{
						string text2 = item4.Name.Trim();
						string manifestId = "";
						string text3 = "";
						if (item4.Value.ValueKind == JsonValueKind.String)
						{
							manifestId = item4.Value.GetString()?.Trim() ?? "";
						}
						else if (item4.Value.ValueKind == JsonValueKind.Object)
						{
							if (item4.Value.TryGetProperty("manifest", out var value8) || item4.Value.TryGetProperty("manifestid", out value8))
							{
								manifestId = value8.GetString()?.Trim() ?? "";
							}
							if (item4.Value.TryGetProperty("protocol", out var value9) || item4.Value.TryGetProperty("proto", out value9))
							{
								text3 = ((value9.ValueKind != JsonValueKind.String) ? value9.GetRawText().Trim() : (value9.GetString()?.Trim() ?? ""));
							}
						}
						if (string.IsNullOrEmpty(text3))
						{
							text3 = ResolveProtocol(text2, manifestId, dictionary3, protocolStringMap, sortedDateMap);
						}
						DateTime dateTime = ParseTimestamp(text2);
						string text4 = "";
						string text5 = "";
						OxideInfo oxideInfo = null;
						if (dateTime != DateTime.MinValue && devblogMap.TryGetValue(dateTime.Date, out DevblogEntry value10))
						{
							text4 = value10.Title;
							text5 = value10.Date;
							if (string.IsNullOrEmpty(text3) && !string.IsNullOrEmpty(value10.Protocol))
							{
								text3 = value10.Protocol;
							}
							if (!string.IsNullOrEmpty(value10.OxideTag) || !string.IsNullOrEmpty(value10.OxideWinUrl))
							{
								string text6 = (string.IsNullOrEmpty(value10.OxideTag) ? "latest" : value10.OxideTag);
								string downloadUrlWin = (string.IsNullOrEmpty(value10.OxideWinUrl) ? ("https://github.com/OxideMod/Oxide.Rust/releases/download/" + text6 + "/Oxide.Rust.zip") : value10.OxideWinUrl);
								string downloadUrlLinux = (string.IsNullOrEmpty(value10.OxideLinuxUrl) ? ("https://github.com/OxideMod/Oxide.Rust/releases/download/" + text6 + "/Oxide.Rust-linux.zip") : value10.OxideLinuxUrl);
								oxideInfo = new OxideInfo
								{
									Tag = text6,
									DownloadUrlWin = downloadUrlWin,
									DownloadUrlLinux = downloadUrlLinux
								};
							}
						}
						if (!dictionary.ContainsKey(text2))
						{
							dictionary[text2] = new BuildGroup
							{
								DateLabel = text2,
								DevblogTitle = text4,
								DevblogDate = text5,
								Protocol = text3,
								Oxide = oxideInfo
							};
						}
						else
						{
							if (!string.IsNullOrEmpty(text3) && string.IsNullOrEmpty(dictionary[text2].Protocol))
							{
								dictionary[text2].Protocol = text3;
							}
							if (!string.IsNullOrEmpty(text4) && string.IsNullOrEmpty(dictionary[text2].DevblogTitle))
							{
								dictionary[text2].DevblogTitle = text4;
							}
							if (!string.IsNullOrEmpty(text5) && string.IsNullOrEmpty(dictionary[text2].DevblogDate))
							{
								dictionary[text2].DevblogDate = text5;
							}
							if (oxideInfo != null && dictionary[text2].Oxide == null)
							{
								dictionary[text2].Oxide = oxideInfo;
							}
						}
						if (!dictionary[text2].Depots.Any((DepotInfo d) => d.DepotId == depotId && d.ManifestId == manifestId))
						{
							dictionary[text2].Depots.Add(new DepotInfo
							{
								AppId = appId,
								DepotId = depotId,
								ManifestId = manifestId,
								DecryptionKey = decryptionKey,
								Timestamp = text2,
								Type = type,
								Protocol = text3
							});
						}
					}
				}
			}
		}
		catch
		{
		}
		return dictionary.Values.OrderByDescending((BuildGroup g) => ParseTimestamp(g.DateLabel)).ToList();
	}

	private static string ResolveProtocol(string timestamp, string manifestId, Dictionary<string, string> embeddedMap, Dictionary<string, string> stringMap, List<KeyValuePair<DateTime, string>> sortedDateMap)
	{
		if (embeddedMap.TryGetValue(timestamp, out string value))
		{
			return value;
		}
		if (!string.IsNullOrEmpty(manifestId) && embeddedMap.TryGetValue(manifestId, out string value2))
		{
			return value2;
		}
		if (stringMap.TryGetValue(timestamp, out string value3))
		{
			return value3;
		}
		if (!string.IsNullOrEmpty(manifestId) && stringMap.TryGetValue(manifestId, out string value4))
		{
			return value4;
		}
		DateTime dateTime = ParseTimestamp(timestamp);
		if (dateTime != DateTime.MinValue && sortedDateMap.Count > 0)
		{
			DateTime date = dateTime.Date;
			foreach (KeyValuePair<DateTime, string> item in sortedDateMap)
			{
				if (item.Key.Date == date)
				{
					return item.Value;
				}
			}
		}
		return "";
	}

	private static Dictionary<DateTime, DevblogEntry> ParseDevblogsJson(string devblogsJson)
	{
		Dictionary<DateTime, DevblogEntry> dictionary = new Dictionary<DateTime, DevblogEntry>();
		if (string.IsNullOrWhiteSpace(devblogsJson) || devblogsJson == "[]")
		{
			return dictionary;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(devblogsJson);
			if (jsonDocument.RootElement.ValueKind == JsonValueKind.Array)
			{
				foreach (JsonElement item in jsonDocument.RootElement.EnumerateArray())
				{
					string title = "";
					string text = "";
					string protocol = "";
					string oxideTag = "";
					string oxideWinUrl = "";
					string oxideLinuxUrl = "";
					if (item.TryGetProperty("devblog_title", out var value))
					{
						title = value.GetString()?.Trim() ?? "";
					}
					if (item.TryGetProperty("date", out var value2))
					{
						text = value2.GetString()?.Trim() ?? "";
					}
					if (item.TryGetProperty("protocol", out var value3))
					{
						protocol = value3.GetString()?.Trim() ?? value3.GetRawText().Trim();
					}
					if (item.TryGetProperty("oxide_tag", out var value4) || item.TryGetProperty("oxide", out value4))
					{
						oxideTag = value4.GetString()?.Trim() ?? value4.GetRawText().Trim();
					}
					if (item.TryGetProperty("oxide_win", out var value5) || item.TryGetProperty("download_windows", out value5))
					{
						oxideWinUrl = value5.GetString()?.Trim() ?? "";
					}
					if (item.TryGetProperty("oxide_linux", out var value6) || item.TryGetProperty("download_linux", out value6))
					{
						oxideLinuxUrl = value6.GetString()?.Trim() ?? "";
					}
					if (!string.IsNullOrEmpty(text) && DateTime.TryParseExact(text, new string[4] { "d.M.yyyy", "dd.MM.yyyy", "d.MM.yyyy", "dd.M.yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
					{
						dictionary[result.Date] = new DevblogEntry
						{
							Title = title,
							Date = text,
							Protocol = protocol,
							OxideTag = oxideTag,
							OxideWinUrl = oxideWinUrl,
							OxideLinuxUrl = oxideLinuxUrl
						};
					}
				}
			}
		}
		catch
		{
		}
		return dictionary;
	}

	private static (Dictionary<string, string> stringMap, List<KeyValuePair<DateTime, string>> sortedDateMap) ParseProtocolMaps(string protocolJson)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		Dictionary<DateTime, string> dictionary2 = new Dictionary<DateTime, string>();
		if (string.IsNullOrWhiteSpace(protocolJson) || protocolJson == "{}")
		{
			return (stringMap: dictionary, sortedDateMap: new List<KeyValuePair<DateTime, string>>());
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(protocolJson);
			JsonElement rootElement = jsonDocument.RootElement;
			JsonElement jsonElement = rootElement;
			if (rootElement.TryGetProperty("Protocol", out var value) || rootElement.TryGetProperty("protocols", out value) || rootElement.TryGetProperty("protocol", out value))
			{
				jsonElement = value;
			}
			if (jsonElement.ValueKind == JsonValueKind.Object)
			{
				foreach (JsonProperty item2 in jsonElement.EnumerateObject())
				{
					string text = item2.Name.Trim();
					string value2 = "";
					JsonElement value3;
					if (item2.Value.ValueKind == JsonValueKind.String)
					{
						value2 = item2.Value.GetString()?.Trim() ?? "";
					}
					else if (item2.Value.ValueKind == JsonValueKind.Number)
					{
						value2 = item2.Value.GetRawText().Trim();
					}
					else if (item2.Value.ValueKind == JsonValueKind.Object && (item2.Value.TryGetProperty("protocol", out value3) || item2.Value.TryGetProperty("proto", out value3)))
					{
						value2 = ((value3.ValueKind != JsonValueKind.String) ? value3.GetRawText().Trim() : (value3.GetString()?.Trim() ?? ""));
					}
					if (!string.IsNullOrEmpty(value2))
					{
						dictionary[text] = value2;
						if (DateTime.TryParseExact(text, new string[4] { "d.M.yyyy", "dd.MM.yyyy", "d.MM.yyyy", "dd.M.yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
						{
							dictionary2[result.Date] = value2;
						}
					}
				}
			}
		}
		catch
		{
		}
		List<KeyValuePair<DateTime, string>> item = dictionary2.OrderByDescending((KeyValuePair<DateTime, string> kvp) => kvp.Key).ToList();
		return (stringMap: dictionary, sortedDateMap: item);
	}

	private static string MapDepotType(uint depotId, bool isServer)
	{
		if (isServer)
		{
			return depotId switch
			{
				258551u => "Server", 
				258552u => "ServerLinux", 
				258554u => "ServerCommon", 
				_ => "Server", 
			};
		}
		return depotId switch
		{
			252495u => "Client", 
			252492u => "ClientMacOs", 
			252494u => "ClientCommon", 
			_ => "Client", 
		};
	}

	private static Dictionary<string, OxideInfo> ParseOxideJson(string oxideJson)
	{
		Dictionary<string, OxideInfo> dictionary = new Dictionary<string, OxideInfo>();
		if (string.IsNullOrWhiteSpace(oxideJson) || oxideJson == "{}")
		{
			return dictionary;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(oxideJson);
			foreach (JsonProperty item in jsonDocument.RootElement.EnumerateObject())
			{
				string key = item.Name.Trim();
				string text = "";
				string text2 = "";
				string text3 = "";
				string compUrlWin = "";
				string compFileWin = "";
				string compUrlLinux = "";
				string compFileLinux = "";
				if (item.Value.TryGetProperty("tag", out var value))
				{
					text = value.GetString()?.Trim() ?? "";
				}
				if (item.Value.TryGetProperty("download_windows", out var value2))
				{
					text2 = value2.GetString()?.Trim() ?? "";
				}
				if (item.Value.TryGetProperty("download_linux", out var value3))
				{
					text3 = value3.GetString()?.Trim() ?? "";
				}
				if (item.Value.TryGetProperty("compiler_windows_url", out var value4))
				{
					compUrlWin = value4.GetString()?.Trim() ?? "";
				}
				if (item.Value.TryGetProperty("compiler_windows_file", out var value5))
				{
					compFileWin = value5.GetString()?.Trim() ?? "";
				}
				if (item.Value.TryGetProperty("compiler_linux_url", out var value6))
				{
					compUrlLinux = value6.GetString()?.Trim() ?? "";
				}
				if (item.Value.TryGetProperty("compiler_linux_file", out var value7))
				{
					compFileLinux = value7.GetString()?.Trim() ?? "";
				}
				if (string.IsNullOrEmpty(text2) && !string.IsNullOrEmpty(text))
				{
					text2 = "https://github.com/OxideMod/Oxide.Rust/releases/download/" + text + "/Oxide.Rust.zip";
				}
				if (string.IsNullOrEmpty(text3) && !string.IsNullOrEmpty(text))
				{
					text3 = "https://github.com/OxideMod/Oxide.Rust/releases/download/" + text + "/Oxide.Rust-linux.zip";
				}
				dictionary[key] = new OxideInfo
				{
					Tag = text,
					DownloadUrlWin = text2,
					DownloadUrlLinux = text3,
					CompilerUrlWin = compUrlWin,
					CompilerFileWin = compFileWin,
					CompilerUrlLinux = compUrlLinux,
					CompilerFileLinux = compFileLinux
				};
			}
		}
		catch
		{
		}
		return dictionary;
	}

	private static string ExtractMonthYear(string timestamp)
	{
		Match match = Regex.Match(timestamp, "\\d+\\s+(\\w+\\s+\\d{4})");
		if (match.Success)
		{
			return match.Groups[1].Value;
		}
		return timestamp;
	}

	private static DateTime ParseTimestamp(string timestamp)
	{
		Match match = Regex.Match(timestamp, "(\\d+)\\s+([A-Za-z]+)\\s+(\\d{4})\\s*[–\\-]\\s*(\\d{2}):(\\d{2}):(\\d{2})");
		if (match.Success)
		{
			int value = int.Parse(match.Groups[1].Value);
			string value2 = match.Groups[2].Value;
			int value3 = int.Parse(match.Groups[3].Value);
			int value4 = int.Parse(match.Groups[4].Value);
			int value5 = int.Parse(match.Groups[5].Value);
			int value6 = int.Parse(match.Groups[6].Value);
			if (DateTime.TryParseExact($"{value} {value2} {value3} {value4}:{value5}:{value6}", "d MMMM yyyy H:m:s", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
			{
				return result;
			}
		}
		if (DateTime.TryParse(timestamp.Replace("UTC", "").Replace("–", "-").Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var result2))
		{
			return result2;
		}
		return DateTime.MinValue;
	}
}
