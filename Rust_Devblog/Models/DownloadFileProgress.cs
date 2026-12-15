namespace Rust_Devblog;

public class DownloadFileProgress
{
	public string RelativePath { get; set; } = "";
	public int FileIndex { get; set; }
	public int TotalFiles { get; set; }
	public long FileBytesDownloaded { get; set; }
	public long FileTotalBytes { get; set; }
	public double FilePercent { get; set; }

	public long DepotBytesDownloaded { get; set; }
	public long DepotTotalBytes { get; set; }
	public double DepotPercent { get; set; }

	public double BytesPerSecond { get; set; }
}

