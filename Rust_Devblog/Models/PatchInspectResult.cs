namespace Rust_Devblog;

public class PatchInspectResult
{
	public string FilePath { get; set; } = "";

	public string DetectedAppId { get; set; } = LocalizationManager.Get("PatcherStatusUnknown");

	public bool IsAlreadyPatched { get; set; }

	public bool CanPatch { get; set; }

	public string StatusMessage { get; set; } = "";
}
