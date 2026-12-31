using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class Countdown : Form
{
    private const int WmNonClientHitTest = 0x0084;
    private const int WmNonClientLeftButtonDown = 0x00A1;
    private const int HitCaption = 2;
    private const int ResizeEdge = 7;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr hit, IntPtr position);

    private static readonly Color Background = Color.FromArgb(31, 31, 34);
    private static readonly Color Surface = Color.FromArgb(27, 27, 30);
    private static readonly Color Raised = Color.FromArgb(42, 42, 45);
    private static readonly Color Outline = Color.FromArgb(66, 71, 84);
    private static readonly Color Well = Color.FromArgb(14, 14, 17);
    private static readonly Color Accent = Color.FromArgb(77, 142, 255);
    private static readonly Color AccentInk = Color.FromArgb(8, 24, 52);
    private static readonly Color AccentLight = Color.FromArgb(173, 198, 255);
    private static readonly Color Light = Color.FromArgb(228, 225, 230);
    private static readonly Color Muted = Color.FromArgb(194, 198, 214);
    private static readonly Color Alert = Color.FromArgb(255, 180, 171);
    private static readonly TimeSpan Maximum = new TimeSpan(99, 59, 59);

    private readonly Button display;
    private readonly TextBox editor;
    private readonly Button startPause;
    private readonly Label title;
    private readonly Panel progress;
    private readonly Button[] presetButtons = new Button[4];
    private readonly ToolTip tips = new ToolTip();
    private readonly Timer tick = new Timer { Interval = 50 };
    private Font timeFont;
    private string editInitialText;
    private TimeSpan remaining = TimeSpan.FromMinutes(5);
    private TimeSpan duration = TimeSpan.FromMinutes(5);
    private TimeSpan? selectedPreset = TimeSpan.FromMinutes(5);
    private DateTimeOffset? deadline;
    private bool expired;

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Countdown());
    }

    private Countdown()
    {
        Text = "倒數計時器";
        Font = new Font("Microsoft JhengHei UI", 9.5f);
        BackColor = Background;
        ForeColor = Light;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(390, 270);
        MinimumSize = SizeFromClientSize(new Size(308, 214));
        Padding = new Padding(ResizeEdge);
        DoubleBuffered = true;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(6, 0, 6, 6),
            ColumnCount = 1,
            RowCount = 7
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 66));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 15));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 18));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 16));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        Controls.Add(layout);

        var header = MakeRow(3);
        header.ColumnStyles[0] = new ColumnStyle(SizeType.Percent, 100);
        header.ColumnStyles[1] = new ColumnStyle(SizeType.Absolute, 64);
        header.ColumnStyles[2] = new ColumnStyle(SizeType.Absolute, 33);
        title = new Label
        {
            Text = "◷   倒數計時器",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(3, 0, 0, 0)
        };
        title.MouseDown += DragTitle;
        header.MouseDown += DragTitle;
        var pin = new CheckBox
        {
            Text = "✓ 置頂",
            Appearance = Appearance.Button,
            AccessibleName = "置頂",
            Checked = true,
            Dock = DockStyle.Fill,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(2),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Raised,
            ForeColor = AccentLight,
            Cursor = Cursors.Hand
        };
        pin.FlatAppearance.BorderColor = Outline;
        pin.FlatAppearance.CheckedBackColor = Raised;
        pin.CheckedChanged += delegate
        {
            TopMost = pin.Checked;
            pin.Text = pin.Checked ? "✓ 置頂" : "置頂";
            pin.ForeColor = pin.Checked ? AccentLight : Muted;
            pin.BackColor = pin.Checked ? Raised : Background;
        };
        Button close = MakeButton("×", Background, Muted);
        close.AccessibleName = "關閉";
        close.Click += delegate { Close(); };
        tips.SetToolTip(pin, "顯示於其他視窗上方");
        tips.SetToolTip(close, "關閉");
        header.Controls.Add(title, 0, 0);
        header.Controls.Add(pin, 1, 0);
        header.Controls.Add(close, 2, 0);
        layout.Controls.Add(header, 0, 0);

        var timeArea = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        display = MakeButton("", Background, Light);
        display.Margin = Padding.Empty;
        ((TimerButton)display).DrawEditMark = true;
        display.AccessibleName = "剩餘時間，按一下編輯";
        display.Click += delegate { BeginEdit(); };
        tips.SetToolTip(display, "點數字輸入分鐘或 時:分:秒");

        editor = new TextBox
        {
            Visible = false,
            TextAlign = HorizontalAlignment.Center,
            BackColor = Well,
            ForeColor = Light,
            BorderStyle = BorderStyle.FixedSingle,
            AccessibleName = "輸入分鐘或時分秒",
            MaxLength = 8
        };
        editor.KeyDown += EditKeyDown;
        editor.Leave += delegate { FinishEdit(false); };
        timeArea.Controls.Add(display);
        timeArea.Controls.Add(editor);
        timeArea.Resize += delegate { ResizeTime(timeArea); };
        layout.Controls.Add(timeArea, 0, 1);
        progress = new Panel { Dock = DockStyle.Fill, Margin = new Padding(3, 1, 3, 9) };
        progress.Paint += PaintProgress;
        progress.Resize += delegate { progress.Invalidate(); };
        layout.Controls.Add(progress, 0, 2);

        var presets = MakeRow(4);
        int[] minutes = { 1, 5, 10, 25 };
        for (int column = 0; column < minutes.Length; column++)
        {
            int value = minutes[column];
            Button preset = MakeButton(value + " 分", Surface, Muted);
            preset.Click += delegate { SetTime(TimeSpan.FromMinutes(value)); };
            preset.Tag = TimeSpan.FromMinutes(value);
            presetButtons[column] = preset;
            presets.Controls.Add(preset, column, 0);
        }
        layout.Controls.Add(presets, 0, 4);

        var actions = MakeRow(2);
        actions.ColumnStyles[0] = new ColumnStyle(SizeType.Percent, 100);
        actions.ColumnStyles[1] = new ColumnStyle(SizeType.Absolute, 77);
        startPause = MakeButton("開始", Accent, AccentInk);
        startPause.Click += delegate { Toggle(); };
        actions.Controls.Add(startPause, 0, 0);
        Button add = MakeButton("+1 分", Surface, Light);
        add.Click += delegate { AddMinute(); };
        actions.Controls.Add(add, 1, 0);
        layout.Controls.Add(actions, 0, 6);

        tick.Tick += delegate { UpdateRemaining(); };
        Shown += delegate { ResizeTime(timeArea); startPause.Focus(); };
        RefreshDisplay();
    }

    private void PaintProgress(object sender, PaintEventArgs e)
    {
        Rectangle track = progress.ClientRectangle;
        using (var brush = new SolidBrush(Well))
            e.Graphics.FillRectangle(brush, track);
        double fraction = Math.Min(1.0, remaining.TotalSeconds / duration.TotalSeconds);
        track.Width = (int)Math.Round(track.Width * fraction);
        using (var brush = new SolidBrush(Accent))
            e.Graphics.FillRectangle(brush, track);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (GraphicsPath border = RoundedRectangle(new Rectangle(0, 0,
            ClientSize.Width - 1, ClientSize.Height - 1), 12))
        using (var pen = new Pen(Outline))
        {
            e.Graphics.DrawPath(pen, border);
            int x = ClientSize.Width - 4;
            int y = ClientSize.Height - 4;
            e.Graphics.DrawLine(pen, x - 7, y, x, y - 7);
            e.Graphics.DrawLine(pen, x - 3, y, x, y - 3);
        }
    }

    private static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        int diameter = Math.Max(1, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    private void DragTitle(object sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            ReleaseCapture();
            SendMessage(Handle, WmNonClientLeftButtonDown, (IntPtr)HitCaption, IntPtr.Zero);
        }
    }

    protected override void WndProc(ref Message message)
    {
        base.WndProc(ref message);
        if (message.Msg != WmNonClientHitTest || message.Result != (IntPtr)1)
            return;

        long position = message.LParam.ToInt64();
        Point client = PointToClient(new Point(unchecked((short)position),
            unchecked((short)(position >> 16))));
        bool left = client.X < ResizeEdge;
        bool right = client.X >= ClientSize.Width - ResizeEdge;
        bool top = client.Y < ResizeEdge;
        bool bottom = client.Y >= ClientSize.Height - ResizeEdge;
        if (top)
            message.Result = (IntPtr)(left ? 13 : right ? 14 : 12);
        else if (bottom)
            message.Result = (IntPtr)(left ? 16 : right ? 17 : 15);
        else if (left || right)
            message.Result = (IntPtr)(left ? 10 : 11);
    }

    private static TableLayoutPanel MakeRow(int columns)
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            ColumnCount = columns,
            RowCount = 1
        };
        for (int i = 0; i < columns; i++)
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
        row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        return row;
    }

    private static Button MakeButton(string label, Color background, Color foreground)
    {
        var button = new TimerButton
        {
            Text = label,
            Dock = DockStyle.Fill,
            Margin = new Padding(3, 4, 3, 4),
            FlatStyle = FlatStyle.Flat,
            BackColor = background,
            ForeColor = foreground,
            UseVisualStyleBackColor = false,
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private sealed class TimerButton : Button
    {
        public bool DrawEditMark { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Rectangle bounds = new Rectangle(1, 1, Width - 3, Height - 3);
            if (bounds.Width < 1 || bounds.Height < 1)
                return;

            bool hovered = ClientRectangle.Contains(PointToClient(MousePosition));
            Color surface = Enabled ? (hovered ? ControlPaint.Light(BackColor, 0.10f) : BackColor) : Raised;
            e.Graphics.Clear(Parent.BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath shape = RoundedRectangle(bounds, DrawEditMark ? 10 : 7))
            using (var fill = new SolidBrush(surface))
            using (var border = new Pen(Focused || ForeColor == AccentLight ? AccentLight : Outline))
            {
                e.Graphics.FillPath(fill, shape);
                if (Focused || BackColor == Surface || ForeColor == AccentLight)
                    e.Graphics.DrawPath(border, shape);
            }

            TextRenderer.DrawText(e.Graphics, Text, Font, bounds, Enabled ? ForeColor : Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if (DrawEditMark)
            {
                int textWidth = TextRenderer.MeasureText(Text, Font, Size.Empty,
                    TextFormatFlags.NoPadding).Width;
                int x = Math.Min(Width - 12, (Width + textWidth) / 2 + 14);
                int y = Height / 2;
                using (var pen = new Pen(Outline, 2))
                {
                    e.Graphics.DrawLine(pen, x - 5, y + 5, x + 3, y - 3);
                    e.Graphics.DrawLine(pen, x + 2, y - 4, x + 4, y - 2);
                }
            }
        }
    }

    private void ResizeTime(Panel area)
    {
        float size = Math.Max(10f, Math.Min((area.ClientSize.Width - 48) / 5.15f,
            area.ClientSize.Height * 0.59f));
        if (timeFont == null || Math.Abs(timeFont.Size - size) > 0.5f)
        {
            Font previous = timeFont;
            timeFont = new Font("Consolas", size, FontStyle.Bold, GraphicsUnit.Pixel);
            display.Font = timeFont;
            editor.Font = timeFont;
            if (previous != null)
                previous.Dispose();
        }
        editor.Width = Math.Max(1, area.ClientSize.Width - 4);
        editor.Location = new Point(2, Math.Max(0, (area.ClientSize.Height - editor.Height) / 2));
    }

    private void BeginEdit()
    {
        UpdateRemaining();
        editInitialText = display.Text;
        editor.Text = editInitialText;
        editor.ForeColor = Light;
        editor.Show();
        editor.BringToFront();
        editor.Focus();
        editor.SelectAll();
    }

    private void EditKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            FinishEdit(true);
        }
        else if (e.KeyCode == Keys.Escape)
        {
            e.SuppressKeyPress = true;
            editor.Hide();
            display.Focus();
        }
    }

    private void FinishEdit(bool keepInvalid)
    {
        if (!editor.Visible)
            return;

        bool changed = !string.Equals(editor.Text.Trim(), editInitialText, StringComparison.Ordinal);
        TimeSpan duration = TimeSpan.Zero;
        bool valid = !changed || TryDuration(editor.Text, out duration);
        if (!valid && keepInvalid)
        {
            editor.ForeColor = Alert;
            editor.SelectAll();
            tips.Show("請輸入分鐘、分:秒或時:分:秒（最長 99:59:59）",
                editor, 0, editor.Height, 2500);
            return;
        }

        editor.Hide();
        if (valid && changed)
            SetTime(duration);
        if (keepInvalid)
            display.Focus();
    }

    private static bool TryDuration(string input, out TimeSpan duration)
    {
        duration = TimeSpan.Zero;
        string[] parts = input.Trim().Split(':');
        if (parts.Length > 3)
            return false;

        long seconds = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            int part;
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out part) ||
                (i > 0 && part > 59))
                return false;
            seconds = seconds * 60 + part;
        }
        if (parts.Length == 1)
            seconds *= 60;
        if (seconds == 0 || seconds > Maximum.TotalSeconds)
            return false;
        duration = TimeSpan.FromSeconds(seconds);
        return true;
    }

    private void SetTime(TimeSpan duration)
    {
        remaining = duration;
        this.duration = duration;
        selectedPreset = duration;
        expired = false;
        if (deadline.HasValue)
            deadline = DateTimeOffset.UtcNow + remaining;
        RefreshDisplay();
    }

    private void AddMinute()
    {
        UpdateRemaining();
        TimeSpan previousDuration = duration;
        bool wasExpired = expired;
        remaining = TimeSpan.FromTicks(Math.Min(Maximum.Ticks,
            remaining.Ticks + TimeSpan.TicksPerMinute));
        duration = !wasExpired && previousDuration > remaining ? previousDuration : remaining;
        selectedPreset = null;
        expired = false;
        if (deadline.HasValue)
            deadline = DateTimeOffset.UtcNow + remaining;
        RefreshDisplay();
    }

    private void Toggle()
    {
        if (deadline.HasValue)
        {
            UpdateRemaining();
            deadline = null;
            tick.Stop();
        }
        else if (remaining > TimeSpan.Zero)
        {
            deadline = DateTimeOffset.UtcNow + remaining;
            tick.Start();
        }
        RefreshDisplay();
    }

    private void UpdateRemaining()
    {
        if (!deadline.HasValue)
            return;

        remaining = deadline.Value - DateTimeOffset.UtcNow;
        if (remaining <= TimeSpan.Zero)
        {
            remaining = TimeSpan.Zero;
            deadline = null;
            expired = true;
            tick.Stop();
            SystemSounds.Exclamation.Play();
        }
        RefreshDisplay();
    }

    private void RefreshDisplay()
    {
        int seconds = (int)Math.Ceiling(remaining.TotalSeconds);
        display.Text = string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}",
            seconds / 3600, seconds / 60 % 60, seconds % 60);
        display.ForeColor = expired ? Alert : Light;
        startPause.Text = deadline.HasValue ? "Ⅱ  暫停" : "▶  開始";
        startPause.AccessibleName = deadline.HasValue ? "暫停" : "開始";
        startPause.Enabled = remaining > TimeSpan.Zero;
        foreach (Button preset in presetButtons)
        {
            bool selected = !expired && (TimeSpan)preset.Tag == selectedPreset;
            preset.ForeColor = selected ? AccentLight : Muted;
            preset.BackColor = selected ? Raised : Surface;
        }
        progress.Invalidate();
        title.Text = expired ? "◷   時間到" : "◷   倒數計時器";
        title.ForeColor = expired ? Alert : Light;
        Text = expired ? "倒數計時器 · 時間到" : "倒數計時器";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            tick.Dispose();
            tips.Dispose();
            if (timeFont != null)
                timeFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
