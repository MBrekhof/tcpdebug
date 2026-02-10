namespace TcpDebug;

public sealed class MainForm : Form
{
    private readonly DebugServer _server = new();
    private readonly List<DebugEntry> _entries = [];
    private int _nextIndex = 1;

    private readonly ListView _listView;
    private readonly Button _startButton;
    private readonly Button _stopButton;
    private readonly TextBox _portBox;
    private readonly CheckBox _autoScrollCheck;
    private readonly ToolStripStatusLabel _messageCountLabel;
    private readonly ToolStripStatusLabel _statusLabel;

    public MainForm()
    {
        Text = "tcpdebug";
        Size = new Size(920, 600);
        MinimumSize = new Size(600, 350);
        StartPosition = FormStartPosition.CenterScreen;

        // ── Menu ──
        var menuStrip = new MenuStrip();
        var sessionMenu = new ToolStripMenuItem("&Session");
        sessionMenu.DropDownItems.Add("&Save...", null, OnSave);
        sessionMenu.DropDownItems.Add("&Load...", null, OnLoad);
        sessionMenu.DropDownItems.Add(new ToolStripSeparator());
        sessionMenu.DropDownItems.Add("&Clear", null, OnClear);
        sessionMenu.DropDownItems.Add(new ToolStripSeparator());
        sessionMenu.DropDownItems.Add("E&xit", null, (_, _) => Close());
        menuStrip.Items.Add(sessionMenu);
        MainMenuStrip = menuStrip;
        Controls.Add(menuStrip);

        // ── Toolbar ──
        var toolbar = new Panel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(4) };

        _startButton = new Button { Text = "\u25B6 Start", Location = new Point(5, 7), Size = new Size(80, 26) };
        _startButton.Click += OnStart;

        _stopButton = new Button { Text = "\u25A0 Stop", Location = new Point(90, 7), Size = new Size(80, 26), Enabled = false };
        _stopButton.Click += OnStop;

        var portLabel = new Label { Text = "Port:", Location = new Point(185, 11), AutoSize = true };
        _portBox = new TextBox { Text = "5000", Location = new Point(220, 8), Size = new Size(60, 23) };

        _autoScrollCheck = new CheckBox { Text = "Auto-scroll", Location = new Point(295, 10), AutoSize = true, Checked = true };

        toolbar.Controls.AddRange([_startButton, _stopButton, portLabel, _portBox, _autoScrollCheck]);
        Controls.Add(toolbar);

        // ── Message list ──
        _listView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            Font = new Font("Consolas", 9.5f)
        };
        _listView.Columns.Add("#", 50);
        _listView.Columns.Add("Time", 110);
        _listView.Columns.Add("Source", 140);
        _listView.Columns.Add("Message", 580);
        Controls.Add(_listView);

        // ── Status bar ──
        var statusStrip = new StatusStrip();
        _messageCountLabel = new ToolStripStatusLabel("Messages: 0");
        _statusLabel = new ToolStripStatusLabel("Stopped") { Spring = true, TextAlign = ContentAlignment.MiddleRight };
        statusStrip.Items.AddRange([_messageCountLabel, _statusLabel]);
        Controls.Add(statusStrip);

        // ── Server event ──
        _server.MessageReceived += OnMessageReceived;

        FormClosing += async (_, _) =>
        {
            if (_server.IsRunning)
                await _server.StopAsync();
        };
    }

    private void OnMessageReceived(DebugEntry entry)
    {
        if (InvokeRequired)
        {
            Invoke(() => OnMessageReceived(entry));
            return;
        }

        entry.Index = _nextIndex++;
        _entries.Add(entry);

        var item = new ListViewItem(entry.Index.ToString());
        item.SubItems.Add(entry.TimestampFormatted);
        item.SubItems.Add(entry.SourceIp);
        item.SubItems.Add(entry.Message);
        _listView.Items.Add(item);

        if (_autoScrollCheck.Checked)
            item.EnsureVisible();

        _messageCountLabel.Text = $"Messages: {_entries.Count}";
    }

    private async void OnStart(object? sender, EventArgs e)
    {
        if (!int.TryParse(_portBox.Text, out var port) || port < 1 || port > 65535)
        {
            MessageBox.Show("Enter a valid port (1\u201365535).", "Invalid Port",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            await _server.StartAsync(port);
            _startButton.Enabled = false;
            _stopButton.Enabled = true;
            _portBox.Enabled = false;
            _statusLabel.Text = $"Listening on port {port}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to start: {ex.Message}", "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void OnStop(object? sender, EventArgs e)
    {
        await _server.StopAsync();
        _startButton.Enabled = true;
        _stopButton.Enabled = false;
        _portBox.Enabled = true;
        _statusLabel.Text = "Stopped";
    }

    private void OnSave(object? sender, EventArgs e)
    {
        if (_entries.Count == 0)
        {
            MessageBox.Show("No messages to save.", "Save",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new SaveFileDialog
        {
            Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
            DefaultExt = "txt",
            FileName = $"tcpdebug_{DateTime.Now:yyyyMMdd_HHmmss}.txt"
        };

        if (dlg.ShowDialog() != DialogResult.OK) return;

        using var writer = new StreamWriter(dlg.FileName);
        writer.WriteLine($"tcpdebug session - {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        writer.WriteLine(new string('=', 60));
        foreach (var entry in _entries)
            writer.WriteLine(entry.ToTranscriptLine());

        _statusLabel.Text = $"Saved {_entries.Count} messages to {Path.GetFileName(dlg.FileName)}";
    }

    private void OnLoad(object? sender, EventArgs e)
    {
        using var dlg = new OpenFileDialog
        {
            Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*"
        };

        if (dlg.ShowDialog() != DialogResult.OK) return;

        var lines = File.ReadAllLines(dlg.FileName);

        _entries.Clear();
        _listView.Items.Clear();
        _nextIndex = 1;

        foreach (var line in lines)
        {
            var entry = DebugEntry.FromTranscriptLine(line);
            if (entry is null) continue;

            _entries.Add(entry);
            _nextIndex = entry.Index + 1;

            var item = new ListViewItem(entry.Index.ToString());
            item.SubItems.Add(entry.TimestampFormatted);
            item.SubItems.Add(entry.SourceIp);
            item.SubItems.Add(entry.Message);
            _listView.Items.Add(item);
        }

        _messageCountLabel.Text = $"Messages: {_entries.Count}";
        _statusLabel.Text = $"Loaded {_entries.Count} messages from {Path.GetFileName(dlg.FileName)}";
    }

    private void OnClear(object? sender, EventArgs e)
    {
        if (_entries.Count == 0) return;

        if (MessageBox.Show("Clear all messages?", "Confirm",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        _entries.Clear();
        _listView.Items.Clear();
        _nextIndex = 1;
        _messageCountLabel.Text = "Messages: 0";
    }
}
