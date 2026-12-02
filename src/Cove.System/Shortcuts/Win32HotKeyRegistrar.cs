using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;
using Serilog;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace Cove.SystemModules.Shortcuts;

/// <summary>
/// The real <see cref="IHotKeyRegistrar"/>: registers global shortcuts with Windows.
/// </summary>
/// <remarks>
/// <para>
/// Win32 API: <c>RegisterHotKey</c> asks Windows to send a <c>WM_HOTKEY</c> message to our window
/// whenever the keys are pressed, in any app. It fails if another app (or another of our own
/// shortcuts) already owns the combination. <c>UnregisterHotKey</c> releases them.
/// See "RegisterHotKey function" in Microsoft's docs.
/// </para>
/// <para>
/// The window is a hidden, message-only window (it's never shown, it only receives messages), the
/// same technique as Cove.UI's DebugHotKey. Create and use this on the UI thread: Windows ties each
/// hotkey to the thread that owns the window.
/// </para>
/// </remarks>
public sealed class Win32HotKeyRegistrar : IHotKeyRegistrar
{
    // HWND_MESSAGE: makes a message-only window, which is never shown and only receives messages.
    private static readonly nint MessageOnlyParent = -3;

    private readonly HwndSource _window;
    private readonly Dictionary<int, Action> _actions = new();
    private int _nextId = 1;
    private bool _disposed;

    /// <summary>Creates the hidden window that receives shortcut presses. Call on the UI thread.</summary>
    public Win32HotKeyRegistrar()
    {
        _window = new HwndSource(new HwndSourceParameters("Cove shortcuts")
        {
            ParentWindow = MessageOnlyParent,
            WindowStyle = 0,
        });
        _window.AddHook(OnWindowMessage);
    }

    /// <inheritdoc />
    public IDisposable? TryRegister(KeyCombination keys, Action onPressed)
    {
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(onPressed);
        ObjectDisposedException.ThrowIf(_disposed, this);

        int id = _nextId++;

        // NOREPEAT: holding the keys down fires once, not over and over.
        var modifiers = ToNative(keys.Modifiers) | HOT_KEY_MODIFIERS.MOD_NOREPEAT;
        uint virtualKey = (uint)KeyInterop.VirtualKeyFromKey(keys.Key);

        if (!PInvoke.RegisterHotKey((HWND)_window.Handle, id, modifiers, virtualKey))
        {
            // Usually ERROR_HOTKEY_ALREADY_REGISTERED (1409): another app owns these keys.
            Log.Debug("RegisterHotKey refused {Keys} (Win32 error {Error})", keys, Marshal.GetLastWin32Error());
            return null;
        }

        _actions[id] = onPressed;
        return new Release(() => Unregister(id));
    }

    /// <summary>Releases every shortcut and closes the hidden window.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (int id in _actions.Keys.ToList())
        {
            Unregister(id);
        }

        _window.RemoveHook(OnWindowMessage);
        _window.Dispose();
    }

    private void Unregister(int id)
    {
        if (_actions.Remove(id) && !PInvoke.UnregisterHotKey((HWND)_window.Handle, id))
        {
            Log.Warning("UnregisterHotKey failed for shortcut {Id} (Win32 error {Error})", id, Marshal.GetLastWin32Error());
        }
    }

    private static HOT_KEY_MODIFIERS ToNative(ModifierKeys modifiers)
    {
        HOT_KEY_MODIFIERS result = 0;
        if (modifiers.HasFlag(ModifierKeys.Control))
        {
            result |= HOT_KEY_MODIFIERS.MOD_CONTROL;
        }

        if (modifiers.HasFlag(ModifierKeys.Alt))
        {
            result |= HOT_KEY_MODIFIERS.MOD_ALT;
        }

        if (modifiers.HasFlag(ModifierKeys.Shift))
        {
            result |= HOT_KEY_MODIFIERS.MOD_SHIFT;
        }

        if (modifiers.HasFlag(ModifierKeys.Windows))
        {
            result |= HOT_KEY_MODIFIERS.MOD_WIN;
        }

        return result;
    }

    // Windows calls this for every message to the hidden window. It must return quickly
    // (CLAUDE.md 10.2), so it only runs the shortcut's action, which itself must be quick.
    private IntPtr OnWindowMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == (int)PInvoke.WM_HOTKEY && _actions.TryGetValue((int)wParam, out var action))
        {
            handled = true;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                // A broken shortcut action must not take the message loop (and Cove) down with it.
                Log.Error(ex, "Shortcut {Id} failed", (int)wParam);
            }
        }

        return IntPtr.Zero;
    }

    private sealed class Release(Action onDispose) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                onDispose();
            }
        }
    }
}
