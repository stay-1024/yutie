using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

internal sealed class ChatSim : Form
{
    private readonly TextBox _input;
    private readonly string _statePath;

    private ChatSim(string statePath)
    {
        _statePath = statePath;
        Text = "ChatSim 聊天输入窗口";
        StartPosition = FormStartPosition.Manual;
        Location = new Point(0, 0);
        Size = new Size(560, 860);
        BackColor = Color.White;

        Label hint = new Label();
        hint.Text = "模拟聊天软件输入框 · 把光标放在这里，然后点击语贴或按快捷键";
        hint.Dock = DockStyle.Top;
        hint.Height = 34;
        hint.TextAlign = ContentAlignment.MiddleLeft;
        hint.BackColor = Color.FromArgb(232, 242, 238);
        hint.ForeColor = Color.FromArgb(32, 62, 54);
        hint.Padding = new Padding(10, 0, 0, 0);

        _input = new TextBox();
        _input.Multiline = true;
        _input.Dock = DockStyle.Fill;
        _input.ScrollBars = ScrollBars.Vertical;
        _input.AcceptsReturn = true;
        _input.AcceptsTab = true;
        _input.Font = new Font("Microsoft YaHei UI", 14f);
        _input.MaxLength = 0x7FFFFFFE;
        _input.TextChanged += delegate { Persist(); };

        Controls.Add(_input);
        Controls.Add(hint);
        Shown += delegate
        {
            _input.Focus();
            _input.SelectionStart = _input.TextLength;
        };
    }

    private void Persist()
    {
        if (string.IsNullOrEmpty(_statePath)) return;
        try
        {
            string directory = Path.GetDirectoryName(_statePath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(_statePath, _input.Text, new UTF8Encoding(false));
        }
        catch
        {
        }
    }

    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string statePath = null;
        foreach (string arg in args)
        {
            if (arg.StartsWith("--state=", StringComparison.OrdinalIgnoreCase)) statePath = arg.Substring(8);
        }
        Application.Run(new ChatSim(statePath));
    }
}
