using System.Text;

namespace EasyBuilderRelease;

public partial class Form1
{
    private const int MaxVisibleLogCharacters = 120_000;
    private const string EasyProDirectory = @"C:\Users\PEDRO\Desktop\EasyPRO";
    private const string EasyManagerAppProject = @"EasyManagerApp\EasyManagerApp\EasyManagerApp.csproj";
    private static readonly (ReleaseKind Kind, string Path)[] DefaultReleaseQueue =
    [
        (ReleaseKind.Api, @"EasyLoginBase\EasyLoginBase\EasyLoginBase.csproj"),
        (ReleaseKind.BlazorWeb, @"EasyLoginBase\EasyLoginBase.WebAppBlazor2\EasyLoginBase.WebAppBlazor2.csproj"),
        (ReleaseKind.BeeonManagerBlazor, @"EasyLoginBase\EasyManager.BeeonManagerBlazor\EasyManager.BeeonManagerBlazor.csproj"),
        (ReleaseKind.PrintServer, @"EasyManagerServidorImpressoras\EasyManagerServidorImpressoras.slnx"),
        (ReleaseKind.BeeonManagerBlazorRelease, @"EasyLoginBase\EasyManager.BeeonManagerBlazor.Release\EasyManager.BeeonManagerBlazor.Release.csproj"),
        (ReleaseKind.EasyIAGestor, @"EasyIAGestor\EasyIAGestor.slnx"),
        (ReleaseKind.BeeonManagerBlazorMonitoramento, @"EasyLoginBase\EasyManager.BeeonManagerBlazor.Monitoramento\EasyManager.BeeonManagerBlazor.Monitoramento.csproj"),
        (ReleaseKind.AsaasApi, @"EasyLoginBase\EasyManager.Integrations.Asaas.Api\EasyManager.Integrations.Asaas.Api.csproj"),
        (ReleaseKind.InfinitePayApi, @"EasyLoginBase\EasyManager.Integrations.InfinitePay.Api\EasyManager.Integrations.InfinitePay.Api.csproj"),
        (ReleaseKind.MercadoPagoApi, @"EasyLoginBase\EasyManager.Integrations.MercadoPago.Api\EasyManager.Integrations.MercadoPago.Api.csproj"),
        (ReleaseKind.MauiAndroid, EasyManagerAppProject),
        (ReleaseKind.MauiWindows, EasyManagerAppProject)
    ];

    private readonly ReleaseRunner _releaseRunner = new();
    private readonly List<ReleaseItem> _releaseItems = [];
    private readonly LastReleaseStore _lastReleaseStore = new(GetLocalDataDirectory());
    private readonly object _pendingLogsLock = new();
    private readonly Queue<string> _pendingLogs = new();
    private int _pendingLogLength;
    private bool _isRunning;
    private string? _lastReleaseRoot;

    public Form1()
    {
        InitializeComponent();
        ConfigureGitTab(gitTab);
        mainTabs.SelectedIndexChanged += async (_, _) =>
        {
            if (mainTabs.SelectedTab == gitTab && _gitRoot is null)
            {
                await RefreshGitHistoryAsync();
            }
        };

        var logTimer = new System.Windows.Forms.Timer(components) { Interval = 100 };
        logTimer.Tick += (_, _) => FlushPendingLogs();
        logTimer.Start();
        var monitorTimer = new System.Windows.Forms.Timer(components) { Interval = 1000 };
        monitorTimer.Tick += (_, _) => RefreshMonitoring();
        monitorTimer.Start();
    }

    private void Form1_Load(object? sender, EventArgs e)
    {
        LastReleaseSettings settings;
        try
        {
            settings = _lastReleaseStore.Load();
        }
        catch (Exception ex)
        {
            settings = new LastReleaseSettings();
            AppendSummary($"Falha ao carregar as preferências: {ex.Message}");
        }

        _lastReleaseRoot = settings.LastReleaseRoot;
        releaseTimeout.Value = Math.Clamp(settings.OtherTimeoutMinutes, 1, 1440);
        LoadReleaseList(settings.RemovedReleaseKinds);
        LoadPreviousMonitoringState();
        FlushPendingLogs();
    }

    private void LoadReleaseList(IReadOnlyCollection<string>? removedKinds)
    {
        _releaseItems.Clear();
        foreach (var (kind, path) in DefaultReleaseQueue)
        {
            if (removedKinds?.Contains(kind.ToString(), StringComparer.OrdinalIgnoreCase) != true)
            {
                _releaseItems.Add(new ReleaseItem(kind, Path.Combine(EasyProDirectory, path)));
            }
        }

        RefreshReleaseList();
    }

    private void RestoreReleaseList()
    {
        if (_isRunning)
        {
            return;
        }

        LoadReleaseList(null);
        SaveReleaseSettings();
        AppendSummary("Lista de releases restaurada.");
    }

    private void ReleaseList_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Delete)
        {
            RemoveSelectedItem();
            e.SuppressKeyPress = true;
        }
    }

    private void RemoveSelectedItem()
    {
        if (_isRunning || releaseList.SelectedItems.Count == 0)
        {
            return;
        }

        var row = releaseList.SelectedItems[0];
        var item = (ReleaseItem)row.Tag!;
        _releaseItems.Remove(item);
        releaseList.Items.Remove(row);
        UpdateReleaseButtons();
        SaveReleaseSettings();
        AppendSummary($"{item.DisplayName} removido da lista.");
    }

    private void SaveReleaseSettings()
    {
        var settings = new LastReleaseSettings
        {
            SavedAt = DateTime.Now,
            LastReleaseRoot = _lastReleaseRoot,
            OtherTimeoutMinutes = (int)releaseTimeout.Value,
            RemovedReleaseKinds = DefaultReleaseQueue
                .Where(entry => _releaseItems.All(item => item.Kind != entry.Kind))
                .Select(entry => entry.Kind.ToString())
                .ToList()
        };

        try
        {
            _lastReleaseStore.Save(settings);
        }
        catch (Exception ex)
        {
            AppendSummary($"Falha ao salvar as preferências: {ex.Message}");
        }
    }

    private void RefreshReleaseList()
    {
        releaseList.BeginUpdate();
        try
        {
            releaseList.Items.Clear();
            foreach (var item in _releaseItems)
            {
                var row = new ListViewItem([item.DisplayName, item.Status])
                {
                    Tag = item,
                    ToolTipText = $"{item.ProjectFile}\nSaída: {item.OutputDirectory}"
                };
                releaseList.Items.Add(row);
            }
        }
        finally
        {
            releaseList.EndUpdate();
        }

        UpdateReleaseButtons();
    }

    private void UpdateReleaseButtons()
    {
        removeReleaseButton.Enabled = !_isRunning && releaseList.SelectedItems.Count > 0;
        restoreReleasesButton.Enabled = !_isRunning && _releaseItems.Count < DefaultReleaseQueue.Length;
        runReleaseButton.Enabled = !_isRunning && !_isGitRunning && _releaseItems.Count > 0;
        releaseTimeout.Enabled = !_isRunning;
    }

    private void UpdateItemStatus(ReleaseItem item, string status)
    {
        item.Status = status;
        foreach (ListViewItem row in releaseList.Items)
        {
            if (ReferenceEquals(row.Tag, item))
            {
                row.SubItems[1].Text = status;
                break;
            }
        }
    }

    private async Task ExecuteReleaseAsync()
    {
        if (_isRunning || _isGitRunning || _releaseItems.Count == 0)
        {
            return;
        }

        _runOptions = new ReleaseRunOptions { OtherTimeout = TimeSpan.FromMinutes((double)releaseTimeout.Value) };
        using var cancellation = new CancellationTokenSource();
        _releaseCancellation = cancellation;
        _runMonitor = null;
        _runState = "Executando";
        _monitorSaveError = null;
        _isRunning = true;
        UpdateReleaseButtons();
        SetGitControlsEnabled(false);
        cancelReleaseButton.Enabled = true;
        lock (_pendingLogsLock)
        {
            _pendingLogs.Clear();
            _pendingLogLength = 0;
        }
        releaseLog.Clear();

        try
        {
            var releaseRoot = CreateReleaseRoot();
            var logsDirectory = ReleaseLayout.CreateRunLogsDirectory(releaseRoot);
            AppendSummary($"Publicando {_releaseItems.Count} release(s) em sequência em {releaseRoot}");

            foreach (var item in _releaseItems)
            {
                item.OutputDirectory = Path.Combine(releaseRoot, ReleaseLayout.GetRelativeOutputDirectory(item.Kind, item.ProjectFile));
                item.PrepareForRun();
            }

            RefreshReleaseList();
            _runMonitor = new ReleaseRunMonitor(releaseRoot, logsDirectory, _releaseItems, _runOptions);
            _lastReleaseRoot = releaseRoot;
            SaveReleaseSettings();
            SaveMonitoringState();
            UpdateMonitoringView();

            var results = await RunReleaseItemsInQueueAsync(logsDirectory);

            WriteManifest(releaseRoot, logsDirectory, results);
            _runState = results.Any(result => result.ProcessCleanupFailed) ? "Falhou"
                : cancellation.IsCancellationRequested ? "Cancelado"
                : results.All(result => result.Succeeded) ? "Concluido" : "Concluido com falhas";
            AppendSummary($"Manifesto: {Path.Combine(releaseRoot, "manifesto-release.txt")}");
            AppendSummary(_runState switch
            {
                "Concluido" => "Release finalizada com sucesso.",
                "Cancelado" => "Release cancelada. Consulte os resultados de cada projeto.",
                _ => "Release finalizada com falhas. Consulte os logs."
            });

            OpenReleaseFolder(releaseRoot);
        }
        catch (Exception ex)
        {
            _runState = "Falhou";
            releaseHealth.Text = $"Falha na execução: {ex.Message}";
            foreach (var item in _releaseItems.Where(item => item.FinishedAt is null))
            {
                UpdateItemStatus(item, "Interrompido");
                item.FinishedAt = DateTimeOffset.Now;
                item.Message = ex.Message;
            }
            AppendSummary($"Falha ao concluir a release: {ex.Message}");
        }
        finally
        {
            _runMonitor?.Finish(_runState);
            SaveMonitoringState();
            UpdateMonitoringView();
            FlushPendingLogs();
            _isRunning = false;
            _releaseCancellation = null;
            cancelReleaseButton.Enabled = false;
            UpdateReleaseButtons();
            SetGitControlsEnabled(true);
        }
    }

    private async Task<IReadOnlyCollection<ReleaseRunResult>> RunReleaseItemsInQueueAsync(string logsDirectory)
    {
        var results = new List<ReleaseRunResult>(_releaseItems.Count);
        var apiFailed = false;
        foreach (var item in _releaseItems)
        {
            if (_releaseCancellation?.IsCancellationRequested == true)
            {
                results.Add(CreateSkippedReleaseResult(item, logsDirectory, "Cancelado antes de iniciar.", cancelled: true));
                continue;
            }

            if (apiFailed && item.Kind is ReleaseKind.BlazorWeb or ReleaseKind.BeeonManagerBlazor
                or ReleaseKind.BeeonManagerBlazorRelease or ReleaseKind.BeeonManagerBlazorMonitoramento)
            {
                results.Add(CreateSkippedReleaseResult(item, logsDirectory, "A publicação da API falhou."));
                continue;
            }

            UpdateItemStatus(item, "Executando");
            var result = await _releaseRunner.RunAsync(
                item,
                logsDirectory,
                AppendLog,
                AppendSummary,
                _releaseCancellation?.Token ?? CancellationToken.None,
                _runOptions);
            UpdateItemStatus(item, item.Status);
            results.Add(result);

            if (item.Kind == ReleaseKind.Api)
            {
                apiFailed = !result.Succeeded;
            }

            if (result.ProcessCleanupFailed)
            {
                _releaseCancellation?.Cancel();
                AppendSummary("Fila interrompida. Confira o PID do processo que permaneceu ativo.");
            }
        }

        return results;
    }

    private ReleaseRunResult CreateSkippedReleaseResult(ReleaseItem item, string logsDirectory, string reason, bool cancelled = false)
    {
        var logFile = Path.Combine(logsDirectory, item.Kind.LogFileName());
        UpdateItemStatus(item, cancelled ? "Cancelado" : "Bloqueado");
        var line = $"[{DateTime.Now:HH:mm:ss}] {item.DisplayName}: {item.Status}. {reason}";
        AppendLog(line);

        try
        {
            Directory.CreateDirectory(logsDirectory);
            File.WriteAllText(logFile, line + Environment.NewLine, new UTF8Encoding(false));
        }
        catch (Exception ex)
        {
            reason += $" Falha ao gravar o log: {ex.Message}";
            AppendSummary(reason);
        }

        item.ExitCode = cancelled ? -3 : -1;
        item.FinishedAt = DateTimeOffset.Now;
        item.Message = reason;
        return new ReleaseRunResult
        {
            Item = item,
            LogFile = logFile,
            CommandText = "",
            ExitCode = item.ExitCode.Value,
            Cancelled = cancelled,
            ErrorMessage = reason,
            Succeeded = false
        };
    }

    private void AppendSummary(string line) => AppendLog($"[{DateTime.Now:HH:mm:ss}] {line}");

    private void AppendLog(string line)
    {
        var newlineLength = Environment.NewLine.Length;
        var lineLength = Math.Min(line.Length, MaxVisibleLogCharacters - newlineLength);
        var entry = line.AsSpan(line.Length - lineLength);
        lock (_pendingLogsLock)
        {
            while (_pendingLogLength + lineLength + newlineLength > MaxVisibleLogCharacters)
            {
                _pendingLogLength -= _pendingLogs.Dequeue().Length + newlineLength;
            }

            _pendingLogs.Enqueue(lineLength == line.Length ? line : entry.ToString());
            _pendingLogLength += lineLength + newlineLength;
        }
    }

    private void FlushPendingLogs()
    {
        string text;
        lock (_pendingLogsLock)
        {
            if (_pendingLogs.Count == 0)
            {
                return;
            }

            text = string.Join(Environment.NewLine, _pendingLogs) + Environment.NewLine;
            _pendingLogs.Clear();
            _pendingLogLength = 0;
        }

        var excess = releaseLog.TextLength + text.Length - MaxVisibleLogCharacters;
        if (excess > 0)
        {
            releaseLog.Select(0, excess);
            releaseLog.SelectedText = "";
        }
        releaseLog.AppendText(text);
        releaseLog.ScrollToCaret();
    }
}
