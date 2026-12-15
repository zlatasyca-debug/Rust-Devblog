using System.Collections.Generic;

namespace Rust_Devblog;

public class DownloadPlatformTask
{
	public string PlatformName { get; set; } = "";

	public string PlatformKey { get; set; } = "";

	public string LocalizedPlatformName => string.IsNullOrEmpty(PlatformKey) ? PlatformName : LocalizationManager.Get(PlatformKey);

	public string TargetDirectory { get; set; } = "";

	public List<DepotInfo> Depots { get; set; } = new List<DepotInfo>();

	public bool DownloadOxideWin { get; set; }

	public bool DownloadOxideLinux { get; set; }
}
