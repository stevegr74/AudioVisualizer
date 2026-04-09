using System.Buffers;
using System.Numerics;
using System.Runtime.InteropServices;

namespace AudioVisualizer.Audio;

public sealed class LoopbackAudioCapture : IDisposable
{
    private const int FftSize = 2048;
    private const int SampleRingSize = 16384;

    private readonly int _bandCount;

    private IMMDeviceEnumerator? _deviceEnumerator;
    private IMMDevice? _device;
    private IAudioClient? _audioClient;
    private IAudioCaptureClient? _captureClient;

    private IntPtr _mixFormatPtr;
    private WaveFormatInfo _formatInfo;

    private readonly float[] _spectrumBands;
    private readonly float[] _monoRing = new float[SampleRingSize];
    private int _monoWriteIndex;
    private int _monoCount;
    private float _spectrumReference = 0.08f;
    private readonly float[] _rawBands;

    private readonly float[] _fftInput = new float[FftSize];
    private readonly Complex[] _fftBuffer = new Complex[FftSize];
    private readonly float[] _window = new float[FftSize];

    public float LeftLevel { get; private set; }
    public float RightLevel { get; private set; }

    public float[] SpectrumBands => _spectrumBands;

    public LoopbackAudioCapture(int bandCount)
    {
        _bandCount = bandCount;
        _rawBands = new float[_bandCount];
        _spectrumBands = new float[_bandCount];

        BuildWindow();
        Initialize();
    }

    public void Update()
    {
        if (_captureClient is null)
        {
            Decay();
            return;
        }

        bool gotAudio = false;
        float leftPeak = 0f;
        float rightPeak = 0f;

        while (true)
        {
            int hr = _captureClient.GetNextPacketSize(out uint packetFrames);
            Marshal.ThrowExceptionForHR(hr);

            if (packetFrames == 0)
            {
                break;
            }

            hr = _captureClient.GetBuffer(
                out IntPtr data,
                out uint framesAvailable,
                out AudioClientBufferFlags flags,
                out _,
                out _);

            Marshal.ThrowExceptionForHR(hr);

            try
            {
                gotAudio = true;
                ProcessPacket(data, framesAvailable, flags, ref leftPeak, ref rightPeak);
            }
            finally
            {
                _captureClient.ReleaseBuffer(framesAvailable);
            }
        }

        if (gotAudio)
        {
            LeftLevel = Math.Clamp(leftPeak, 0f, 1f);
            RightLevel = Math.Clamp(rightPeak, 0f, 1f);
        }
        else
        {
            Decay();
        }

        UpdateSpectrum();
    }

    private void Initialize()
    {
        var enumeratorClsid = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        object enumeratorObject = Activator.CreateInstance(Type.GetTypeFromCLSID(enumeratorClsid)!)!;
        _deviceEnumerator = (IMMDeviceEnumerator)enumeratorObject;

        Marshal.ThrowExceptionForHR(
            _deviceEnumerator.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out _device));

        var audioClientGuid = typeof(IAudioClient).GUID;
        Marshal.ThrowExceptionForHR(
            _device!.Activate(ref audioClientGuid, CLSCTX.CLSCTX_ALL, IntPtr.Zero, out object audioClientObject));

        _audioClient = (IAudioClient)audioClientObject;

        Marshal.ThrowExceptionForHR(_audioClient.GetMixFormat(out _mixFormatPtr));
        _formatInfo = ReadWaveFormat(_mixFormatPtr);

        long bufferDuration = 200000; // 20 ms in 100-ns units

        Marshal.ThrowExceptionForHR(_audioClient.Initialize(
            AudioClientShareMode.Shared,
            AudioClientStreamFlags.Loopback,
            bufferDuration,
            0,
            _mixFormatPtr,
            IntPtr.Zero));

        var captureClientGuid = typeof(IAudioCaptureClient).GUID;
        Marshal.ThrowExceptionForHR(_audioClient.GetService(ref captureClientGuid, out object captureClientObject));
        _captureClient = (IAudioCaptureClient)captureClientObject;

        Marshal.ThrowExceptionForHR(_audioClient.Start());
    }

    private void ProcessPacket(IntPtr data, uint frames, AudioClientBufferFlags flags, ref float leftPeak, ref float rightPeak)
    {
        bool silent = (flags & AudioClientBufferFlags.Silent) != 0;

        int channels = Math.Max(1, _formatInfo.Channels);
        int sampleCount = checked((int)(frames * (uint)channels));

        if (silent || data == IntPtr.Zero)
        {
            for (int frame = 0; frame < frames; frame++)
            {
                AppendMonoSample(0f);
            }

            return;
        }

        if (_formatInfo.IsFloat && _formatInfo.BitsPerSample == 32)
        {
            float[] buffer = ArrayPool<float>.Shared.Rent(sampleCount);

            try
            {
                Marshal.Copy(data, buffer, 0, sampleCount);

                int index = 0;
                for (int frame = 0; frame < frames; frame++)
                {
                    float left = buffer[index];
                    float right = channels > 1 ? buffer[index + 1] : left;

                    leftPeak = MathF.Max(leftPeak, MathF.Abs(left));
                    rightPeak = MathF.Max(rightPeak, MathF.Abs(right));

                    AppendMonoSample((left + right) * 0.5f);
                    index += channels;
                }
            }
            finally
            {
                ArrayPool<float>.Shared.Return(buffer);
            }

            return;
        }

        if (!_formatInfo.IsFloat && _formatInfo.BitsPerSample == 16)
        {
            short[] buffer = ArrayPool<short>.Shared.Rent(sampleCount);

            try
            {
                Marshal.Copy(data, buffer, 0, sampleCount);

                int index = 0;
                for (int frame = 0; frame < frames; frame++)
                {
                    float left = buffer[index] / 32768f;
                    float right = channels > 1 ? buffer[index + 1] / 32768f : left;

                    leftPeak = MathF.Max(leftPeak, MathF.Abs(left));
                    rightPeak = MathF.Max(rightPeak, MathF.Abs(right));

                    AppendMonoSample((left + right) * 0.5f);
                    index += channels;
                }
            }
            finally
            {
                ArrayPool<short>.Shared.Return(buffer);
            }

            return;
        }

        if (!_formatInfo.IsFloat && _formatInfo.BitsPerSample == 32)
        {
            int[] buffer = ArrayPool<int>.Shared.Rent(sampleCount);

            try
            {
                Marshal.Copy(data, buffer, 0, sampleCount);

                int index = 0;
                for (int frame = 0; frame < frames; frame++)
                {
                    float left = buffer[index] / 2147483648f;
                    float right = channels > 1 ? buffer[index + 1] / 2147483648f : left;

                    leftPeak = MathF.Max(leftPeak, MathF.Abs(left));
                    rightPeak = MathF.Max(rightPeak, MathF.Abs(right));

                    AppendMonoSample((left + right) * 0.5f);
                    index += channels;
                }
            }
            finally
            {
                ArrayPool<int>.Shared.Return(buffer);
            }

            return;
        }

        for (int frame = 0; frame < frames; frame++)
        {
            AppendMonoSample(0f);
        }
    }

    private void AppendMonoSample(float sample)
    {
        _monoRing[_monoWriteIndex] = sample;
        _monoWriteIndex = (_monoWriteIndex + 1) % _monoRing.Length;

        if (_monoCount < _monoRing.Length)
        {
            _monoCount++;
        }
    }

    private void UpdateSpectrum()
    {
        if (_monoCount < FftSize)
        {
            Array.Clear(_spectrumBands, 0, _spectrumBands.Length);
            return;
        }

        CopyLatestSamples(_fftInput);

        // Remove DC bias
        float mean = 0f;
        for (int i = 0; i < FftSize; i++)
        {
            mean += _fftInput[i];
        }
        mean /= FftSize;

        for (int i = 0; i < FftSize; i++)
        {
            float sample = (_fftInput[i] - mean) * _window[i];
            _fftBuffer[i] = new Complex(sample, 0d);
        }

        FftUtility.Forward(_fftBuffer);

        float sampleRate = _formatInfo.SampleRate;
        float nyquist = sampleRate * 0.5f;
        float minFrequency = 20f;
        float maxFrequency = MathF.Min(18000f, nyquist);

        float totalEnergy = 0f;
        Array.Clear(_rawBands, 0, _rawBands.Length);        

        for (int band = 0; band < _bandCount; band++)
        {
            float startFreq = minFrequency * MathF.Pow(maxFrequency / minFrequency, band / (float)_bandCount);
            float endFreq = minFrequency * MathF.Pow(maxFrequency / minFrequency, (band + 1) / (float)_bandCount);

            int startBin = Math.Max(1, (int)(startFreq / sampleRate * FftSize));
            int endBin = Math.Max(startBin + 1, (int)(endFreq / sampleRate * FftSize));
            endBin = Math.Min(endBin, (FftSize / 2) - 1);

            float sum = 0f;
            int count = 0;

            for (int bin = startBin; bin <= endBin; bin++)
            {
                // Normalize by FFT size so magnitudes stay in a sane range
                float magnitude = (float)(_fftBuffer[bin].Magnitude / FftSize);

                // Power / energy is more stable than max-bin magnitude
                float power = magnitude * magnitude;
                sum += power;
                count++;
            }

            float rms = count > 0 ? MathF.Sqrt(sum / count) : 0f;

            // Slight tilt so highs are not visually starved
            float bandPosition = band / (float)(_bandCount - 1);
            float tilt = 0.95f + (bandPosition * 0.35f);
            rms *= tilt;

            _rawBands[band] = rms;
            totalEnergy += rms;
        }

        float averageEnergy = totalEnergy / _bandCount;

        // Adaptive reference so the display breathes instead of pinning
        float referenceTarget = MathF.Max(averageEnergy * 2.8f, 0.015f);
        _spectrumReference += (referenceTarget - _spectrumReference) * 0.08f;

        for (int band = 0; band < _bandCount; band++)
        {
            float normalized = _rawBands[band] / _spectrumReference;

            // Gentle curve
            normalized = MathF.Sqrt(Math.Clamp(normalized, 0f, 1.2f));

            // Noise gate
            if (normalized < 0.06f)
            {
                normalized = 0f;
            }

            normalized = Math.Clamp(normalized, 0f, 1f);

            float attack = 0.22f;
            float decay = 0.07f;
            float factor = normalized > _spectrumBands[band] ? attack : decay;

            _spectrumBands[band] += (normalized - _spectrumBands[band]) * factor;
        }
    }

    private void CopyLatestSamples(float[] destination)
    {
        int start = (_monoWriteIndex - destination.Length + _monoRing.Length) % _monoRing.Length;

        for (int i = 0; i < destination.Length; i++)
        {
            destination[i] = _monoRing[(start + i) % _monoRing.Length];
        }
    }

    private void BuildWindow()
    {
        for (int i = 0; i < _window.Length; i++)
        {
            _window[i] = 0.5f * (1f - MathF.Cos((2f * MathF.PI * i) / (_window.Length - 1)));
        }
    }

    private void Decay()
    {
        LeftLevel *= 0.92f;
        RightLevel *= 0.92f;

        for (int i = 0; i < _spectrumBands.Length; i++)
        {
            _spectrumBands[i] *= 0.90f;
        }
    }

    private static WaveFormatInfo ReadWaveFormat(IntPtr ptr)
    {
        var waveFormat = Marshal.PtrToStructure<WAVEFORMATEX>(ptr);

        bool isFloat = false;
        ushort bitsPerSample = waveFormat.wBitsPerSample;

        if (waveFormat.wFormatTag == 0x0003)
        {
            isFloat = true;
        }
        else if (waveFormat.wFormatTag == 0xFFFE)
        {
            var extensible = Marshal.PtrToStructure<WAVEFORMATEXTENSIBLE>(ptr);
            bitsPerSample = extensible.Format.wBitsPerSample;

            if (extensible.SubFormat == AudioFormatSubtypes.IeeeFloat)
            {
                isFloat = true;
            }
            else if (extensible.SubFormat == AudioFormatSubtypes.Pcm)
            {
                isFloat = false;
            }
        }

		return new WaveFormatInfo
		{
			Channels = waveFormat.nChannels,
			SampleRate = checked((int)waveFormat.nSamplesPerSec),
			BitsPerSample = bitsPerSample,
			IsFloat = isFloat
		};
    }

    public void Dispose()
    {
        try
        {
            _audioClient?.Stop();
        }
        catch
        {
        }

        if (_captureClient is not null) Marshal.ReleaseComObject(_captureClient);
        if (_audioClient is not null) Marshal.ReleaseComObject(_audioClient);
        if (_device is not null) Marshal.ReleaseComObject(_device);
        if (_deviceEnumerator is not null) Marshal.ReleaseComObject(_deviceEnumerator);
        if (_mixFormatPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(_mixFormatPtr);

        _captureClient = null;
        _audioClient = null;
        _device = null;
        _deviceEnumerator = null;
        _mixFormatPtr = IntPtr.Zero;

        GC.SuppressFinalize(this);
    }
}

internal static class AudioFormatSubtypes
{
    public static readonly Guid Pcm = new("00000001-0000-0010-8000-00AA00389B71");
    public static readonly Guid IeeeFloat = new("00000003-0000-0010-8000-00AA00389B71");
}

internal struct WaveFormatInfo
{
    public int Channels;
    public int SampleRate;
    public ushort BitsPerSample;
    public bool IsFloat;
}

[StructLayout(LayoutKind.Sequential, Pack = 2)]
internal struct WAVEFORMATEX
{
    public ushort wFormatTag;
    public ushort nChannels;
    public uint nSamplesPerSec;
    public uint nAvgBytesPerSec;
    public ushort nBlockAlign;
    public ushort wBitsPerSample;
    public ushort cbSize;
}

[StructLayout(LayoutKind.Sequential, Pack = 2)]
internal struct WAVEFORMATEXTENSIBLE
{
    public WAVEFORMATEX Format;
    public ushort wValidBitsPerSample;
    public uint dwChannelMask;
    public Guid SubFormat;
}

internal enum AudioClientShareMode
{
    Shared = 0,
    Exclusive = 1
}

[Flags]
internal enum AudioClientStreamFlags : uint
{
    None = 0x00000000,
    Loopback = 0x00020000
}

[Flags]
internal enum AudioClientBufferFlags : uint
{
    None = 0x0,
    DataDiscontinuity = 0x1,
    Silent = 0x2,
    TimestampError = 0x4
}

[ComImport]
[Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioClient
{
    [PreserveSig]
    int Initialize(
        AudioClientShareMode shareMode,
        AudioClientStreamFlags streamFlags,
        long hnsBufferDuration,
        long hnsPeriodicity,
        IntPtr pFormat,
        IntPtr audioSessionGuid);

    [PreserveSig]
    int GetBufferSize(out uint bufferSize);

    [PreserveSig]
    int GetStreamLatency(out long phnsLatency);

    [PreserveSig]
    int GetCurrentPadding(out uint currentPadding);

    [PreserveSig]
    int IsFormatSupported(
        AudioClientShareMode shareMode,
        IntPtr pFormat,
        IntPtr closestMatchFormat);

    [PreserveSig]
    int GetMixFormat(out IntPtr deviceFormatPointer);

    [PreserveSig]
    int GetDevicePeriod(out long defaultDevicePeriod, out long minimumDevicePeriod);

    [PreserveSig]
    int Start();

    [PreserveSig]
    int Stop();

    [PreserveSig]
    int Reset();

    [PreserveSig]
    int SetEventHandle(IntPtr eventHandle);

    [PreserveSig]
    int GetService(ref Guid interfaceId, [MarshalAs(UnmanagedType.IUnknown)] out object interfacePointer);
}

[ComImport]
[Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioCaptureClient
{
    [PreserveSig]
    int GetBuffer(
        out IntPtr data,
        out uint numFramesToRead,
        out AudioClientBufferFlags flags,
        out ulong devicePosition,
        out ulong qpcPosition);

    [PreserveSig]
    int ReleaseBuffer(uint numFramesRead);

    [PreserveSig]
    int GetNextPacketSize(out uint numFramesInNextPacket);
}