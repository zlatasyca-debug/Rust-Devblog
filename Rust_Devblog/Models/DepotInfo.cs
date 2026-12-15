namespace Rust_Devblog;

public class DepotInfo
{
	public uint AppId { get; set; }

	public uint DepotId { get; set; }

	public string ManifestId { get; set; } = "";

	public string DecryptionKey { get; set; } = "";

	public string Timestamp { get; set; } = "";

	public string Type { get; set; } = "";

	public string Protocol { get; set; } = "";
}
