namespace EasyBuilderRelease;

partial class Form1
{
    private System.ComponentModel.IContainer components = null!;
    private TabControl mainTabs = null!;
    private TabPage gitTab = null!;
    private ListView releaseList = null!;
    private TextBox releaseLog = null!;
    private Button removeReleaseButton = null!;
    private Button restoreReleasesButton = null!;
    private Button runReleaseButton = null!;
    private Button cancelReleaseButton = null!;
    private NumericUpDown releaseTimeout = null!;
    private Label releaseHealth = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            components?.Dispose();
        }

        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        mainTabs = new TabControl { Dock = DockStyle.Fill };
        var releasesTab = new TabPage { Text = "Releases", Padding = new Padding(12) };
        gitTab = new TabPage { Text = "Git" };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        var queuePanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, Margin = new Padding(0, 0, 12, 0) };
        var queueTitle = new Label { AutoSize = true, Text = "Lista de Releases", Font = new Font("Segoe UI", 11F, FontStyle.Bold) };
        var logTitle = new Label { AutoSize = true, Text = "Log da publicação", Font = new Font("Segoe UI", 11F, FontStyle.Bold) };
        var removeMenu = new ContextMenuStrip(components);
        var removeMenuItem = new ToolStripMenuItem("Remover selecionado");
        removeMenuItem.Click += (_, _) => RemoveSelectedItem();
        removeMenu.Opening += (_, eventArgs) => eventArgs.Cancel = !removeReleaseButton.Enabled;
        removeMenu.Items.Add(removeMenuItem);

        releaseList = new ListView
        {
            Name = "releaseList",
            Dock = DockStyle.Fill,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = false,
            ShowItemToolTips = true,
            UseCompatibleStateImageBehavior = false,
            View = View.Details,
            ContextMenuStrip = removeMenu
        };
        releaseList.Columns.Add("Projeto", 300);
        releaseList.Columns.Add("Status", 120);
        releaseList.SelectedIndexChanged += (_, _) => UpdateReleaseButtons();
        releaseList.KeyDown += ReleaseList_KeyDown;

        removeReleaseButton = new Button { Text = "Remover selecionado", Dock = DockStyle.Fill, Enabled = false };
        restoreReleasesButton = new Button { Text = "Restaurar lista", Dock = DockStyle.Fill, Enabled = false };
        runReleaseButton = new Button { Text = "Gerar releases", Dock = DockStyle.Fill, Enabled = false };
        cancelReleaseButton = new Button { Text = "Cancelar", Dock = DockStyle.Fill, Enabled = false };
        removeReleaseButton.Click += (_, _) => RemoveSelectedItem();
        restoreReleasesButton.Click += (_, _) => RestoreReleaseList();
        runReleaseButton.Click += async (_, _) => await ExecuteReleaseAsync();
        cancelReleaseButton.Click += CancelRelease;

        releaseTimeout = new NumericUpDown { Minimum = 1, Maximum = 1440, Value = 60, Width = 72 };
        var timeoutLabel = new Label { Text = "Limite fora do MAUI (min)", AutoSize = true, Margin = new Padding(0, 7, 8, 0) };
        var timeoutPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        timeoutPanel.Controls.AddRange([timeoutLabel, releaseTimeout]);

        releaseHealth = new Label
        {
            AutoEllipsis = true,
            Dock = DockStyle.Fill,
            Text = "Pronto para iniciar.",
            Padding = new Padding(4)
        };
        releaseLog = new TextBox
        {
            Name = "releaseLog",
            AccessibleName = "Log da publicação",
            BackColor = Color.FromArgb(23, 26, 31),
            ForeColor = Color.WhiteSmoke,
            Dock = DockStyle.Fill,
            Font = new Font("Consolas", 10F),
            MaxLength = MaxVisibleLogCharacters,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false
        };

        queuePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        queuePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        queuePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        queuePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
        queuePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
        queuePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
        queuePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 106F));
        queuePanel.Controls.Add(releaseList, 0, 0);
        queuePanel.SetColumnSpan(releaseList, 2);
        queuePanel.Controls.Add(removeReleaseButton, 0, 1);
        queuePanel.Controls.Add(restoreReleasesButton, 1, 1);
        queuePanel.Controls.Add(runReleaseButton, 0, 2);
        queuePanel.Controls.Add(cancelReleaseButton, 1, 2);
        queuePanel.Controls.Add(timeoutPanel, 0, 3);
        queuePanel.SetColumnSpan(timeoutPanel, 2);
        queuePanel.Controls.Add(releaseHealth, 0, 4);
        queuePanel.SetColumnSpan(releaseHealth, 2);

        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 450F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.Controls.Add(queueTitle, 0, 0);
        layout.Controls.Add(logTitle, 1, 0);
        layout.Controls.Add(queuePanel, 0, 1);
        layout.Controls.Add(releaseLog, 1, 1);
        releasesTab.Controls.Add(layout);
        mainTabs.TabPages.AddRange([releasesTab, gitTab]);

        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1240, 700);
        MinimumSize = new Size(880, 460);
        Controls.Add(mainTabs);
        Name = "Form1";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Easy Builder Release";
        WindowState = FormWindowState.Maximized;
        Load += Form1_Load;
    }
}
