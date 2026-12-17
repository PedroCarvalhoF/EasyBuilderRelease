namespace EasyBuilderRelease;

internal sealed class ReleaseItem
{
    public ReleaseItem(ReleaseKind kind, string projectFile)
    {
        Kind = kind;
        ProjectFile = projectFile;
        OutputDirectory = ReleaseLayout.GetRelativeOutputDirectory(kind, projectFile);
        Status = "Pronto";
    }

    public ReleaseKind Kind { get; }

    public string ProjectFile { get; set; }
    public string Name => Path.GetFileNameWithoutExtension(ProjectFile);
    public string DisplayName => Kind switch
    {
        ReleaseKind.MauiAndroid => $"{Name} (Android)",
        ReleaseKind.MauiWindows => $"{Name} (Windows)",
        _ => Name
    };

    public string OutputDirectory { get; set; }

    public string Status { get; set; }

    public int? ExitCode { get; set; }

    public DateTimeOffset? StartedAt { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    public DateTimeOffset? LastOutputAt { get; set; }

    public DateTimeOffset? LastHeartbeatAt { get; set; }

    public int? ProcessId { get; set; }

    public bool NoOutputWarning { get; set; }

    public string? Message { get; set; }

    public void PrepareForRun()
    {
        Status = "Aguardando";
        ExitCode = null;
        StartedAt = FinishedAt = LastOutputAt = LastHeartbeatAt = null;
        ProcessId = null;
        NoOutputWarning = false;
        Message = null;
    }
}

internal sealed class ReleaseRunResult
{
    public required ReleaseItem Item { get; init; }

    public required string LogFile { get; init; }

    public required string CommandText { get; init; }

    public required int ExitCode { get; init; }

    public required bool Succeeded { get; init; }

    public TimeSpan Duration { get; init; }

    public bool TimedOut { get; init; }

    public bool Cancelled { get; init; }

    public string? ErrorMessage { get; init; }

    public bool ProcessCleanupFailed { get; init; }
}

internal sealed class ReleaseValidationResult
{
    private ReleaseValidationResult(bool isValid, string message)
    {
        IsValid = isValid;
        Message = message;
    }

    public bool IsValid { get; }

    public string Message { get; }

    public static ReleaseValidationResult Success() => new(true, "");

    public static ReleaseValidationResult Fail(string message) => new(false, message);
}
