using AudioVisualizer.Audio;

namespace AudioVisualizer.Visualizers;

public sealed class AudioMeterVisualizer : IVisualizer
{
    public string Name => "AudioMeter";

    private float _leftDisplay;
    private float _rightDisplay;

    public void Update(AudioEngine audio)
    {
        _leftDisplay = Smooth(_leftDisplay, audio.LeftLevel, attack: 0.45f, decay: 0.12f);
        _rightDisplay = Smooth(_rightDisplay, audio.RightLevel, attack: 0.45f, decay: 0.12f);
    }

    public void Render(Graphics g, Rectangle bounds)
    {
        var padding = 40;
        var gap = 40;
        var meterWidth = (bounds.Width - padding * 2 - gap) / 2;
        var meterHeight = bounds.Height - 120;

        var leftRect = new Rectangle(padding, 70, meterWidth, meterHeight);
        var rightRect = new Rectangle(padding + meterWidth + gap, 70, meterWidth, meterHeight);

        DrawLedMeter(g, leftRect, _leftDisplay, "L");
        DrawLedMeter(g, rightRect, _rightDisplay, "R");
    }

    private static float Smooth(float current, float target, float attack, float decay)
    {
        var factor = target > current ? attack : decay;
        return current + (target - current) * factor;
    }

    private static void DrawLedMeter(Graphics g, Rectangle bounds, float level, string label)
    {
        const int ledCount = 24;
        const int ledGap = 4;

        level = Math.Clamp(level, 0f, 1f);

        using var borderPen = new Pen(Color.FromArgb(70, 70, 70), 2);
        using var labelBrush = new SolidBrush(Color.White);
        using var labelFont = new Font("Segoe UI", 14, FontStyle.Bold);

        g.DrawRectangle(borderPen, bounds);
        g.DrawString(label, labelFont, labelBrush, bounds.X + 8, bounds.Y + 8);

        var topPadding = 40;
        var inner = new Rectangle(
            bounds.X + 20,
            bounds.Y + topPadding,
            bounds.Width - 40,
            bounds.Height - topPadding - 20);

        var ledHeight = (inner.Height - (ledCount - 1) * ledGap) / ledCount;
        var litCount = (int)MathF.Round(level * ledCount);

        for (int i = 0; i < ledCount; i++)
        {
            var indexFromBottom = i;
            var ledY = inner.Bottom - ((indexFromBottom + 1) * ledHeight) - (indexFromBottom * ledGap);
            var ledRect = new Rectangle(inner.X, ledY, inner.Width, ledHeight);

            bool isLit = i < litCount;
            var band = (float)i / (ledCount - 1);

            Color onColor =
                band < 0.65f ? Color.Lime :
                band < 0.85f ? Color.Gold :
                Color.Red;

            Color offColor = Color.FromArgb(28, 28, 28);

            using var brush = new SolidBrush(isLit ? onColor : offColor);
            using var pen = new Pen(Color.FromArgb(50, 50, 50));

            g.FillRectangle(brush, ledRect);
            g.DrawRectangle(pen, ledRect);
        }

        using var valueFont = new Font("Consolas", 12, FontStyle.Bold);
        using var valueBrush = new SolidBrush(Color.White);
        g.DrawString($"{level:0.00}", valueFont, valueBrush, bounds.Right - 75, bounds.Y + 10);
    }

    public void Dispose()
    {
    }
}