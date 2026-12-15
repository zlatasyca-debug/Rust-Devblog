using System.Collections.Generic;
using System.Linq;

namespace Rust_Devblog;

public class BuildGroup
{
	public string DateLabel { get; set; } = "";

	public string DevblogTitle { get; set; } = "";

	public string DevblogDate { get; set; } = "";

	public string Protocol { get; set; } = "";

	public List<DepotInfo> Depots { get; set; } = new List<DepotInfo>();

	public OxideInfo? Oxide { get; set; }

	public bool HasDevblogTitle => !string.IsNullOrWhiteSpace(DevblogTitle);

	public string HeadingText
	{
		get
		{
			if (!HasDevblogTitle)
			{
				return DateLabel;
			}
			return DevblogTitle;
		}
	}

	public string DisplayDateText
	{
		get
		{
			if (HasDevblogTitle && !string.IsNullOrEmpty(DevblogDate))
			{
				return $"{DevblogDate} ({DateLabel})";
			}
			return DateLabel;
		}
	}

	public bool HasProtocol => !string.IsNullOrEmpty(Protocol);

	public string ProtocolText
	{
		get
		{
			if (!HasProtocol)
			{
				return "";
			}
			return LocalizationManager.Get("ProtocolLabel", Protocol);
		}
	}

	public bool HasOxide
	{
		get
		{
			if (Oxide != null)
			{
				if (string.IsNullOrEmpty(Oxide.DownloadUrlWin))
				{
					return !string.IsNullOrEmpty(Oxide.DownloadUrlLinux);
				}
				return true;
			}
			return false;
		}
	}

	public string OxideTagText
	{
		get
		{
			if (!HasOxide)
			{
				return "";
			}
			if (!(Oxide.Tag == "latest"))
			{
				return "Oxide v" + Oxide.Tag;
			}
			return "Oxide Mod";
		}
	}

	public string OxideToolTip => LocalizationManager.Get("BtnOxideToolTip");

	public string DepotsSummary
	{
		get
		{
			if (Depots.Count <= 0)
			{
				return LocalizationManager.Get("NoDepots");
			}
			return LocalizationManager.Get("DepotsSummary", Depots.Count, string.Join(", ", Depots.Select((DepotInfo d) => FormatDepotType(d.Type)).Distinct()));
		}
	}

	private static string FormatDepotType(string type)
	{
		return type switch
		{
			"Server" => LocalizationManager.Get("DepotWinServer"), 
			"ServerLinux" => LocalizationManager.Get("DepotLinuxServer"), 
			"ServerCommon" => LocalizationManager.Get("DepotCommon"), 
			"Client" => LocalizationManager.Get("DepotWinClient"), 
			"ClientMacOs" => LocalizationManager.Get("DepotMacClient"), 
			"ClientCommon" => LocalizationManager.Get("DepotCommon"), 
			_ => type, 
		};
	}
}
