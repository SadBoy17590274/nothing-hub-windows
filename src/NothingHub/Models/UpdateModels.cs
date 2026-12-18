using System;

namespace NothingHub.Models;

public sealed record UpdateAsset(string Name, Uri DownloadUri, long Size);

public sealed record UpdateRelease(
    Version Version,
    string TagName,
    string Title,
    string InstallerName,
    Uri InstallerUri,
    long InstallerSize,
    Uri? ChecksumsUri,
    Uri ReleasePage)
{
    public string DisplayVersion => $"{Version.Major}.{Version.Minor}.{Math.Max(0, Version.Build)}";
}

public enum UpdateCheckResultKind
{
    UpdateAvailable,
    UpToDate,
    Disabled,
    Failed
}

public sealed record UpdateCheckResult(UpdateCheckResultKind Kind, UpdateRelease? Release, string? Error, Version? LatestVersion = null);

public sealed record UpdateDownloadProgress(long BytesReceived, long? TotalBytes);

public sealed record PreparedUpdate(string DisplayVersion, string InstallerPath, string Sha256);
