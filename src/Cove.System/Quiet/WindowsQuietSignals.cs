using System.Runtime.InteropServices;
using Serilog;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.Shell;

namespace Cove.SystemModules.Quiet;

/// <summary>
/// The real <see cref="IQuietSignals"/>: asks Windows about fullscreen apps, games and presentations,
/// and listens for the front window changing.
/// </summary>
/// <remarks>
/// <para>
/// <c>SHQueryUserNotificationState</c> is the Windows function apps use to decide whether now is a good
/// time to show a notification. See "SHQueryUserNotificationState function" in Microsoft's docs.
/// It may not report Windows 11's Do Not Disturb; that's checked by hand and noted in the PR.
/// </para>
/// <para>
/// <c>SetWinEventHook</c> with <c>EVENT_SYSTEM_FOREGROUND</c> makes Windows call us whenever another
/// window comes to the front. <c>WINEVENT_OUTOFCONTEXT</c> delivers those calls through this thread's
/// message loop, so <see cref="Start"/> must run on the UI thread. See "SetWinEventHook function".
/// </para>
/// </remarks>
public sealed class WindowsQuietSignals : IQuietSignals
{
    // Kept in a field for as long as the hook exists: if the garbage collector freed this delegate,
    // Windows would call into freed memory and crash Cove.
    private readonly WINEVENTPROC _callback;
    private UnhookWinEventSafeHandle? _hook;

    /// <summary>Creates the signals. Nothing is watched until <see cref="Start"/>.</summary>
    public WindowsQuietSignals()
    {
        _callback = OnWinEvent;
    }

    /// <inheritdoc />
    public event EventHandler? ForegroundChanged;

    /// <inheritdoc />
    public void Start()
    {
        if (_hook is not null)
        {
            return;
        }

        // SKIPOWNPROCESS: Cove's own windows (the pill, panels) coming to the front never matter here.
        _hook = PInvoke.SetWinEventHook(
            PInvoke.EVENT_SYSTEM_FOREGROUND,
            PInvoke.EVENT_SYSTEM_FOREGROUND,
            null,
            _callback,
            0,
            0,
            PInvoke.WINEVENT_OUTOFCONTEXT | PInvoke.WINEVENT_SKIPOWNPROCESS);

        if (_hook.IsInvalid)
        {
            // Not fatal: the detector's 3-second check still notices quiet time, just a little later.
            Log.Warning("Couldn't watch for window changes (Win32 error {Error}); quiet time will be checked every few seconds only", Marshal.GetLastWin32Error());
        }
    }

    /// <inheritdoc />
    public QuietReason ReadQuietReason()
    {
        HRESULT result = PInvoke.SHQueryUserNotificationState(out QUERY_USER_NOTIFICATION_STATE state);
        result.ThrowOnFailure();

        return state switch
        {
            QUERY_USER_NOTIFICATION_STATE.QUNS_BUSY => QuietReason.FullscreenApp,
            QUERY_USER_NOTIFICATION_STATE.QUNS_RUNNING_D3D_FULL_SCREEN => QuietReason.Game,
            QUERY_USER_NOTIFICATION_STATE.QUNS_PRESENTATION_MODE => QuietReason.Presentation,

            // Everything else isn't quiet time for Cove: ACCEPTS_NOTIFICATIONS (normal), NOT_PRESENT
            // (screen locked or screensaver), QUIET_TIME (Windows' own quiet hour after a new account's
            // first sign-in, not Do Not Disturb) and APP (an old Windows 8 full-screen app).
            _ => QuietReason.None,
        };
    }

    /// <summary>Stops watching for window changes.</summary>
    public void Dispose()
    {
        _hook?.Dispose();
        _hook = null;
    }

    // Windows calls this on the UI thread whenever another window comes to the front. It must return
    // quickly (CLAUDE.md 10.2); the detector's check is one fast Windows call.
    private void OnWinEvent(
        HWINEVENTHOOK hook, uint eventType, HWND window, int objectId, int childId, uint threadId, uint time)
    {
        try
        {
            ForegroundChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            // An exception escaping a Windows callback would crash Cove.
            Log.Error(ex, "Quiet-time check after a window change failed");
        }
    }
}
