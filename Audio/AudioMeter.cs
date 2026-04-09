using System.Runtime.InteropServices;

namespace AudioVisualizer.Audio;

public sealed class AudioMeter : IDisposable
{
    private IMMDeviceEnumerator? _deviceEnumerator;
    private IMMDevice? _device;
    private IAudioMeterInformation? _meter;

    public AudioMeter()
    {
        Initialize();
    }

    public (float Left, float Right) GetStereoLevels()
    {
        if (_meter is null)
            return (0f, 0f);

        try
        {
            _meter.GetMeteringChannelCount(out uint channelCount);

            if (channelCount == 0)
            {
                _meter.GetPeakValue(out float masterPeak);
                return (masterPeak, masterPeak);
            }

            var peaks = new float[channelCount];
            _meter.GetChannelsPeakValues(channelCount, peaks);

            if (channelCount == 1)
            {
                return (peaks[0], peaks[0]);
            }

            return (peaks[0], peaks[1]);
        }
        catch
        {
            return (0f, 0f);
        }
    }

    private void Initialize()
    {
        var clsid = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        var iid = typeof(IMMDeviceEnumerator).GUID;

        object? enumeratorObject = Activator.CreateInstance(Type.GetTypeFromCLSID(clsid)!);
        _deviceEnumerator = (IMMDeviceEnumerator)enumeratorObject!;

        Marshal.ThrowExceptionForHR(
            _deviceEnumerator.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out _device));

        var meterGuid = typeof(IAudioMeterInformation).GUID;
        object? meterObject;
        Marshal.ThrowExceptionForHR(
            _device!.Activate(ref meterGuid, CLSCTX.CLSCTX_ALL, IntPtr.Zero, out meterObject));

        _meter = (IAudioMeterInformation)meterObject!;
    }

    public void Dispose()
    {
        if (_meter is not null) Marshal.ReleaseComObject(_meter);
        if (_device is not null) Marshal.ReleaseComObject(_device);
        if (_deviceEnumerator is not null) Marshal.ReleaseComObject(_deviceEnumerator);

        _meter = null;
        _device = null;
        _deviceEnumerator = null;

        GC.SuppressFinalize(this);
    }
}

internal enum EDataFlow
{
    eRender,
    eCapture,
    eAll
}

internal enum ERole
{
    eConsole,
    eMultimedia,
    eCommunications
}

[Flags]
internal enum CLSCTX : uint
{
    CLSCTX_INPROC_SERVER = 0x1,
    CLSCTX_INPROC_HANDLER = 0x2,
    CLSCTX_LOCAL_SERVER = 0x4,
    CLSCTX_REMOTE_SERVER = 0x10,
    CLSCTX_ALL = CLSCTX_INPROC_SERVER | CLSCTX_INPROC_HANDLER | CLSCTX_LOCAL_SERVER | CLSCTX_REMOTE_SERVER
}

[ComImport]
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceEnumerator
{
    [PreserveSig]
    int EnumAudioEndpoints(EDataFlow dataFlow, uint dwStateMask, out object devices);

    [PreserveSig]
    int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice ppEndpoint);

    [PreserveSig]
    int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);

    [PreserveSig]
    int RegisterEndpointNotificationCallback(object pClient);

    [PreserveSig]
    int UnregisterEndpointNotificationCallback(object pClient);
}

[ComImport]
[Guid("D666063F-1587-4E43-81F1-B948E807363F")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDevice
{
    [PreserveSig]
    int Activate(ref Guid iid, CLSCTX dwClsCtx, IntPtr pActivationParams,
        [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);

    [PreserveSig]
    int OpenPropertyStore(int stgmAccess, out object properties);

    [PreserveSig]
    int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);

    [PreserveSig]
    int GetState(out int pdwState);
}

[ComImport]
[Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioMeterInformation
{
    [PreserveSig]
    int GetPeakValue(out float pfPeak);

    [PreserveSig]
    int GetMeteringChannelCount(out uint pnChannelCount);

    [PreserveSig]
    int GetChannelsPeakValues(uint u32ChannelCount,
        [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] float[] afPeakValues);

    [PreserveSig]
    int QueryHardwareSupport(out uint pdwHardwareSupportMask);

    [PreserveSig]
    int GetHardwareLatency(out long pflHardwareLatency);
}