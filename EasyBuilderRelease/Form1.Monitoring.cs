namespace EasyBuilderRelease;

public partial class Form1
{
    private Label? _releaseHealthLabel;
    private Label? _mauiTimeoutLabel;
    private Label? _otherTimeoutLabel;
    private NumericUpDown? _mauiTimeoutInput;
    private NumericUpDown? _otherTimeoutInput;
    private Button? _cancelReleaseButton;
    private readonly System.Windows.Forms.Timer _releaseMonitorTimer;
    private CancellationTokenSource? _releaseCancellation;
    private ReleaseRunOptions _runOptions = new();
    private ReleaseRunMonitor? _runMonitor;
    private DateTimeOffset _lastMonitorSave;
    private string _runState = "Executando";
    private string? _monitorSaveError;

    private void ConfigureMonitoringControls(TabPage page)
    {
        _mauiTimeoutLabel = new Label { Text = "Limite MAUI (min)", AutoSize = true };
        _otherTimeoutLabel = new Label { Text = "Demais (min)", AutoSize = true };
        _mauiTimeoutInput = new NumericUpDown { Minimum = 1, Maximum = 1440, Value = 180, Name = "mauiTimeoutMinutes" };
        _otherTimeoutInput = new NumericUpDown { Minimum = 1, Maximum = 1440, Value = 60, Name = "otherTimeoutMinutes" };
        _cancelReleaseButton = new Button { Text = "Cancelar release", Enabled = false, Name = "cancelReleaseButton" };
        _cancelReleaseButton.Click += (_, _) =>
        {
            _cancelReleaseButton.Enabled = false;
            _runState = "Cancelando";
            AppendSummary("Cancelamento solicitado. Encerrando os processos desta release...");
            _releaseCancellation?.Cancel();
            SaveMonitoringState();
        };
        _releaseHealthLabel = new Label
        {
            Text = "Pronto para iniciar. O acompanhamento aparecera aqui.",
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(6),
            Name = "releaseHealthLabel"
        };
        page.Controls.AddRange([_mauiTimeoutLabel, _mauiTimeoutInput, _otherTimeoutLabel, _otherTimeoutInput, _cancelReleaseButton, _releaseHealthLabel]);
    }

    private void LayoutMonitoringControls(int left, int controlsTop, int healthTop, int width)
    {
        _mauiTimeoutLabel?.SetBounds(left, controlsTop + 4, 124, 20);
        _mauiTimeoutInput?.SetBounds(left + 126, controlsTop, 70, 25);
        _otherTimeoutLabel?.SetBounds(left + 211, controlsTop + 4, 98, 20);
        _otherTimeoutInput?.SetBounds(left + 311, controlsTop, 70, 25);
        _cancelReleaseButton?.SetBounds(left + width - 170, controlsTop, 170, 25);
        _releaseHealthLabel?.SetBounds(left, healthTop, width, 76);
    }

    private void RefreshMonitoring()
    {
        if (!_isRunning || _runMonitor is null)
        {
            return;
        }
        UpdateMonitoringView();
        if (DateTimeOffset.Now - _lastMonitorSave >= TimeSpan.FromSeconds(5))
        {
            SaveMonitoringState();
        }
    }

    private void UpdateMonitoringView()
    {
        if (_runMonitor is null || _releaseHealthLabel is null)
        {
            return;
        }
        var active = _releaseItems.Where(item => item.StartedAt is not null && item.FinishedAt is null).ToList();
        var finished = _releaseItems.Count(item => item.FinishedAt is not null);
        var warnings = active.Where(item => item.NoOutputWarning).Select(item => item.Kind.DisplayName()).ToList();
        var now = DateTimeOffset.Now;
        var duration = now - _runMonitor.StartedAt;
        _releaseHealthLabel.Text = $"{_runState}: {finished}/{_releaseItems.Count} finalizados | decorrido {duration:hh\\:mm\\:ss}"
            + $"\nAtivos: {(active.Count == 0 ? "nenhum" : string.Join(", ", active.Select(item => item.Kind.DisplayName())))} | verificacao {now:HH:mm:ss}"
            + (_monitorSaveError is not null ? "\nFalha ao salvar acompanhamento: " + _monitorSaveError
                : warnings.Count > 0 ? "\nSem mensagens recentes: " + string.Join(", ", warnings) + ". Processo ainda em acompanhamento."
                : "\nEstado salvo em COMERCIO_FACIL_RELEASE/status-release.json");
        _releaseHealthLabel.ForeColor = _monitorSaveError is not null || _runState == "Falhou" || _runState == "Concluido com falhas" ? Color.DarkRed
            : warnings.Count > 0 ? Color.DarkOrange : _runState == "Concluido" ? Color.DarkGreen : Color.DarkBlue;

        foreach (ListViewItem row in listView1.Items)
        {
            if (row.Tag is ReleaseItem item && item.StartedAt is { } startedAt && item.FinishedAt is null)
            {
                row.SubItems[3].Text = $"{item.Status} | {now - startedAt:hh\\:mm\\:ss} | ultima saida {item.LastOutputAt?.ToString("HH:mm:ss") ?? "nenhuma"} | PID {item.ProcessId}";
            }
        }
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
                AppendSummary($"Aviso: nao foi possivel salvar o acompanhamento: {exception.Message}");
            }
            _monitorSaveError = exception.Message;
        }
        _lastMonitorSave = DateTimeOffset.Now;
    }

    private void LoadPreviousMonitoringState()
    {
        try
        {
            var root = Path.Combine(GetLocalDataDirectory(), ReleaseLayout.RootFolderName);
            var previous = ReleaseRunMonitor.LoadLatest(root);
            if (previous is null || _releaseHealthLabel is null)
            {
                return;
            }
            var unfinished = previous.FinishedAt is null;
            _releaseHealthLabel.Text = $"Ultima release: {previous.Status} | atualizado {previous.UpdatedAt:dd/MM/yyyy HH:mm:ss}"
                + (unfinished ? "\nExecucao sem encerramento registrado. Confira os logs e os processos antes de iniciar outra." : $"\nEncerrada em {previous.FinishedAt:dd/MM/yyyy HH:mm:ss}.");
            _releaseHealthLabel.ForeColor = unfinished ? Color.DarkOrange : Color.DarkBlue;
            AppendSummary(_releaseHealthLabel.Text);
        }
        catch (Exception exception)
        {
            AppendSummary($"Aviso: nao foi possivel ler o acompanhamento anterior: {exception.Message}");
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (_isRunning && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            AppendSummary("Ha uma release em andamento. Use Cancelar release e aguarde o encerramento antes de fechar.");
        }
    }
}
