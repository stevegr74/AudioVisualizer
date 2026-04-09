using System.Drawing.Drawing2D;

namespace AudioVisualizer;

public sealed class MainForm : Form
{
    private readonly System.Windows.Forms.Timer _timer;
    private readonly AudioEngine _audioEngine;

    private readonly Dictionary<VisualizerType, IVisualizer> _visualizers;
    private readonly Dictionary<VisualizerType, Rectangle> _selectorHitBoxes = new();

    private VisualizerType _currentVisualizerType = VisualizerType.AudioMeter;

    private bool _isFullscreen;
    private Rectangle _windowedBounds;
    private FormBorderStyle _windowedBorderStyle;
    private bool _windowedTopMost;

    public MainForm()
    {
        Text = "Audio Visualizer";
        ClientSize = new Size(1100, 600);
        DoubleBuffered = true;
        BackColor = Color.Black;
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;

        _audioEngine = new AudioEngine();

        _visualizers = new Dictionary<VisualizerType, IVisualizer>
        {
            { VisualizerType.AudioMeter, new AudioMeterVisualizer() },
            { VisualizerType.GraphicEqualizer, new GraphicEqualizerVisualizer() }
        };

        _timer = new System.Windows.Forms.Timer
        {
            Interval = 16
        };
        _timer.Tick += OnTick;
        _timer.Start();

        KeyDown += OnKeyDown;
        MouseDown += OnMouseDown;
        MouseDoubleClick += OnMouseDoubleClick;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();

            foreach (var visualizer in _visualizers.Values)
            {
                visualizer.Dispose();
            }

            _audioEngine.Dispose();
        }

        base.Dispose(disposing);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _audioEngine.Update();

        if (_visualizers.TryGetValue(_currentVisualizerType, out var visualizer))
        {
            visualizer.Update(_audioEngine);
        }

        Invalidate();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.D1:
                _currentVisualizerType = VisualizerType.AudioMeter;
                break;

            case Keys.D2:
                _currentVisualizerType = VisualizerType.GraphicEqualizer;
                break;

            case Keys.Tab:
                CycleVisualizer();
                break;

            case Keys.F11:
                ToggleFullscreen();
                break;

            case Keys.Escape:
                if (_isFullscreen)
                {
                    ToggleFullscreen();
                }
                break;
        }
    }

    private void OnMouseDown(object? sender, MouseEventArgs e)
    {
        foreach (var pair in _selectorHitBoxes)
        {
            if (pair.Value.Contains(e.Location))
            {
                _currentVisualizerType = pair.Key;
                Invalidate();
                return;
            }
        }
    }

    private void OnMouseDoubleClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            ToggleFullscreen();
        }
    }

    private void CycleVisualizer()
    {
        var values = Enum.GetValues<VisualizerType>();
        int index = Array.IndexOf(values, _currentVisualizerType);
        index = (index + 1) % values.Length;
        _currentVisualizerType = values[index];
    }

    private void ToggleFullscreen()
    {
        if (!_isFullscreen)
        {
            _windowedBounds = Bounds;
            _windowedBorderStyle = FormBorderStyle;
            _windowedTopMost = TopMost;

            _isFullscreen = true;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Normal;
            Bounds = Screen.FromControl(this).Bounds;
            TopMost = true;
        }
        else
        {
            _isFullscreen = false;
            TopMost = _windowedTopMost;
            FormBorderStyle = _windowedBorderStyle;
            WindowState = FormWindowState.Normal;
            Bounds = _windowedBounds;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Color.Black);

        if (_visualizers.TryGetValue(_currentVisualizerType, out var visualizer))
        {
            visualizer.Render(e.Graphics, ClientRectangle);
        }

        DrawOverlay(e.Graphics);
    }

    private void DrawOverlay(Graphics g)
    {
        using var titleFont = new Font("Segoe UI", 11, FontStyle.Bold);
        using var infoFont = new Font("Segoe UI", 9, FontStyle.Regular);
        using var buttonFont = new Font("Segoe UI", 9, FontStyle.Bold);

        using var textBrush = new SolidBrush(Color.White);
        using var dimBrush = new SolidBrush(Color.FromArgb(180, 180, 180));

        g.DrawString($"Visualizer: {_visualizers[_currentVisualizerType].Name}", titleFont, textBrush, 16, 12);
        g.DrawString("1 / 2 switch visualizers   •   Click selector   •   Tab cycles   •   F11 fullscreen   •   Esc exits fullscreen",
            infoFont, dimBrush, 16, 36);

        DrawVisualizerSelector(g, buttonFont);
    }

    private void DrawVisualizerSelector(Graphics g, Font font)
    {
        _selectorHitBoxes.Clear();

        const int top = 12;
        const int rightPadding = 24;
        const int buttonHeight = 30;
        const int innerPaddingX = 14;
        const int gap = 10;

        int x = ClientSize.Width - rightPadding;

        var ordered = Enum.GetValues<VisualizerType>();
        Array.Reverse(ordered);

        foreach (var type in ordered)
        {
            string label = type switch
            {
                VisualizerType.AudioMeter => "1  AudioMeter",
                VisualizerType.GraphicEqualizer => "2  GraphicEqualizer",
                _ => type.ToString()
            };

            var textSize = TextRenderer.MeasureText(
                label + "  ",
                font,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            int width = textSize.Width + (innerPaddingX * 2);

            x -= width;

            var rect = new Rectangle(x, top, width, buttonHeight);
            _selectorHitBoxes[type] = rect;

            bool selected = type == _currentVisualizerType;

            using var fillBrush = new SolidBrush(selected
                ? Color.FromArgb(40, 120, 215)
                : Color.FromArgb(28, 28, 28));

            using var borderPen = new Pen(selected
                ? Color.FromArgb(90, 160, 255)
                : Color.FromArgb(70, 70, 70));

            Color textColor = selected
                ? Color.White
                : Color.FromArgb(210, 210, 210);

            g.FillRectangle(fillBrush, rect);
            g.DrawRectangle(borderPen, rect);

            TextRenderer.DrawText(
                g,
                label,
                font,
                rect,
                textColor,
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine |
                TextFormatFlags.NoPadding);

            x -= gap;
        }
    }
}