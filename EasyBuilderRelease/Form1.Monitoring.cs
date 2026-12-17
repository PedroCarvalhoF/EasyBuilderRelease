namespace EasyBuilderRelease;

public partial class Form1
{
    private CancellationTokenSource? _releaseCancellation;
    private ReleaseRunOptions _runOptions = new();
    private ReleaseRunMonitor? _runMonitor;
    private DateTimeOffset _lastMonitorSave;
    private string _runState = "Executando";
    private string? _monitorSaveError;

    private void CancelRelease(object? sender, EventArgs e)
    {
        cancelReleaseButton.Enabled = false;
        _runState = "Cancelando";
        AppendSummary("Cancelamento solicitado. Encerrando o processo ativo...");
        _releaseCancellation?.Cancel();
        SaveMonitoringState();
        UpdateMonitoringView();
    }

    private void RefreshMonitoring()
    {
        if (!_isRunning || _runMonitor is null)
        {
            return;
        }

        if (DateTimeOffset.Now - _lastMonitorSave >= TimeSpan.FromSeconds(5))
        {
            SaveMonitoringState();
        }
        UpdateMonitoringView();
    }

    private void UpdateMonitoringView()
    {
        if (_runMonitor is null)
        {
            return;
        }

        var now = DateTimeOffset.Now;
        var active = _releaseItems.FirstOrDefault(item => item.StartedAt is not null && item.FinishedAt is null);
        var finished = _releaseItems.Count(item => item.FinishedAt is not null);
        releaseHealth.Text = $"{_runState} • {finished}/{_releaseItems.Count} finalizados • {(now - _runMonitor.StartedAt):hh\\:mm\\:ss}"
            + (active is null ? "" : $"\n{active.DisplayName} • PID {active.ProcessId}\nÚltima saída: {active.LastOutputAt?.ToString("HH:mm:ss") ?? "aguardando"}")
            + (_monitorSaveError is not null ? $"\nFalha no acompanhamento: {_monitorSaveError}"
                : active?.NoOutputWarning == true ? "\nAguardando novas mensagens do build." : "");
        releaseHealth.ForeColor = _monitorSaveError is not null || _runState is "Falhou" or "Concluido com falhas" ? Color.DarkRed
            : active?.NoOutputWarning == true ? Color.DarkOrange : _runState == "Concluido" ? Color.DarkGreen : SystemColors.ControlText;
    }

    private void SaveMonitoringState()
    {
        if (_runMonitor is null)
        {
            return;
        }
        try
        {
            _runMonitor.SetStatus(_runState);
            _runMonitor.Save();
            _monitorSaveError = null;
        }
        catch (Exception exception)
        {
            if (_monitorSaveError is null)
            {
                AppendSummary($"Falha ao salvar o acompanhamento: {exception.Message}");
            }
            _monitorSaveError = exception.Message;
        }
        _lastMonitorSave = DateTimeOffset.Now;
    }

    private void LoadPreviousMonitoringState()
    {
        try
        {
            var root = _lastReleaseRoot ?? Path.Combine(GetLocalDataDirectory(), ReleaseLayout.RootFolderName);
            var previous = ReleaseRunMonitor.LoadLatest(root);
            if (previous is null)
            {
                return;
            }

            releaseHealth.Text = $"Última release: {previous.Status}\nAtualizada em {previous.UpdatedAt:dd/MM/yyyy HH:mm:ss}.";
            if (previous.FinishedAt is null)
            {
                releaseHealth.Text += "\nConfira a execução anterior. O encerramento não foi registrado.";
                releaseHealth.ForeColor = Color.DarkOrange;
                AppendSummary($"Execução anterior sem encerramento registrado. Logs: {previous.LogsDirectory}");
            }
        }
        catch (Exception exception)
        {
            AppendSummary($"Falha ao ler o acompanhamento anterior: {exception.Message}");
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (_isRunning && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            AppendSummary("Há uma release em andamento. Clique em Cancelar e aguarde o encerramento.");
        }
    }
}
