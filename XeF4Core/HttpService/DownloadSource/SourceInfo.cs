using System;
using System.Text.Json;

namespace XeF4Core.HttpService.DownloadSource;

public readonly struct SourceInfo
{
    public bool IsRangeSupported { get; init; }
    public long? Length { get; init; }
    public string? ETag { get; init; }
    public DateTimeOffset? LastModified { get; init; }
    public override string ToString()
    {
        return JsonSerializer.Serialize(this);
    }
}