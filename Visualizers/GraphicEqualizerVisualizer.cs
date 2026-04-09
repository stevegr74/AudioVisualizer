using AudioVisualizer.Audio;

namespace AudioVisualizer.Visualizers;
public sealed class GraphicEqualizerVisualizer : IVisualizer
{
    public string Name => "GraphicEqualizer";

    private float[] _bands = Array.Empty<float>();
    private float[] _peakHolds = Array.Empty<float>();

    public void Update(AudioEngine audio)
    {
        EnsureBandCapacity(audio.SpectrumBands.Length);

        for (int i = 0; i < _bands.Length; i++)
        {
            float target = audio.SpectrumBands[i];

            float attack = 0.40f;
            float decay = 0.10f;
            float factor = target > _bands[i] ? attack : decay;

            _bands[i] += (target - _bands[i]) * factor;

            if (_bands[i] > _peakHolds[i])
            {
                _peakHolds[i] = _bands[i];
            }
            else
            {
                _peakHolds[i] = MathF.Max(0f, _peakHolds[i] - 0.010f);
            }
        }
    }

    public void Render(Graphics g, Rectangle bounds)
    {
        if (_bands.Length == 0)
        {
            return;
        }

        int marginX = 40;
        int marginTop = 80;
        int marginBottom = 60;

        var area = new Rectangle(
            bounds.X + marginX,
            bounds.Y + marginTop,
            bounds.Width - (marginX * 2),
            bounds.Height - marginTop - marginBottom);

        using var borderPen = new Pen(Color.FromArgb(60, 60, 60), 2);
        g.DrawRectangle(borderPen, area);

        int bandCount = _bands.Length;
        int gap = 6;
        int bandWidth = Math.Max(4, (area.Width - ((bandCount - 1) * gap)) / bandCount);

        int segmentGap = 3;
        int segmentCount = 18;
        int segmentHeight = Math.Max(2, (area.Height - ((segmentCount - 1) * segmentGap)) / segmentCount);

        for (int i = 0; i < bandCount; i++)
        {
            int x = area.X + i * (bandWidth + gap);
            int litSegments = (int)MathF.Round(_bands[i] * segmentCount);
            int peakSegment = (int)MathF.Round(_peakHolds[i] * (segmentCount - 1));

            for (int s = 0; s < segmentCount; s++)
            {
                int y = area.Bottom - ((s + 1) * segmentHeight) - (s * segmentGap);
                var rect = new Rectangle(x, y, bandWidth, segmentHeight);

                bool lit = s < litSegments;
                float bandPos = s / (float)(segmentCount - 1);

                Color onColor =
                    bandPos < 0.65f ? Color.DeepSkyBlue :
                    bandPos < 0.85f ? Color.Gold :
                    Color.Red;

                Color offColor = Color.FromArgb(20, 20, 20);

                using var brush = new SolidBrush(lit ? onColor : offColor);
                using var pen = new Pen(Color.FromArgb(45, 45, 45));

                g.FillRectangle(brush, rect);
                g.DrawRectangle(pen, rect);
            }

            int peakY = area.Bottom - ((peakSegment + 1) * segmentHeight) - (peakSegment * segmentGap);
            var peakRect = new Rectangle(x, peakY, bandWidth, segmentHeight);

			using var peakBrush = new SolidBrush(Color.FromArgb(230, 230, 230));
            g.FillRectangle(peakBrush, peakRect);
        }

        using var infoFont = new Font("Segoe UI", 9, FontStyle.Regular);
        using var infoBrush = new SolidBrush(Color.FromArgb(190, 190, 190));
        g.DrawString("Real spectrum bands from WASAPI loopback capture", infoFont, infoBrush, area.X, area.Bottom + 10);
    }

    private void EnsureBandCapacity(int count)
    {
        if (_bands.Length == count)
        {
            return;
        }

        _bands = new float[count];
        _peakHolds = new float[count];
    }

    public void Dispose()
    {
    }
}