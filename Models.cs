using System.Text.Json.Serialization;

namespace VanaportalPatcher;

public sealed class DownloadManifest
{
    [JsonPropertyName("downloads")] public List<DownloadItem>? Downloads { get; set; }
    [JsonPropertyName("items")] public List<DownloadItem>? Items { get; set; }
}

public sealed class DownloadItem
{
    [JsonPropertyName("available")] public bool Available { get; set; }
    [JsonPropertyName("checksum")] public string Checksum { get; set; } = "";
    [JsonPropertyName("checksumAlgorithm")] public string ChecksumAlgorithm { get; set; } = "";
    [JsonPropertyName("downloadPath")] public string DownloadPath { get; set; } = "";
    [JsonPropertyName("filename")] public string Filename { get; set; } = "";
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("kind")] public string Kind { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("sizeBytes")] public long SizeBytes { get; set; }
}

public enum GameRegion { Japan = 1, UnitedStates = 2, Europe = 3 }
