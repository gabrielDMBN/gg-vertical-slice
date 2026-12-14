#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

// Constrain the whole client area so camera and overlay canvases share one coordinate system.
internal sealed class WindowsAspectRatio : MonoBehaviour
{
    private const int WindowProc = -4;
    private const uint Sizing = 0x0214, EnterSizeMove = 0x0231, ExitSizeMove = 0x0232;
    private const uint NoActivateOrReorder = 0x0010 | 0x0004 | 0x4000;
    private static readonly Procedure Callback = HandleMessage;
    private static IntPtr original;
    private static volatile bool dragging;
    private static volatile bool closing;
    private IntPtr window;
    private FullScreenMode mode;
    private RectI display;
    private double checkAfter;
    private int windowUnits = 80;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        if (!Application.isBatchMode)
            DontDestroyOnLoad(new GameObject("Windows Aspect Ratio", typeof(WindowsAspectRatio)));
    }

    private void Update()
    {
        double now = Time.realtimeSinceStartupAsDouble;
        if (closing || dragging || now < checkAfter)
            return;
        checkAfter = now + 0.1;

        if (window == IntPtr.Zero || !IsWindow(window))
        {
            window = FindPlayerWindow();
            if (window == IntPtr.Zero)
                return;

            original = SetWindowLongPtrW(window, WindowProc, Marshal.GetFunctionPointerForDelegate(Callback));
            if (original == IntPtr.Zero)
                Debug.LogWarning("Could not constrain live resizing. Window size will be corrected after resizing.");
            display = default;
        }

        if (IsIconic(window) || !GetClientRect(window, out var client) || client.Width <= 0 || client.Height <= 0)
            return;

        var monitor = new MonitorInfo { size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(MonitorFromWindow(window, 2), ref monitor))
            return;

        bool changed = mode != Screen.fullScreenMode || !display.SameAs(monitor.screen);
        mode = Screen.fullScreenMode;
        display = monitor.screen;
        if (mode != FullScreenMode.Windowed)
        {
            // FullScreenWindow letterboxes the requested back buffer on non-16:9 monitors.
            if (changed || Screen.width * 9 != Screen.height * 16)
            {
                int units = Fit(display.Width, display.Height);
                Screen.SetResolution(16 * units, 9 * units, FullScreenMode.FullScreenWindow);
                checkAfter = now + 0.5;
            }
            return;
        }

        if (IsZoomed(window))
        {
            ShowWindowAsync(window, 9); // SW_RESTORE before fitting the work area.
            windowUnits = int.MaxValue;
            checkAfter = now + 0.2;
            return;
        }
        if (!GetWindowRect(window, out var outer))
            return;

        int borderX = outer.Width - client.Width, borderY = outer.Height - client.Height;
        var work = monitor.work;
        int max = Fit(work.Width - borderX, work.Height - borderY);
        bool maximize = windowUnits == int.MaxValue;
        int requested = changed || maximize ? windowUnits : Fit(client.Width, client.Height);
        windowUnits = Math.Min(max, Math.Max(60, requested));
        int w = windowUnits * 16 + borderX, h = windowUnits * 9 + borderY;
        if (w == outer.Width && h == outer.Height)
            return;

        var area = changed || maximize ? work : outer;
        int x = Math.Max(work.left, Math.Min(work.right - w, area.left + (area.Width - w) / 2));
        int y = Math.Max(work.top, Math.Min(work.bottom - h, area.top + (area.Height - h) / 2));
        SetWindowPos(window, IntPtr.Zero, x, y, w, h, NoActivateOrReorder);
    }

    private static int Fit(int width, int height) => Math.Max(1, Math.Min(width / 16, height / 9));

    // The native window thread must not call Unity APIs.
    private static IntPtr HandleMessage(IntPtr hwnd, uint message, IntPtr key, IntPtr data)
    {
        // Let Unity handle close outside the managed callback. Its window procedure
        // can tear down Mono synchronously before CallWindowProc returns.
        if (message == 0x0010 || (message == 0x0112 && (key.ToInt64() & 0xfff0) == 0xf060))
        {
            if (Detach(hwnd))
            {
                closing = true;
                if (PostMessageW(hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero))
                    return IntPtr.Zero;
            }
        }
        if (message == EnterSizeMove) dragging = true;
        if (message == ExitSizeMove) dragging = false;
        if (message != Sizing || data == IntPtr.Zero || !GetWindowRect(hwnd, out var outer) ||
            !GetClientRect(hwnd, out var client))
            return CallWindowProcW(original, hwnd, message, key, data);

        var monitor = new MonitorInfo { size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(MonitorFromWindow(hwnd, 2), ref monitor))
            return CallWindowProcW(original, hwnd, message, key, data);

        var rect = Marshal.PtrToStructure<RectI>(data);
        int edge = key.ToInt32();
        int dx = outer.Width - client.Width, dy = outer.Height - client.Height;
        int max = Fit(monitor.work.Width - dx, monitor.work.Height - dy);
        int width = rect.Width - dx, height = rect.Height - dy;
        // WMSZ_LEFT/RIGHT, TOP, TOPLEFT/RIGHT, BOTTOM, BOTTOMLEFT/RIGHT.
        int units = edge <= 2 ? (width + 8) / 16 : edge == 3 || edge == 6 ? (height + 4) / 9 :
            (16 * width + 9 * height + 168) / 337;
        units = Math.Min(max, Math.Max(60, units));
        if (edge == 1 || edge == 4 || edge == 7)
            rect.left = rect.right - units * 16 - dx;
        else
            rect.right = rect.left + units * 16 + dx;
        if (edge >= 3 && edge <= 5)
            rect.top = rect.bottom - units * 9 - dy;
        else
            rect.bottom = rect.top + units * 9 + dy;
        Marshal.StructureToPtr(rect, data, false);
        return new IntPtr(1);
    }

    private void OnApplicationQuit() => Detach(window);

    private static bool Detach(IntPtr hwnd)
    {
        return original != IntPtr.Zero && IsWindow(hwnd) &&
            GetWindowLongPtrW(hwnd, WindowProc) == Marshal.GetFunctionPointerForDelegate(Callback) &&
            SetWindowLongPtrW(hwnd, WindowProc, original) != IntPtr.Zero;
    }

    private static IntPtr FindPlayerWindow()
    {
        uint pid = GetCurrentProcessId();
        IntPtr found = IntPtr.Zero;
        EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out uint owner);
            if (owner != pid || !IsWindowVisible(hwnd)) return true;
            var name = new StringBuilder(128);
            GetClassNameW(hwnd, name, name.Capacity);
            if (name.ToString() != "UnityWndClass") return true;
            found = hwnd;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RectI
    {
        public int left, top, right, bottom;
        public int Width => right - left;
        public int Height => bottom - top;
        public bool SameAs(RectI r) => left == r.left && top == r.top && right == r.right && bottom == r.bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int size; public RectI screen, work; public uint flags; }
    private delegate IntPtr Procedure(IntPtr hwnd, uint msg, IntPtr key, IntPtr data);
    private delegate bool EnumCallback(IntPtr hwnd, IntPtr data);
    [DllImport("kernel32")] private static extern uint GetCurrentProcessId();
    [DllImport("user32")] private static extern bool EnumWindows(EnumCallback callback, IntPtr data);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr hwnd, StringBuilder name, int size);
    [DllImport("user32")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32")] private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32")] private static extern bool PostMessageW(IntPtr hwnd, uint message, IntPtr key, IntPtr data);
    [DllImport("user32")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32")] private static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32")] private static extern bool ShowWindowAsync(IntPtr hwnd, int command);
    [DllImport("user32")] private static extern bool GetClientRect(IntPtr hwnd, out RectI rect);
    [DllImport("user32")] private static extern bool GetWindowRect(IntPtr hwnd, out RectI rect);
    [DllImport("user32")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32")] private static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32")] private static extern IntPtr GetWindowLongPtrW(IntPtr hwnd, int index);
    [DllImport("user32")] private static extern IntPtr SetWindowLongPtrW(IntPtr hwnd, int index, IntPtr proc);
    [DllImport("user32")] private static extern IntPtr CallWindowProcW(IntPtr proc, IntPtr hwnd, uint msg, IntPtr key, IntPtr data);
}
#endif
