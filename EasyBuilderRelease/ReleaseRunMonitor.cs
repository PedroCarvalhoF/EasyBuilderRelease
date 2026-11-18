using System.Text;
using System.Text.Json;

namespace EasyBuilderRelease;

internal sealed class ReleaseRunMonitor
{
    public const string FileName = "status-release.json";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _releaseRoot;
    private readonly string _logsDirectory;
    private readonly IReadOnlyList<ReleaseItem> _items;
    private readonly ReleaseRunOptions _options;
    private readonly string _mode;
    private readonly DateTimeOffset _startedAt = DateTimeOffset.Now;
    private DateTimeOffset? _finishedAt;
    private string _status = "Executando";

    public ReleaseRunMonitor(string releaseRoot, string logsDirectory, IReadOnlyList<ReleaseItem> items, ReleaseRunOptions options, bool parallel)
    {
        _releaseRoot = releaseRoot;
        _logsDirectory = logsDirectory;
        _items = items;
        _options = options;
        _mode = parallel ? "Paralelo" : "Em fila";
    }

    public DateTimeOffset StartedAt => _startedAt;

    public void SetStatus(string status) => _status = status;

    public void Finish(string status)
    {
        _status = status;
        _finishedAt = DateTimeOffset.Now;
    }

    public void Save()
    {
        var snapshot = new ReleaseRunSnapshot
        {
            Status = _status,
            Mode = _mode,
            OwnerProcessId = Environment.ProcessId,
            StartedAt = _startedAt,
            UpdatedAt = DateTimeOffset.Now,
            FinishedAt = _finishedAt,
            LogsDirectory = _logsDirectory,
            Items = _items.Select(item => new ReleaseItemSnapshot
            {
                Kind = item.Kind.DisplayName(),
                ProjectFile = item.ProjectFile,
                OutputDirectory = item.OutputDirectory,
                Status = item.Status,
                StartedAt = item.StartedAt,
                FinishedAt = item.FinishedAt,
                LastOutputAt = item.LastOutputAt,
                LastHeartbeatAt = item.LastHeartbeatAt,
                ProcessId = item.ProcessId,
                ExitCode = item.ExitCode,
                TimeoutMinutes = _options.TimeoutFor(item.Kind).TotalMinutes,
                NoOutputWarning = item.NoOutputWarning,
                Message = item.Message
            }).ToList()
        };
        var json = JsonSerializer.Serialize(snapshot, JsonOptions);
        WriteAtomically(Path.Combine(_logsDirectory, FileName), json);
        WriteAtomically(Path.Combine(_releaseRoot, FileName), json);
    }

    public static ReleaseRunSnapshot? LoadLatest(string releaseRoot)
    {
        var path = Path.Combine(releaseRoot, FileName);
        return File.Exists(path) ? JsonSerializer.Deserialize<ReleaseRunSnapshot>(File.ReadAllText(path), JsonOptions) : null;
    }

    private static void WriteAtomically(string path, string json)
    {
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, json, new UTF8Encoding(false));
        File.Move(temporary, path, overwrite: true);
    }
}

internal sealed class ReleaseRunSnapshot
{
    public string Status { get; set; } = "";
    public string Mode { get; set; } = "";
    public int OwnerProcessId { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public string LogsDirectory { get; set; } = "";
    public List<ReleaseItemSnapshot> Items { get; set; } = [];
}

internal sealed class ReleaseItemSnapshot
{
    public string Kind { get; set; } = "";
    public string ProjectFile { get; set; } = "";
    public string OutputDirectory { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public DateTimeOffset? LastOutputAt { get; set; }
    public DateTimeOffset? LastHeartbeatAt { get; set; }
    public int? ProcessId { get; set; }
    public int? ExitCode { get; set; }
    public double TimeoutMinutes { get; set; }
    public bool NoOutputWarning { get; set; }
    public string? Message { get; set; }
}
