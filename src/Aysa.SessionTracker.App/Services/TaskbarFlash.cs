using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace Aysa.SessionTracker.App.Services;

/// <summary>Flashes a window's taskbar button until stopped (Windows FlashWindowEx). No-op on other systems.</summary>
public static class TaskbarFlash
{
    private const uint FLASHW_STOP = 0, FLASHW_TRAY = 2, FLASHW_TIMER = 4;

    public static void Start(Window w) => Flash(w, FLASHW_TRAY | FLASHW_TIMER);
    public static void Stop(Window w) => Flash(w, FLASHW_STOP);

    private static void Flash(Window w, uint flags)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            if (w.TryGetPlatformHandle() is not { } h || h.Handle == IntPtr.Zero) return;
            var info = new FLASHWINFO
            {
                cbSize = (uint)Marshal.SizeOf<FLASHWINFO>(), hwnd = h.Handle, dwFlags = flags, uCount = uint.MaxValue, dwTimeout = 0,
            };
            FlashWindowEx(ref info);
        }
        catch { /* cosmetic only */ }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FLASHWINFO
    {
        public uint cbSize;
        public IntPtr hwnd;
        public uint dwFlags;
        public uint uCount;
        public uint dwTimeout;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool FlashWindowEx(ref FLASHWINFO pwfi);
}
