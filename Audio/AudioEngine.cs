namespace AudioVisualizer.Audio;

public sealed class AudioEngine : IDisposable
{
    private readonly LoopbackAudioCapture? _loopbackCapture;
    private readonly AudioMeter? _fallbackMeter;

    public float LeftLevel { get; private set; }
    public float RightLevel { get; private set; }
    public float MasterLevel => (LeftLevel + RightLevel) * 0.5f;

    public float[] SpectrumBands { get; }

    public AudioEngine()
    {
        SpectrumBands = new float[24];

        try
        {
            _loopbackCapture = new LoopbackAudioCapture(SpectrumBands.Length);
        }
        catch
        {
            _fallbackMeter = new AudioMeter();
        }
    }

    public void Update()
    {
        if (_loopbackCapture is not null)
        {
            _loopbackCapture.Update();

            LeftLevel = _loopbackCapture.LeftLevel;
            RightLevel = _loopbackCapture.RightLevel;

            var source = _loopbackCapture.SpectrumBands;
            int count = Math.Min(source.Length, SpectrumBands.Length);

            Array.Copy(source, SpectrumBands, count);

            if (count < SpectrumBands.Length)
            {
                Array.Clear(SpectrumBands, count, SpectrumBands.Length - count);
            }

            return;
        }

        if (_fallbackMeter is not null)
        {
            var (left, right) = _fallbackMeter.GetStereoLevels();

            LeftLevel = Math.Clamp(left, 0f, 1f);
            RightLevel = Math.Clamp(right, 0f, 1f);
            Array.Clear(SpectrumBands, 0, SpectrumBands.Length);
        }
    }

    public void Dispose()
    {
        _loopbackCapture?.Dispose();
        _fallbackMeter?.Dispose();
        GC.SuppressFinalize(this);
    }
}