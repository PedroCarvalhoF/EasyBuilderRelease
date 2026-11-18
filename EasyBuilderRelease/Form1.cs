using System.Diagnostics;
using System.Text;

namespace EasyBuilderRelease
{
    public partial class Form1 : Form
    {
        private const int MaxVisibleLogCharacters = 120_000;
        private const string DefaultBlazorProjectPath = @"C:\Users\PEDRO\Desktop\EasyPRO\EasyLoginBase\EasyLoginBase.WebAppBlazor\EasyLoginBase.WebAppBlazor.csproj";
        private const string DefaultWindowsFormsProjectPath = @"C:\Users\PEDRO\Desktop\EasyPRO\EasyModuloPontoVendaDesktop\EasyModuloPontoVendaDesktop\EasyModuloPontoVendaDesktop.csproj";
        private readonly ReleaseRunner _releaseRunner = new();
        private readonly List<ReleaseItem> _releaseItems = [];
        private readonly LastReleaseStore _lastReleaseStore = new(GetLocalDataDirectory());
        private readonly object _pendingLogsLock = new();
        private readonly Dictionary<TextBox, StringBuilder> _pendingLogs = [];
        private readonly System.Windows.Forms.Timer _logFlushTimer;
        private bool _isRunning;
        private bool _isGitRunning;
        private string? _lastReleaseRoot;
        private string? _gitRoot;
        private TabControl? _mainTabControl;
        private ListView? _gitCommitListView;
        private TextBox? _gitRepositoryTextBox;
        private TextBox? _gitCommitDetailsTextBox;
        private Label? _gitStatusLabel;
        private Button? _gitRefreshButton;
        private Button? _gitCheckoutButton;
        private Button? _gitCheckoutMainButton;
        private Label? _blazorLabel;
        private TextBox? _blazorProjectTextBox;
        private Button? _blazorButton;
        private Label? _windowsFormsLabel;
        private TextBox? _windowsFormsProjectTextBox;
        private Button? _windowsFormsButton;
        private TextBox? _windowsFormsLogTextBox;
        private TextBox? _blazorLogTextBox;
        private TextBox? _summaryLogTextBox;

        public Form1()
        {
            InitializeComponent();
            _logFlushTimer = new System.Windows.Forms.Timer(components!) { Interval = 100 };
            _logFlushTimer.Tick += (_, _) => FlushPendingLogs();
            _logFlushTimer.Start();
            ConfigureMainTabs();
            _releaseMonitorTimer = new System.Windows.Forms.Timer(components!) { Interval = 1000 };
            _releaseMonitorTimer.Tick += (_, _) => RefreshMonitoring();
            _releaseMonitorTimer.Start();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            ConfigureLogTextBoxes();
            LoadLastReleaseItems();
            LoadDefaultReleaseProjects();
            RefreshReleaseList();
            LoadPreviousMonitoringState();
            AppendSummary("Selecione os projetos .csproj e clique em Release em fila ou Release paralelo.");
        }

        private void ConfigureMainTabs()
        {
            var releaseControls = Controls
                .Cast<Control>()
                .Where(control => control is not TabControl)
                .ToList();

            _mainTabControl = new TabControl
            {
                Dock = DockStyle.Fill,
                Name = "tabControlMain"
            };

            var releaseTabPage = new TabPage
            {
                Name = "tabPageReleases",
                Text = "Releases"
            };

            var gitTabPage = new TabPage
            {
                Name = "tabPageGit",
                Text = "Git"
            };

            Controls.Clear();
            Controls.Add(_mainTabControl);
            _mainTabControl.TabPages.Add(releaseTabPage);
            _mainTabControl.TabPages.Add(gitTabPage);
            _mainTabControl.SelectedIndexChanged += async (_, _) =>
            {
                if (_mainTabControl.SelectedTab == gitTabPage && _gitRoot is null)
                {
                    await RefreshGitHistoryAsync();
                }
            };

            foreach (var control in releaseControls)
            {
                releaseTabPage.Controls.Add(control);
            }

            ConfigureAdditionalReleaseControls(releaseTabPage);
            ConfigureGitTab(gitTabPage);
        }

        private void ConfigureAdditionalReleaseControls(TabPage releaseTabPage)
        {
            const int left = 26;
            const int textLeft = 26;
            const int buttonLeft = 475;
            const int textWidth = 443;
            const int buttonWidth = 142;
            const int rowHeight = 51;
            const int labelTop = 31;
            const int textOffset = 18;
            const int blazorRow = 3;
            const int windowsFormsRow = 4;

            releaseTabPage.AutoScroll = true;

            _blazorLabel = new Label
            {
                AutoSize = true,
                Location = new Point(left, labelTop + (rowHeight * blazorRow)),
                Name = "labelBlazorWeb",
                Text = "Blazor WebApp"
            };

            _blazorProjectTextBox = new TextBox
            {
                Location = new Point(textLeft, _blazorLabel.Top + textOffset),
                Name = "textBoxBlazorWeb",
                ReadOnly = true,
                Size = new Size(textWidth, 23)
            };

            _blazorButton = new Button
            {
                Location = new Point(buttonLeft, _blazorProjectTextBox.Top),
                Name = "buttonBlazorWeb",
                Size = new Size(buttonWidth, 23),
                Text = "Adicionar Blazor",
                UseVisualStyleBackColor = true
            };
            _blazorButton.Click += (_, _) => AddProject(ReleaseKind.BlazorWeb, _blazorProjectTextBox!);

            _windowsFormsLabel = new Label
            {
                AutoSize = true,
                Location = new Point(left, labelTop + (rowHeight * windowsFormsRow)),
                Name = "labelWindowsForms",
                Text = "Windows Forms"
            };

            _windowsFormsProjectTextBox = new TextBox
            {
                Location = new Point(textLeft, _windowsFormsLabel.Top + textOffset),
                Name = "textBoxWindowsForms",
                ReadOnly = true,
                Size = new Size(textWidth, 23)
            };

            _windowsFormsButton = new Button
            {
                Location = new Point(buttonLeft, _windowsFormsProjectTextBox.Top),
                Name = "buttonWindowsForms",
                Size = new Size(buttonWidth, 23),
                Text = "Adicionar WinForms",
                UseVisualStyleBackColor = true
            };
            _windowsFormsButton.Click += (_, _) => AddProject(ReleaseKind.WindowsForms, _windowsFormsProjectTextBox!);

            _summaryLogTextBox = new TextBox
            {
                Location = new Point(left, 430),
                Size = new Size(591, 102),
                Font = new Font("Consolas", 9F),
                Multiline = true,
                Name = "textBoxSummaryLog",
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                BackColor = Color.Black,
                ForeColor = Color.Lime
            };
            releaseTabPage.Controls.Add(_summaryLogTextBox);

            releaseTabPage.Controls.Add(_blazorLabel);
            releaseTabPage.Controls.Add(_blazorProjectTextBox);
            releaseTabPage.Controls.Add(_blazorButton);
            releaseTabPage.Controls.Add(_windowsFormsLabel);
            releaseTabPage.Controls.Add(_windowsFormsProjectTextBox);
            releaseTabPage.Controls.Add(_windowsFormsButton);

            ConfigureMonitoringControls(releaseTabPage);
            ConfigureReleaseLogPanel();
            releaseTabPage.Resize += (_, _) => LayoutReleaseTab(releaseTabPage);
            LayoutReleaseTab(releaseTabPage);
        }

        private void LayoutReleaseTab(TabPage releaseTabPage)
        {
            if (_blazorLabel is null
                || _blazorProjectTextBox is null
                || _blazorButton is null
                || _windowsFormsLabel is null
                || _windowsFormsProjectTextBox is null
                || _windowsFormsButton is null
                || _summaryLogTextBox is null)
            {
                return;
            }

            const int margin = 18;
            const int gap = 10;
            const int rowHeight = 48;
            const int labelToInput = 18;
            const int inputHeight = 23;
            const int actionHeight = 25;
            const int summaryHeight = 104;
            const int healthHeight = 76;
            const int minListHeight = 120;
            const int minLogWidth = 430;
            const int leftWidth = 600;
            const int projectButtonWidth = 145;

            var viewWidth = Math.Max(releaseTabPage.ClientSize.Width, 1080);
            var viewHeight = Math.Max(releaseTabPage.ClientSize.Height, 640);
            var contentWidth = Math.Max(viewWidth, margin + leftWidth + gap + minLogWidth + margin);
            var textWidth = leftWidth - projectButtonWidth - gap;
            var buttonLeft = margin + textWidth + gap;
            var rowTop = margin;

            var rows = new (Label Label, TextBox TextBox, Button Button)[]
            {
                (label1, textBox1, button1),
                (label2, textBox2, button3),
                (label3, textBox3, button4),
                (_blazorLabel, _blazorProjectTextBox, _blazorButton),
                (_windowsFormsLabel, _windowsFormsProjectTextBox, _windowsFormsButton),
                (label4, textBox8, button7)
            };

            foreach (var (label, textBox, button) in rows)
            {
                label.Location = new Point(margin, rowTop);
                textBox.SetBounds(margin, rowTop + labelToInput, textWidth, inputHeight);
                button.SetBounds(buttonLeft, textBox.Top, projectButtonWidth, inputHeight);
                rowTop += rowHeight;
            }

            var listTop = rowTop + gap;
            var minimumContentHeight = listTop
                + minListHeight
                + gap
                + actionHeight
                + gap
                + actionHeight
                + gap
                + actionHeight
                + gap
                + healthHeight
                + gap
                + summaryHeight
                + margin;
            var contentHeight = Math.Max(viewHeight, minimumContentHeight);
            var summaryTop = contentHeight - margin - summaryHeight;
            var healthTop = summaryTop - gap - healthHeight;
            var monitoringControlsTop = healthTop - gap - actionHeight;
            var releaseButtonsTop = monitoringControlsTop - gap - actionHeight;
            var removeButtonTop = releaseButtonsTop - gap - actionHeight;
            var listHeight = Math.Max(minListHeight, removeButtonTop - gap - listTop);

            listView1.SetBounds(margin, listTop, leftWidth, listHeight);
            button5.SetBounds(margin, removeButtonTop, leftWidth, actionHeight);

            var releaseButtonWidth = (leftWidth - gap) / 2;
            button6.SetBounds(margin, releaseButtonsTop, releaseButtonWidth, actionHeight);
            button2.SetBounds(margin + releaseButtonWidth + gap, releaseButtonsTop, releaseButtonWidth, actionHeight);
            _summaryLogTextBox.SetBounds(margin, summaryTop, leftWidth, summaryHeight);
            LayoutMonitoringControls(margin, monitoringControlsTop, healthTop, leftWidth);

            var logsLeft = margin + leftWidth + gap;
            var logsWidth = Math.Max(minLogWidth, contentWidth - logsLeft - margin);
            tableLayoutPanel1.SetBounds(logsLeft, margin, logsWidth, contentHeight - (margin * 2));
            releaseTabPage.AutoScrollMinSize = new Size(contentWidth, contentHeight);
        }

        private void ConfigureReleaseLogPanel()
        {
            _blazorLogTextBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 9F),
                Multiline = true,
                Name = "textBoxBlazorLog",
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false
            };

            _windowsFormsLogTextBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 9F),
                Multiline = true,
                Name = "textBoxWindowsFormsLog",
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false
            };

            tableLayoutPanel1.SuspendLayout();
            try
            {
                tableLayoutPanel1.RowCount = 6;
                tableLayoutPanel1.RowStyles.Clear();
                for (int i = 0; i < 6; i++)
                {
                    tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 6f));
                }

                tableLayoutPanel1.Controls.Clear();
                tableLayoutPanel1.Controls.Add(textBox4, 0, 0); // MAUI Android
                tableLayoutPanel1.Controls.Add(textBox5, 0, 1); // MAUI Windows
                tableLayoutPanel1.Controls.Add(textBox6, 0, 2); // API
                tableLayoutPanel1.Controls.Add(_blazorLogTextBox, 0, 3); // Blazor WebApp
                tableLayoutPanel1.Controls.Add(_windowsFormsLogTextBox, 0, 4); // Windows Forms
                tableLayoutPanel1.Controls.Add(textBox7, 0, 5); // Print Server
            }
            finally
            {
                tableLayoutPanel1.ResumeLayout();
            }
        }

        private void ConfigureGitTab(TabPage gitTabPage)
        {
            var titleLabel = new Label
            {
                AutoSize = true,
                Font = new Font(Font, FontStyle.Bold),
                Location = new Point(18, 18),
                Name = "labelGitTitle",
                Text = "Gerenciador Git"
            };

            _gitRepositoryTextBox = new TextBox
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Location = new Point(18, 42),
                Name = "textBoxGitRepository",
                ReadOnly = true,
                Size = new Size(740, 23)
            };

            _gitRefreshButton = new Button
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(776, 41),
                Name = "buttonGitRefresh",
                Size = new Size(140, 25),
                Text = "Atualizar historico",
                UseVisualStyleBackColor = true
            };
            _gitRefreshButton.Click += gitRefreshButton_Click;

            _gitCheckoutButton = new Button
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Enabled = false,
                Location = new Point(922, 41),
                Name = "buttonGitCheckout",
                Size = new Size(160, 25),
                Text = "Checkout selecionado",
                UseVisualStyleBackColor = true
            };
            _gitCheckoutButton.Click += gitCheckoutButton_Click;

            _gitCheckoutMainButton = new Button
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(1088, 41),
                Name = "buttonGitCheckoutMain",
                Size = new Size(160, 25),
                Text = "Checkout main",
                UseVisualStyleBackColor = true
            };
            _gitCheckoutMainButton.Click += gitCheckoutMainButton_Click;

            _gitCommitListView = new ListView
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left,
                FullRowSelect = true,
                GridLines = true,
                HideSelection = false,
                Location = new Point(18, 82),
                MultiSelect = false,
                Name = "listViewGitCommits",
                Size = new Size(720, 520),
                UseCompatibleStateImageBehavior = false,
                View = View.Details
            };
            _gitCommitListView.Columns.Add("Hash", 82);
            _gitCommitListView.Columns.Add("Data", 150);
            _gitCommitListView.Columns.Add("Autor", 160);
            _gitCommitListView.Columns.Add("Refs", 180);
            _gitCommitListView.Columns.Add("Mensagem", 420);
            _gitCommitListView.SelectedIndexChanged += gitCommitListView_SelectedIndexChanged;
            _gitCommitListView.DoubleClick += gitCommitListView_DoubleClick;

            _gitCommitDetailsTextBox = new TextBox
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                Font = new Font("Consolas", 9F),
                Location = new Point(754, 82),
                Multiline = true,
                Name = "textBoxGitCommitDetails",
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                Size = new Size(494, 520),
                WordWrap = false
            };

            _gitStatusLabel = new Label
            {
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true,
                Location = new Point(18, 616),
                Name = "labelGitStatus",
                Size = new Size(1230, 24),
                Text = "Carregando historico Git..."
            };

            gitTabPage.Controls.Add(titleLabel);
            gitTabPage.Controls.Add(_gitRepositoryTextBox);
            gitTabPage.Controls.Add(_gitRefreshButton);
            gitTabPage.Controls.Add(_gitCheckoutButton);
            gitTabPage.Controls.Add(_gitCheckoutMainButton);
            gitTabPage.Controls.Add(_gitCommitListView);
            gitTabPage.Controls.Add(_gitCommitDetailsTextBox);
            gitTabPage.Controls.Add(_gitStatusLabel);

            gitTabPage.Resize += (_, _) => LayoutGitTab(gitTabPage);
            LayoutGitTab(gitTabPage);
        }

        private void LayoutGitTab(TabPage gitTabPage)
        {
            if (_gitRepositoryTextBox is null
                || _gitRefreshButton is null
                || _gitCheckoutButton is null
                || _gitCheckoutMainButton is null
                || _gitCommitListView is null
                || _gitCommitDetailsTextBox is null
                || _gitStatusLabel is null)
            {
                return;
            }

            var width = Math.Max(gitTabPage.ClientSize.Width, 1000);
            var height = Math.Max(gitTabPage.ClientSize.Height, 500);
            const int margin = 18;
            const int gap = 14;
            const int buttonTop = 41;
            const int contentTop = 82;
            const int statusHeight = 24;
            const int buttonWidth = 160;
            const int refreshButtonWidth = 140;
            var contentBottom = height - margin - statusHeight - 10;
            var contentHeight = Math.Max(260, contentBottom - contentTop);
            var listWidth = Math.Min(720, Math.Max(520, (width - (margin * 2) - gap) / 2));
            var detailLeft = margin + listWidth + gap;
            var detailWidth = Math.Max(320, width - detailLeft - margin);

            _gitCheckoutMainButton.Location = new Point(width - margin - buttonWidth, buttonTop);
            _gitCheckoutMainButton.Size = new Size(buttonWidth, 25);

            _gitCheckoutButton.Location = new Point(_gitCheckoutMainButton.Left - gap - buttonWidth, buttonTop);
            _gitCheckoutButton.Size = new Size(buttonWidth, 25);

            _gitRefreshButton.Location = new Point(_gitCheckoutButton.Left - gap - refreshButtonWidth, buttonTop);
            _gitRefreshButton.Size = new Size(refreshButtonWidth, 25);

            _gitRepositoryTextBox.Location = new Point(margin, 42);
            _gitRepositoryTextBox.Size = new Size(Math.Max(260, _gitRefreshButton.Left - margin - gap), 23);

            _gitCommitListView.Location = new Point(margin, contentTop);
            _gitCommitListView.Size = new Size(listWidth, contentHeight);

            _gitCommitDetailsTextBox.Location = new Point(detailLeft, contentTop);
            _gitCommitDetailsTextBox.Size = new Size(detailWidth, contentHeight);

            _gitStatusLabel.Location = new Point(margin, height - margin - statusHeight);
            _gitStatusLabel.Size = new Size(width - (margin * 2), statusHeight);
        }

        private void ConfigureLogTextBoxes()
        {
            foreach (var textBox in GetReleaseLogTextBoxes())
            {
                StyleLogTextBox(textBox);
            }

            ResetLogTextBoxes();
        }

        private IEnumerable<TextBox> GetReleaseLogTextBoxes()
        {
            yield return textBox4;
            yield return textBox5;
            yield return textBox6;

            if (_blazorLogTextBox is not null)
            {
                yield return _blazorLogTextBox;
            }

            if (_windowsFormsLogTextBox is not null)
            {
                yield return _windowsFormsLogTextBox;
            }

            yield return textBox7;
        }

        private static void StyleLogTextBox(TextBox textBox)
        {
            textBox.BackColor = Color.Black;
            textBox.ForeColor = Color.Lime;
            textBox.Font = new Font("Consolas", 9F);
        }

        private void ResetLogTextBoxes()
        {
            ResetLog(textBox4, "Log MAUI Android");
            ResetLog(textBox5, "Log MAUI Windows");
            ResetLog(textBox6, "Log API");

            if (_blazorLogTextBox is not null)
            {
                ResetLog(_blazorLogTextBox, "Log Blazor WebApp");
            }

            if (_windowsFormsLogTextBox is not null)
            {
                ResetLog(_windowsFormsLogTextBox, "Log Windows Forms");
            }

            ResetLog(textBox7, "Log Servidor Impressao");

            if (_summaryLogTextBox is not null)
            {
                ResetLog(_summaryLogTextBox, "Resumo (Concluidos)");
            }
        }

        private static void ResetLog(TextBox textBox, string title)
        {
            textBox.Text = $"== {title} =={Environment.NewLine}";
            textBox.SelectionStart = textBox.TextLength;
        }

        private void button1_Click(object sender, EventArgs e)
        {
            AddProject(ReleaseKind.MauiAndroid, textBox1);
        }

        private void button3_Click(object sender, EventArgs e)
        {
            AddProject(ReleaseKind.MauiWindows, textBox2);
        }

        private void button4_Click(object sender, EventArgs e)
        {
            AddProject(ReleaseKind.Api, textBox3);
        }

        private void button7_Click(object sender, EventArgs e)
        {
            AddProject(ReleaseKind.PrintServer, textBox8);
        }

        private async void button2_Click(object sender, EventArgs e)
        {
            await ExecuteReleaseAsync(runParallel: true);
        }

        private async void button6_Click(object sender, EventArgs e)
        {
            await ExecuteReleaseAsync(runParallel: false);
        }

        private async Task ExecuteReleaseAsync(bool runParallel)
        {
            if (_isRunning)
            {
                return;
            }

            if (_releaseItems.Count == 0)
            {
                MessageBox.Show(
                    "Adicione ao menos um projeto para gerar release.",
                    "Easy Builder Release",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            _runOptions = new ReleaseRunOptions
            {
                MauiTimeout = TimeSpan.FromMinutes((double)(_mauiTimeoutInput?.Value ?? 180)),
                OtherTimeout = TimeSpan.FromMinutes((double)(_otherTimeoutInput?.Value ?? 60))
            };
            _releaseCancellation = new CancellationTokenSource();
            _runMonitor = null;
            _runState = "Executando";
            _monitorSaveError = null;
            _isRunning = true;
            SetControlsEnabled(false);
            ClearLogs();

            try
            {
                var releaseRoot = CreateReleaseRoot();
                var logsDirectory = ReleaseLayout.CreateRunLogsDirectory(releaseRoot);

                AppendSummary($"Release: {releaseRoot}");
                AppendSummary(runParallel
                    ? "Executando builds em paralelo..."
                    : "Executando builds em fila...");

                foreach (var item in _releaseItems)
                {
                    item.OutputDirectory = Path.Combine(releaseRoot, ReleaseLayout.GetRelativeOutputDirectory(item.Kind, item.ProjectFile));
                    item.PrepareForRun();
                }

                RefreshReleaseList();
                _runMonitor = new ReleaseRunMonitor(releaseRoot, logsDirectory, _releaseItems, _runOptions, runParallel);
                SaveLastReleaseItems(releaseRoot);
                SaveMonitoringState();
                UpdateMonitoringView();

                var results = new List<ReleaseRunResult>();
                results.AddRange(await RunReleaseItemsAsync(runParallel, logsDirectory));

                WriteManifest(releaseRoot, logsDirectory, results);
                SaveLastReleaseItems(releaseRoot);
                _runState = results.Any(result => result.ProcessCleanupFailed) ? "Falhou"
                    : _releaseCancellation.IsCancellationRequested ? "Cancelado"
                    : results.All(result => result.Succeeded) ? "Concluido" : "Concluido com falhas";
                AppendSummary($"Manifesto: {Path.Combine(releaseRoot, "manifesto-release.txt")}");
                AppendSummary(_runState switch
                {
                    "Concluido" => "Release finalizado com sucesso.",
                    "Cancelado" => "Release cancelado. Consulte os resultados de cada projeto.",
                    _ => "Release finalizado com falhas. Consulte os logs."
                });

                OpenReleaseFolder(releaseRoot);
            }
            catch (Exception ex)
            {
                _runState = "Falhou";
                foreach (var item in _releaseItems.Where(item => item.FinishedAt is null))
                {
                    item.Status = "Interrompido";
                    item.FinishedAt = DateTimeOffset.Now;
                    item.Message = ex.Message;
                }
                AppendSummary($"Nao foi possivel concluir o release: {ex.Message}");
            }
            finally
            {
                _runMonitor?.Finish(_runState);
                SaveMonitoringState();
                UpdateMonitoringView();
                RefreshReleaseList();
                FlushPendingLogs();
                _isRunning = false;
                SetControlsEnabled(true);
                _releaseCancellation.Dispose();
                _releaseCancellation = null;
            }
        }

        private async Task<IReadOnlyCollection<ReleaseRunResult>> RunReleaseItemsAsync(bool runParallel, string logsDirectory)
        {
            return runParallel
                ? await RunReleaseItemsInParallelAsync(logsDirectory)
                : await RunReleaseItemsInQueueAsync(logsDirectory);
        }

        private async Task<IReadOnlyCollection<ReleaseRunResult>> RunReleaseItemsInParallelAsync(string logsDirectory)
        {
            var independentItems = _releaseItems
                .Where(item => item.Kind != ReleaseKind.BlazorWeb)
                .ToList();

            var blazorItems = _releaseItems
                .Where(item => item.Kind == ReleaseKind.BlazorWeb)
                .ToList();

            var independentTasks = independentItems
                .Select(item => new
                {
                    Item = item,
                    Task = Task.Run(() => RunReleaseItemAsync(item, logsDirectory))
                })
                .ToList();

            var apiTask = independentTasks
                .FirstOrDefault(task => task.Item.Kind == ReleaseKind.Api)
                ?.Task;

            var blazorTasks = blazorItems
                .Select(item => RunBlazorReleaseAfterApiAsync(item, apiTask, logsDirectory))
                .ToList();

            var allTasks = independentTasks
                .Select(task => task.Task)
                .Concat(blazorTasks)
                .ToArray();

            return await Task.WhenAll(allTasks);
        }

        private async Task<IReadOnlyCollection<ReleaseRunResult>> RunReleaseItemsInQueueAsync(string logsDirectory)
        {
            var results = new List<ReleaseRunResult>();
            ReleaseRunResult? apiResult = null;

            foreach (var item in OrderReleaseItemsForDependencies())
            {
                if (_releaseCancellation?.IsCancellationRequested == true)
                {
                    results.Add(CreateBlockedReleaseResult(item, logsDirectory, "Cancelado antes de iniciar.", cancelled: true));
                    continue;
                }
                if (item.Kind == ReleaseKind.BlazorWeb)
                {
                    if (apiResult is null)
                    {
                        results.Add(CreateBlockedReleaseResult(
                            item,
                            logsDirectory,
                            "Release da API precisa estar na lista e concluir antes do Blazor."));
                        continue;
                    }

                    if (!apiResult.Succeeded)
                    {
                        results.Add(CreateBlockedReleaseResult(
                            item,
                            logsDirectory,
                            "Release da API falhou; Blazor nao sera publicado."));
                        continue;
                    }

                    AppendSummary("Blazor WebApp: API concluida; iniciando publish.");
                }

                var result = await RunReleaseItemAsync(item, logsDirectory);
                if (item.Kind == ReleaseKind.Api)
                {
                    apiResult = result;
                }

                results.Add(result);
            }

            return results;
        }

        private async Task<ReleaseRunResult> RunBlazorReleaseAfterApiAsync(
            ReleaseItem item,
            Task<ReleaseRunResult>? apiTask,
            string logsDirectory)
        {
            if (_releaseCancellation?.IsCancellationRequested == true)
            {
                return CreateBlockedReleaseResult(item, logsDirectory, "Cancelado antes de iniciar.", cancelled: true);
            }
            if (apiTask is null)
            {
                return CreateBlockedReleaseResult(
                    item,
                    logsDirectory,
                    "Release da API precisa estar na lista e concluir antes do Blazor.");
            }

            AppendSummary("Blazor WebApp: aguardando API concluir.");
            var apiResult = await apiTask;
            if (_releaseCancellation?.IsCancellationRequested == true)
            {
                return CreateBlockedReleaseResult(item, logsDirectory, "Cancelado antes de iniciar.", cancelled: true);
            }
            if (!apiResult.Succeeded)
            {
                return CreateBlockedReleaseResult(
                    item,
                    logsDirectory,
                    "Release da API falhou; Blazor nao sera publicado.");
            }

            AppendSummary("Blazor WebApp: API concluida; iniciando publish.");
            return await RunReleaseItemAsync(item, logsDirectory);
        }

        private IEnumerable<ReleaseItem> OrderReleaseItemsForDependencies()
        {
            foreach (var item in _releaseItems.Where(item => item.Kind != ReleaseKind.BlazorWeb))
            {
                yield return item;
            }

            foreach (var item in _releaseItems.Where(item => item.Kind == ReleaseKind.BlazorWeb))
            {
                yield return item;
            }
        }

        private async Task<ReleaseRunResult> RunReleaseItemAsync(ReleaseItem item, string logsDirectory)
        {
            UpdateItemStatus(item, "Executando");
            var result = await _releaseRunner.RunAsync(
                item,
                logsDirectory,
                GetLogWriter(item.Kind),
                AppendSummary,
                _releaseCancellation?.Token ?? CancellationToken.None,
                _runOptions);
            if (result.ProcessCleanupFailed)
            {
                _releaseCancellation?.Cancel();
                AppendSummary("Fila interrompida: um processo nao pode ser encerrado. Confira o PID registrado no acompanhamento.");
            }
            UpdateItemStatus(item, item.Status);
            return result;
        }

        private ReleaseRunResult CreateBlockedReleaseResult(
            ReleaseItem item,
            string logsDirectory,
            string reason,
            bool cancelled = false)
        {
            var logFile = Path.Combine(logsDirectory, item.Kind.LogFileName());
            var commandText = item.CommandText;
            var lines = new[]
            {
                $"[{DateTime.Now:HH:mm:ss}] {commandText}",
                $"[{DateTime.Now:HH:mm:ss}] {(cancelled ? "CANCELADO" : "BLOQUEADO")}: {reason}"
            };

            try
            {
                Directory.CreateDirectory(logsDirectory);
                File.WriteAllLines(logFile, lines, new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                reason += $" Nao foi possivel gravar o log: {ex.Message}";
            }

            var writeItemLog = GetLogWriter(item.Kind);
            foreach (var line in lines)
            {
                writeItemLog(line);
            }

            item.ExitCode = cancelled ? -3 : -1;
            item.FinishedAt = DateTimeOffset.Now;
            item.Message = reason;
            UpdateItemStatus(item, cancelled ? "Cancelado" : "Bloqueado");
            AppendSummary($"{item.Kind.DisplayName()}: {item.Status}. {reason}");

            return new ReleaseRunResult
            {
                Item = item,
                LogFile = logFile,
                CommandText = commandText,
                ExitCode = item.ExitCode.Value,
                Cancelled = cancelled,
                ErrorMessage = reason,
                Succeeded = false
            };
        }

        private void button5_Click(object sender, EventArgs e)
        {
            RemoveSelectedItem();
        }

        private void removerSelecionadoToolStripMenuItem_Click(object sender, EventArgs e)
        {
            RemoveSelectedItem();
        }

        private void listView1_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete)
            {
                RemoveSelectedItem();
                e.Handled = true;
            }
        }

        private void AddProject(ReleaseKind kind, TextBox targetTextBox)
        {
            if (_isRunning)
            {
                return;
            }

            using var dialog = new OpenFileDialog
            {
                Title = $"Selecionar projeto {kind.DisplayName()}",
                Filter = "Projetos C# (*.csproj)|*.csproj",
                InitialDirectory = Directory.Exists(@"C:\Users\PEDRO\Desktop\EasyPRO")
                    ? @"C:\Users\PEDRO\Desktop\EasyPRO"
                    : Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            var validation = _releaseRunner.ValidateProject(kind, dialog.FileName);
            if (!validation.IsValid)
            {
                MessageBox.Show(
                    validation.Message,
                    "Projeto invalido",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            var existing = _releaseItems.FirstOrDefault(item => item.Kind == kind);
            if (existing is null)
            {
                _releaseItems.Add(new ReleaseItem(kind, dialog.FileName));
            }
            else
            {
                existing.ProjectFile = dialog.FileName;
                existing.OutputDirectory = ReleaseLayout.GetRelativeOutputDirectory(kind, dialog.FileName);
                existing.Status = "Pronto";
                existing.ExitCode = null;
            }

            targetTextBox.Text = dialog.FileName;
            RefreshReleaseList();
            SaveLastReleaseItems();
            AppendSummary($"{kind.DisplayName()}: projeto adicionado.");
        }

        private void RemoveSelectedItem()
        {
            if (_isRunning || listView1.SelectedItems.Count == 0)
            {
                return;
            }

            if (listView1.SelectedItems[0].Tag is not ReleaseItem item)
            {
                return;
            }

            _releaseItems.Remove(item);

            switch (item.Kind)
            {
                case ReleaseKind.MauiAndroid:
                    textBox1.Clear();
                    break;
                case ReleaseKind.MauiWindows:
                    textBox2.Clear();
                    break;
                case ReleaseKind.Api:
                    textBox3.Clear();
                    break;
                case ReleaseKind.PrintServer:
                    textBox8.Clear();
                    break;
                case ReleaseKind.BlazorWeb:
                    _blazorProjectTextBox?.Clear();
                    break;
                case ReleaseKind.WindowsForms:
                    _windowsFormsProjectTextBox?.Clear();
                    break;
            }

            RefreshReleaseList();
            SaveLastReleaseItems();
            AppendSummary($"{item.Kind.DisplayName()}: removido da lista.");
        }

        private void LoadLastReleaseItems()
        {
            LastReleaseSettings settings;
            try
            {
                settings = _lastReleaseStore.Load();
            }
            catch (Exception ex)
            {
                AppendSummary($"Aviso: nao foi possivel carregar o ultimo release: {ex.Message}");
                return;
            }

            _lastReleaseRoot = settings.LastReleaseRoot;
            if (_mauiTimeoutInput is not null) _mauiTimeoutInput.Value = Math.Clamp(settings.MauiTimeoutMinutes, 1, 1440);
            if (_otherTimeoutInput is not null) _otherTimeoutInput.Value = Math.Clamp(settings.OtherTimeoutMinutes, 1, 1440);

            var loaded = 0;
            var skipped = 0;

            foreach (var savedProject in settings.Projects)
            {
                if (!Enum.TryParse<ReleaseKind>(savedProject.Kind, ignoreCase: true, out var kind)
                    || string.IsNullOrWhiteSpace(savedProject.ProjectFile)
                    || _releaseItems.Any(item => item.Kind == kind))
                {
                    skipped++;
                    continue;
                }

                var validation = _releaseRunner.ValidateProject(kind, savedProject.ProjectFile);
                if (!validation.IsValid)
                {
                    skipped++;
                    AppendSummary($"{kind.DisplayName()}: projeto salvo ignorado. {validation.Message}");
                    continue;
                }

                _releaseItems.Add(new ReleaseItem(kind, savedProject.ProjectFile));
                SetProjectTextBox(kind, savedProject.ProjectFile);
                loaded++;
            }

            if (loaded > 0)
            {
                AppendSummary($"{loaded} projeto(s) carregado(s) do ultimo uso.");
            }

            if (!string.IsNullOrWhiteSpace(_lastReleaseRoot))
            {
                AppendSummary($"Ultimo release: {_lastReleaseRoot}");
            }

            if (skipped > 0)
            {
                AppendSummary($"{skipped} projeto(s) salvo(s) ignorado(s).");
            }
        }

        private void LoadDefaultReleaseProjects()
        {
            var addedAny = false;
            addedAny |= AddDefaultReleaseProject(ReleaseKind.BlazorWeb, DefaultBlazorProjectPath);
            addedAny |= AddDefaultReleaseProject(ReleaseKind.WindowsForms, DefaultWindowsFormsProjectPath);

            if (addedAny)
            {
                SaveLastReleaseItems();
            }
        }

        private bool AddDefaultReleaseProject(ReleaseKind kind, string projectFile)
        {
            if (_releaseItems.Any(item => item.Kind == kind))
            {
                return false;
            }

            if (!File.Exists(projectFile))
            {
                AppendSummary($"{kind.DisplayName()}: caminho padrao nao encontrado: {projectFile}");
                return false;
            }

            var validation = _releaseRunner.ValidateProject(kind, projectFile);
            if (!validation.IsValid)
            {
                AppendSummary($"{kind.DisplayName()}: projeto padrao ignorado. {validation.Message}");
                return false;
            }

            _releaseItems.Add(new ReleaseItem(kind, projectFile));
            SetProjectTextBox(kind, projectFile);
            AppendSummary($"{kind.DisplayName()}: projeto padrao carregado.");
            return true;
        }

        private void SaveLastReleaseItems(string? lastReleaseRoot = null)
        {
            if (!string.IsNullOrWhiteSpace(lastReleaseRoot))
            {
                _lastReleaseRoot = lastReleaseRoot;
            }

            var settings = new LastReleaseSettings
            {
                SavedAt = DateTime.Now,
                LastReleaseRoot = _lastReleaseRoot,
                MauiTimeoutMinutes = (int)(_mauiTimeoutInput?.Value ?? 180),
                OtherTimeoutMinutes = (int)(_otherTimeoutInput?.Value ?? 60),
                Projects = _releaseItems
                    .OrderBy(item => item.Kind)
                    .Select(item => new LastReleaseProject
                    {
                        Kind = item.Kind.ToString(),
                        ProjectFile = item.ProjectFile
                    })
                    .ToList()
            };

            try
            {
                _lastReleaseStore.Save(settings);
            }
            catch (Exception ex)
            {
                AppendSummary($"Aviso: nao foi possivel salvar o ultimo release: {ex.Message}");
            }
        }

        private void SetProjectTextBox(ReleaseKind kind, string value)
        {
            switch (kind)
            {
                case ReleaseKind.MauiAndroid:
                    textBox1.Text = value;
                    break;
                case ReleaseKind.MauiWindows:
                    textBox2.Text = value;
                    break;
                case ReleaseKind.Api:
                    textBox3.Text = value;
                    break;
                case ReleaseKind.PrintServer:
                    textBox8.Text = value;
                    break;
                case ReleaseKind.BlazorWeb:
                    if (_blazorProjectTextBox is not null)
                    {
                        _blazorProjectTextBox.Text = value;
                    }
                    break;
                case ReleaseKind.WindowsForms:
                    if (_windowsFormsProjectTextBox is not null)
                    {
                        _windowsFormsProjectTextBox.Text = value;
                    }
                    break;
            }
        }

        private void RefreshReleaseList()
        {
            listView1.BeginUpdate();
            try
            {
                listView1.Items.Clear();
                foreach (var item in _releaseItems)
                {
                    var listItem = new ListViewItem(item.Kind.DisplayName())
                    {
                        Tag = item
                    };
                    listItem.SubItems.Add(item.ProjectFile);
                    listItem.SubItems.Add(item.OutputDirectory);
                    listItem.SubItems.Add(item.Status);
                    listView1.Items.Add(listItem);
                }

                foreach (ColumnHeader column in listView1.Columns)
                {
                    column.Width = -2;
                }
            }
            finally
            {
                listView1.EndUpdate();
            }
        }

        private void UpdateItemStatus(ReleaseItem item, string status)
        {
            item.Status = status;
            BeginInvokeIfNeeded(RefreshReleaseList);
        }

        private Action<string> GetLogWriter(ReleaseKind kind) => kind switch
        {
            ReleaseKind.MauiAndroid => line => AppendLog(textBox4, line),
            ReleaseKind.MauiWindows => line => AppendLog(textBox5, line),
            ReleaseKind.Api => line => AppendLog(textBox6, line),
            ReleaseKind.BlazorWeb => line => AppendLog(_blazorLogTextBox ?? textBox6, line),
            ReleaseKind.WindowsForms => line => AppendLog(_windowsFormsLogTextBox ?? textBox7, line),
            ReleaseKind.PrintServer => line => AppendLog(textBox7, line),
            _ => AppendSummary
        };

        private void ClearLogs()
        {
            lock (_pendingLogsLock)
            {
                _pendingLogs.Clear();
            }
            ResetLogTextBoxes();
        }

        private void AppendSummary(string line)
        {
            if (_summaryLogTextBox is not null)
            {
                AppendLog(_summaryLogTextBox, $"[{DateTime.Now:HH:mm:ss}] {line}");
            }
            else
            {
                AppendLog(textBox7, $"[{DateTime.Now:HH:mm:ss}] {line}");
            }
        }

        private void AppendLog(TextBox textBox, string line)
        {
            lock (_pendingLogsLock)
            {
                if (!_pendingLogs.TryGetValue(textBox, out var pending))
                {
                    pending = new StringBuilder();
                    _pendingLogs.Add(textBox, pending);
                }

                pending.AppendLine(line);
                if (pending.Length > MaxVisibleLogCharacters)
                {
                    pending.Remove(0, pending.Length - MaxVisibleLogCharacters);
                }
            }
        }

        private void FlushPendingLogs()
        {
            KeyValuePair<TextBox, string>[] batches;
            lock (_pendingLogsLock)
            {
                batches = _pendingLogs.Select(pair => KeyValuePair.Create(pair.Key, pair.Value.ToString())).ToArray();
                _pendingLogs.Clear();
            }

            foreach (var (textBox, text) in batches)
            {
                if (textBox.IsDisposed)
                {
                    continue;
                }

                textBox.AppendText(text);
                if (textBox.TextLength > MaxVisibleLogCharacters)
                {
                    textBox.Select(0, textBox.TextLength - MaxVisibleLogCharacters);
                    textBox.SelectedText = "";
                }
                textBox.SelectionStart = textBox.TextLength;
                textBox.ScrollToCaret();
            }
        }

        private void BeginInvokeIfNeeded(Action action)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                BeginInvoke(action);
            }
            else
            {
                action();
            }
        }

        private void SetControlsEnabled(bool enabled)
        {
            button1.Enabled = enabled;
            button2.Enabled = enabled;
            button3.Enabled = enabled;
            button4.Enabled = enabled;
            button5.Enabled = enabled;
            button6.Enabled = enabled;
            button7.Enabled = enabled;
            if (_blazorButton is not null)
            {
                _blazorButton.Enabled = enabled;
            }
            if (_windowsFormsButton is not null)
            {
                _windowsFormsButton.Enabled = enabled;
            }
            listView1.Enabled = enabled;
            if (_mauiTimeoutInput is not null) _mauiTimeoutInput.Enabled = enabled;
            if (_otherTimeoutInput is not null) _otherTimeoutInput.Enabled = enabled;
            if (_cancelReleaseButton is not null) _cancelReleaseButton.Enabled = !enabled;
            SetGitControlsEnabled(enabled);
        }

        private async void gitRefreshButton_Click(object? sender, EventArgs e)
        {
            await RefreshGitHistoryAsync();
        }

        private async void gitCommitListView_SelectedIndexChanged(object? sender, EventArgs e)
        {
            UpdateGitSelectionButtons();
            await ShowSelectedCommitDetailsAsync();
        }

        private async void gitCommitListView_DoubleClick(object? sender, EventArgs e)
        {
            await CheckoutSelectedCommitAsync();
        }

        private async void gitCheckoutButton_Click(object? sender, EventArgs e)
        {
            await CheckoutSelectedCommitAsync();
        }

        private async void gitCheckoutMainButton_Click(object? sender, EventArgs e)
        {
            await CheckoutMainAsync();
        }

        private async Task RefreshGitHistoryAsync()
        {
            if (_isGitRunning)
            {
                return;
            }

            _isGitRunning = true;
            SetGitControlsEnabled(false);
            SetGitStatus("Carregando historico Git...");

            try
            {
                var gitRoot = await GetGitRootAsync(GetLocalDataDirectory());
                if (gitRoot is null)
                {
                    _gitRoot = null;
                    SetGitRepositoryText("Repositorio Git nao encontrado.");
                    SetGitDetails("Nao foi possivel encontrar um repositorio Git para este aplicativo.");
                    SetGitStatus("Repositorio Git nao encontrado.");
                    RefreshGitCommitList([], null);
                    return;
                }

                _gitRoot = gitRoot;
                SetGitRepositoryText(gitRoot);

                var branchResult = await RunGitAsync(gitRoot, ["branch", "--show-current"]);
                var headResult = await RunGitAsync(gitRoot, ["rev-parse", "HEAD"]);
                var logResult = await RunGitAsync(gitRoot, [
                    "log",
                    "--all",
                    "--date=iso-local",
                    "--pretty=format:%H%x1f%h%x1f%ad%x1f%an%x1f%D%x1f%s%x1e"
                ]);

                if (logResult.ExitCode != 0)
                {
                    SetGitDetails(logResult.Output);
                    SetGitStatus($"Falha ao carregar historico Git (exit code {logResult.ExitCode}).");
                    RefreshGitCommitList([], null);
                    return;
                }

                var commits = ParseGitLog(logResult.Output);
                var head = headResult.ExitCode == 0 ? headResult.Output.Trim() : null;
                var branch = branchResult.ExitCode == 0 && !string.IsNullOrWhiteSpace(branchResult.Output)
                    ? branchResult.Output.Trim()
                    : "HEAD destacado";

                RefreshGitCommitList(commits, head);
                SetGitStatus($"Branch: {branch} | Commits carregados: {commits.Count}");

                if (commits.Count == 0)
                {
                    SetGitDetails("Nenhum commit encontrado.");
                }
            }
            finally
            {
                _isGitRunning = false;
                SetGitControlsEnabled(!_isRunning);
            }
        }

        private void RefreshGitCommitList(IReadOnlyList<GitCommitInfo> commits, string? currentHead)
        {
            if (_gitCommitListView is null)
            {
                return;
            }

            _gitCommitListView.BeginUpdate();
            try
            {
                _gitCommitListView.Items.Clear();

                foreach (var commit in commits)
                {
                    var refs = commit.Decorations;
                    var isCurrentHead = string.Equals(commit.FullHash, currentHead, StringComparison.OrdinalIgnoreCase);
                    if (isCurrentHead && !refs.Contains("HEAD", StringComparison.OrdinalIgnoreCase))
                    {
                        refs = string.IsNullOrWhiteSpace(refs) ? "HEAD" : $"HEAD, {refs}";
                    }

                    var listItem = new ListViewItem(commit.ShortHash)
                    {
                        Tag = commit
                    };
                    listItem.SubItems.Add(commit.DateText);
                    listItem.SubItems.Add(commit.Author);
                    listItem.SubItems.Add(refs);
                    listItem.SubItems.Add(commit.Subject);

                    if (isCurrentHead)
                    {
                        listItem.Font = new Font(_gitCommitListView.Font, FontStyle.Bold);
                    }

                    _gitCommitListView.Items.Add(listItem);
                }

                foreach (ColumnHeader column in _gitCommitListView.Columns)
                {
                    column.Width = -2;
                }
            }
            finally
            {
                _gitCommitListView.EndUpdate();
            }

            UpdateGitSelectionButtons();
        }

        private async Task ShowSelectedCommitDetailsAsync()
        {
            var commit = GetSelectedGitCommit();
            if (commit is null)
            {
                return;
            }

            var gitRoot = await EnsureGitRootAsync();
            if (gitRoot is null)
            {
                return;
            }

            SetGitDetails("Carregando detalhes do commit...");
            var result = await RunGitAsync(gitRoot, [
                "show",
                "--stat",
                "--name-status",
                "--format=fuller",
                "--no-ext-diff",
                commit.FullHash
            ]);

            SetGitDetails(result.ExitCode == 0
                ? result.Output
                : $"Falha ao carregar detalhes do commit.\r\n\r\n{result.Output}");
        }

        private async Task CheckoutSelectedCommitAsync()
        {
            if (_isRunning || _isGitRunning)
            {
                return;
            }

            var commit = GetSelectedGitCommit();
            if (commit is null)
            {
                MessageBox.Show(
                    "Selecione um commit no historico.",
                    "Easy Builder Release",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            var gitRoot = await EnsureGitRootAsync();
            if (gitRoot is null || !await EnsureCleanGitWorktreeAsync(gitRoot))
            {
                return;
            }

            var confirmation = MessageBox.Show(
                $"Fazer checkout do commit {commit.ShortHash}?\r\n\r\n{commit.Subject}\r\n\r\nO repositorio ficara em HEAD destacado.",
                "Confirmar checkout",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);

            if (confirmation != DialogResult.Yes)
            {
                return;
            }

            await RunGitCheckoutAsync(gitRoot, ["checkout", "--detach", commit.FullHash], $"Checkout realizado: {commit.ShortHash}");
        }

        private async Task CheckoutMainAsync()
        {
            if (_isRunning || _isGitRunning)
            {
                return;
            }

            var gitRoot = await EnsureGitRootAsync();
            if (gitRoot is null || !await EnsureCleanGitWorktreeAsync(gitRoot))
            {
                return;
            }

            var confirmation = MessageBox.Show(
                "Fazer checkout da branch main?",
                "Confirmar checkout",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2);

            if (confirmation != DialogResult.Yes)
            {
                return;
            }

            await RunGitCheckoutAsync(gitRoot, ["checkout", "main"], "Checkout realizado: main");
        }

        private async Task RunGitCheckoutAsync(string gitRoot, IReadOnlyList<string> arguments, string successMessage)
        {
            _isGitRunning = true;
            SetGitControlsEnabled(false);
            SetGitStatus("Executando checkout...");

            try
            {
                var result = await RunGitAsync(gitRoot, arguments);
                SetGitDetails(result.Output);

                if (result.ExitCode == 0)
                {
                    AppendSummary($"Git: {successMessage}.");
                    SetGitStatus(successMessage);
                }
                else
                {
                    AppendSummary($"Git: checkout falhou (exit code {result.ExitCode}).");
                    SetGitStatus($"Checkout falhou (exit code {result.ExitCode}).");
                }
            }
            finally
            {
                _isGitRunning = false;
                SetGitControlsEnabled(!_isRunning);
            }

            await RefreshGitHistoryAsync();
        }

        private async Task<bool> EnsureCleanGitWorktreeAsync(string gitRoot)
        {
            var statusResult = await RunGitAsync(gitRoot, ["status", "--porcelain"]);
            if (statusResult.ExitCode != 0)
            {
                SetGitDetails(statusResult.Output);
                SetGitStatus($"Nao foi possivel verificar status Git (exit code {statusResult.ExitCode}).");
                return false;
            }

            if (string.IsNullOrWhiteSpace(statusResult.Output))
            {
                return true;
            }

            SetGitDetails($"Existem alteracoes pendentes. Commit ou descarte antes de fazer checkout.\r\n\r\n{statusResult.Output}");
            SetGitStatus("Checkout bloqueado: existem alteracoes pendentes.");

            MessageBox.Show(
                "Existem alteracoes pendentes no repositorio. Checkout bloqueado para preservar os arquivos locais.",
                "Checkout bloqueado",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);

            return false;
        }

        private async Task<string?> EnsureGitRootAsync()
        {
            if (!string.IsNullOrWhiteSpace(_gitRoot) && Directory.Exists(_gitRoot))
            {
                return _gitRoot;
            }

            _gitRoot = await GetGitRootAsync(GetLocalDataDirectory());
            if (_gitRoot is null)
            {
                SetGitStatus("Repositorio Git nao encontrado.");
            }

            return _gitRoot;
        }

        private GitCommitInfo? GetSelectedGitCommit()
        {
            if (_gitCommitListView is null || _gitCommitListView.SelectedItems.Count == 0)
            {
                return null;
            }

            return _gitCommitListView.SelectedItems[0].Tag as GitCommitInfo;
        }

        private void SetGitControlsEnabled(bool enabled)
        {
            var canUse = enabled && !_isRunning && !_isGitRunning;

            if (_gitRefreshButton is not null)
            {
                _gitRefreshButton.Enabled = canUse;
            }

            if (_gitCheckoutMainButton is not null)
            {
                _gitCheckoutMainButton.Enabled = canUse;
            }

            if (_gitCommitListView is not null)
            {
                _gitCommitListView.Enabled = canUse;
            }

            UpdateGitSelectionButtons();
        }

        private void UpdateGitSelectionButtons()
        {
            if (_gitCheckoutButton is null)
            {
                return;
            }

            _gitCheckoutButton.Enabled = !_isRunning
                && !_isGitRunning
                && GetSelectedGitCommit() is not null;
        }

        private void SetGitRepositoryText(string text)
        {
            if (_gitRepositoryTextBox is not null)
            {
                _gitRepositoryTextBox.Text = text;
            }
        }

        private void SetGitDetails(string text)
        {
            if (_gitCommitDetailsTextBox is null)
            {
                return;
            }

            _gitCommitDetailsTextBox.Text = text;
            _gitCommitDetailsTextBox.SelectionStart = 0;
            _gitCommitDetailsTextBox.ScrollToCaret();
        }

        private void SetGitStatus(string text)
        {
            if (_gitStatusLabel is not null)
            {
                _gitStatusLabel.Text = text;
            }
        }

        private static List<GitCommitInfo> ParseGitLog(string output)
        {
            var commits = new List<GitCommitInfo>();
            var records = output.Split('\u001e', StringSplitOptions.RemoveEmptyEntries);

            foreach (var rawRecord in records)
            {
                var record = rawRecord.Trim('\r', '\n');
                if (string.IsNullOrWhiteSpace(record))
                {
                    continue;
                }

                var fields = record.Split('\u001f');
                if (fields.Length < 6)
                {
                    continue;
                }

                commits.Add(new GitCommitInfo(
                    fields[0],
                    fields[1],
                    fields[2],
                    fields[3],
                    fields[4],
                    fields[5]));
            }

            return commits;
        }

        private string CreateReleaseRoot()
        {
            var baseDirectory = FindProjectRoot() ?? AppContext.BaseDirectory;
            return ReleaseLayout.CreateRoot(baseDirectory);
        }

        private static string? FindProjectRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "EasyBuilderRelease.slnx")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            return null;
        }

        private static string GetLocalDataDirectory()
        {
            return FindProjectRoot() ?? AppContext.BaseDirectory;
        }

        private void WriteManifest(string releaseRoot, string logsDirectory, IReadOnlyCollection<ReleaseRunResult> results)
        {
            var manifest = Path.Combine(releaseRoot, "manifesto-release.txt");
            var builder = new StringBuilder();
            builder.AppendLine("COMERCIO FACIL - RELEASE");
            builder.AppendLine($"Gerado em: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            builder.AppendLine($"Pasta: {releaseRoot}");
            builder.AppendLine();
            builder.AppendLine("Itens:");

            foreach (var result in results.OrderBy(result => result.Item.Kind))
            {
                builder.AppendLine($"- {result.Item.Kind.DisplayName()}");
                builder.AppendLine($"  Projeto: {result.Item.ProjectFile}");
                builder.AppendLine($"  Saida: {result.Item.OutputDirectory}");
                builder.AppendLine($"  Log: {result.LogFile}");
                builder.AppendLine($"  Comando: {result.CommandText}");
                builder.AppendLine($"  ExitCode: {result.ExitCode}");
                builder.AppendLine($"  Duracao: {result.Duration.TotalSeconds:F1} s");
                builder.AppendLine($"  Status: {result.Item.Status}");
                builder.AppendLine($"  Detalhe: {result.ErrorMessage}");
            }

            File.WriteAllText(manifest, builder.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(logsDirectory, "manifesto-release.txt"), builder.ToString(), new UTF8Encoding(false));
        }

        private void OpenReleaseFolder(string releaseRoot)
        {
            try
            {
                if (!Directory.Exists(releaseRoot))
                {
                    AppendSummary($"Pasta de release nao encontrada para abrir: {releaseRoot}");
                    return;
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = releaseRoot,
                    UseShellExecute = true
                });

                AppendSummary($"Pasta aberta: {releaseRoot}");
            }
            catch (Exception ex)
            {
                AppendSummary($"Nao foi possivel abrir a pasta do release: {ex.Message}");
            }
        }

        private static async Task<string?> GetGitRootAsync(string startDirectory)
        {
            var result = await RunGitAsync(startDirectory, ["rev-parse", "--show-toplevel"]);
            if (result.ExitCode != 0)
            {
                return null;
            }

            return result.Output
                .Split([Environment.NewLine], StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault()
                ?.Trim();
        }

        private static async Task<GitResult> RunGitAsync(string workingDirectory, IReadOnlyList<string> arguments)
        {
            var output = new StringBuilder();
            var startInfo = new ProcessStartInfo
            {
                FileName = "git",
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            try
            {
                using var process = new Process { StartInfo = startInfo };
                process.Start();

                var standardOutput = process.StandardOutput.ReadToEndAsync();
                var standardError = process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();

                output.Append(await standardOutput);
                output.Append(await standardError);

                return new GitResult(process.ExitCode, output.ToString().Trim());
            }
            catch (Exception ex)
            {
                return new GitResult(-1, ex.Message);
            }
        }

        private sealed record GitResult(int ExitCode, string Output);

        private sealed record GitCommitInfo(
            string FullHash,
            string ShortHash,
            string DateText,
            string Author,
            string Decorations,
            string Subject);
    }
}
