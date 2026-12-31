using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

static class StartupHelper
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "DynamicIslandPro";

    public static bool IsEnabled()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey, false);
            return k?.GetValue(ValueName) is string s && !string.IsNullOrWhiteSpace(s);
        }
        catch { return false; }
    }

    public static void SetEnabled(bool enabled)
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey, true);
            if (k == null) return;
            // Eski anahtari da temizle
            try { k.DeleteValue("DynamicIsland", false); } catch { }
            if (enabled)
            {
                var exe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
                if (!string.IsNullOrWhiteSpace(exe))
                    k.SetValue(ValueName, $"\"{exe}\"");
            }
            else
            {
                k.DeleteValue(ValueName, false);
            }
        }
        catch { }
    }

    public static ImageSource GetAppIconSource()
    {
        try
        {
            var exe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrWhiteSpace(exe)) return null;
            ushort idx = 0;
            IntPtr hIcon = ExtractAssociatedIcon(IntPtr.Zero, exe, ref idx);
            if (hIcon == IntPtr.Zero) return null;
            try
            {
                var src = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            finally { DestroyIcon(hIcon); }
        }
        catch { return null; }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr ExtractAssociatedIcon(IntPtr hInst, string lpIconPath, ref ushort lpiIcon);
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr hIcon);
}

sealed class NativeTrayIcon : IDisposable
{
    public const int WM_TRAY = 0x8001;
    const int NIM_ADD = 0x0;
    const int NIM_DELETE = 0x2;
    const int NIF_MESSAGE = 0x1;
    const int NIF_ICON = 0x2;
    const int NIF_TIP = 0x4;

    readonly IntPtr ownerHwnd;
    IntPtr hIcon;
    bool added;

    public NativeTrayIcon(IntPtr hwnd, string tooltip)
    {
        ownerHwnd = hwnd;
        try
        {
            var exe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? "";
            ushort idx = 0;
            hIcon = ExtractAssociatedIcon(IntPtr.Zero, exe, ref idx);
            var nid = new NOTIFYICONDATA
            {
                cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = ownerHwnd,
                uID = 1,
                uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
                uCallbackMessage = WM_TRAY,
                hIcon = hIcon,
                szTip = tooltip
            };
            added = Shell_NotifyIcon(NIM_ADD, ref nid);
        }
        catch { }
    }

    public static Point GetCursorDipPosition(Visual visual)
    {
        GetCursorPos(out var pt);
        var dev = new Point(pt.X, pt.Y);
        var src = PresentationSource.FromVisual(visual);
        return src?.CompositionTarget != null ? src.CompositionTarget.TransformFromDevice.Transform(dev) : dev;
    }

    public void Dispose()
    {
        if (added)
        {
            var nid = new NOTIFYICONDATA { cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(), hWnd = ownerHwnd, uID = 1 };
            Shell_NotifyIcon(NIM_DELETE, ref nid);
            added = false;
        }
        if (hIcon != IntPtr.Zero) { DestroyIcon(hIcon); hIcon = IntPtr.Zero; }
    }

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct NOTIFYICONDATA
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState, dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIcon(int dwMessage, ref NOTIFYICONDATA data);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr ExtractAssociatedIcon(IntPtr hInst, string lpIconPath, ref ushort lpiIcon);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr hIcon);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT lpPoint);
}
