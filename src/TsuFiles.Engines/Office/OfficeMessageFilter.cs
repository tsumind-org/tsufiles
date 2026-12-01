// A COM message filter for the Office worker thread: while Excel (or Word, PowerPoint) is busy, starting up, recalculating
// or laying out pages, it answers a call with "retry later" (SERVERCALL_RETRYLATER). Without a filter COM gives up at once
// with RPC_E_CALL_REJECTED (0x80010001); measured 02/12/2026 on real office workbooks with Excel 16: 2 of 10 failed that
// way. With this filter the call is retried every 250 ms, the way Microsoft documents for automation clients
// (IMessageFilter::RetryRejectedCall), for as long as the conversion may take: a workbook of 20,000 rows kept Excel busy
// for more than a minute. The conversion's own timeout ends a server that never answers.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace TsuFiles.Engines.Office;

/// <summary>Retries calls a busy Office server rejects, on the STA thread that registered it (Windows only; the retry rule is tested everywhere).</summary>
[ComVisible(true)]
internal sealed class OfficeMessageFilter : OfficeMessageFilter.IOleMessageFilter, IDisposable
{
    private const int ServerCallIsHandled = 0;
    private const int ServerCallRetryLater = 2;
    private const int PendingMsgWaitDefProcess = 2;

    /// <summary>How long a rejected call is retried before COM is told to give up.</summary>
    internal static readonly TimeSpan MaxWait = MicrosoftOfficeConverter.Timeout;

    /// <summary>Wait between two tries of a rejected call.</summary>
    internal const int RetryAfterMilliseconds = 250;

    private readonly IOleMessageFilter? _previous;
    private bool _disposed;

    [SupportedOSPlatform("windows")]
    private OfficeMessageFilter()
    {
        Marshal.ThrowExceptionForHR(CoRegisterMessageFilter(this, out _previous));
    }

    /// <summary>Registers a filter on the current thread, which must be STA; disposing it puts the previous one back.</summary>
    [SupportedOSPlatform("windows")]
    public static OfficeMessageFilter Register()
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            throw new InvalidOperationException("A COM message filter needs an STA thread.");
        return new OfficeMessageFilter();
    }

    /// <summary>
    /// What to answer COM when a call was rejected: milliseconds to wait before retrying, or -1 to give up (the call
    /// then fails with RPC_E_CALL_REJECTED). Only "retry later" is retried: a server that refuses outright will not
    /// change its mind.
    /// </summary>
    internal static int RetryDelay(int rejectType, int elapsedMilliseconds) =>
        rejectType == ServerCallRetryLater && elapsedMilliseconds >= 0 && elapsedMilliseconds < MaxWait.TotalMilliseconds
            ? RetryAfterMilliseconds
            : -1;

    int IOleMessageFilter.HandleInComingCall(int callType, nint taskCaller, int tickCount, nint interfaceInfo) => ServerCallIsHandled;

    int IOleMessageFilter.RetryRejectedCall(nint taskCallee, int tickCount, int rejectType) => RetryDelay(rejectType, tickCount);

    int IOleMessageFilter.MessagePending(nint taskCallee, int tickCount, int pendingType) => PendingMsgWaitDefProcess;

    [SupportedOSPlatform("windows")]
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _ = CoRegisterMessageFilter(_previous, out _);
    }

#pragma warning disable SYSLIB1054 // the filter is a managed COM object passed by interface: built-in COM marshalling, not LibraryImport
    [SupportedOSPlatform("windows")]
    [DllImport("ole32.dll")]
    private static extern int CoRegisterMessageFilter(IOleMessageFilter? newFilter, out IOleMessageFilter? oldFilter);
#pragma warning restore SYSLIB1054

    /// <summary>IMessageFilter (objidl.h) in vtable order.</summary>
    [ComImport, Guid("00000016-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IOleMessageFilter
    {
        [PreserveSig]
        int HandleInComingCall(int callType, nint taskCaller, int tickCount, nint interfaceInfo);

        [PreserveSig]
        int RetryRejectedCall(nint taskCallee, int tickCount, int rejectType);

        [PreserveSig]
        int MessagePending(nint taskCallee, int tickCount, int pendingType);
    }
}
