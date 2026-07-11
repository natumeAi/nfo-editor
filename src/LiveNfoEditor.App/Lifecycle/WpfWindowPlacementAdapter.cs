using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.App.Lifecycle;

public sealed class WpfWindowPlacementAdapter : IWindowPlacementAdapter
{
    private readonly Func<nint> windowHandleProvider;

    public WpfWindowPlacementAdapter()
        : this(GetMainWindowHandle)
    {
    }

    internal WpfWindowPlacementAdapter(Func<nint> windowHandleProvider)
    {
        this.windowHandleProvider = windowHandleProvider
            ?? throw new ArgumentNullException(nameof(windowHandleProvider));
    }

    public WindowPlacementApplyResult Apply(WindowPlacement placement)
    {
        if (placement is null
            || !TryConvertBounds(
                placement.Bounds,
                out NativeMethods.NativeRect rectangle))
        {
            return WindowPlacementApplyResult.Create(
                WindowPlacementApplyStatus.InvalidPlacement);
        }

        if (!TryGetShownWindowHandle(out nint windowHandle))
        {
            return WindowPlacementApplyResult.Create(
                WindowPlacementApplyStatus.WindowUnavailable);
        }

        try
        {
            if ((NativeMethods.IsIconic(windowHandle)
                    || NativeMethods.IsZoomed(windowHandle))
                && !TryRestore(windowHandle))
            {
                return WindowPlacementApplyResult.Create(
                    WindowPlacementApplyStatus.Failed);
            }

            int width = rectangle.Right - rectangle.Left;
            int height = rectangle.Bottom - rectangle.Top;
            if (!NativeMethods.SetWindowPos(
                windowHandle,
                nint.Zero,
                rectangle.Left,
                rectangle.Top,
                width,
                height,
                NativeMethods.SetWindowPositionFlags.NoActivate
                    | NativeMethods.SetWindowPositionFlags.NoZOrder))
            {
                return WindowPlacementApplyResult.Create(
                    WindowPlacementApplyStatus.Failed);
            }

            if (placement.State == WindowPlacementState.Maximized)
            {
                _ = NativeMethods.ShowWindow(
                    windowHandle,
                    NativeMethods.ShowWindowCommand.Maximize);
                if (!NativeMethods.IsZoomed(windowHandle))
                {
                    return WindowPlacementApplyResult.Create(
                        WindowPlacementApplyStatus.Failed);
                }
            }
            else if (NativeMethods.IsIconic(windowHandle)
                || NativeMethods.IsZoomed(windowHandle))
            {
                return WindowPlacementApplyResult.Create(
                    WindowPlacementApplyStatus.Failed);
            }

            return WindowPlacementApplyResult.Create(
                WindowPlacementApplyStatus.Applied);
        }
        catch (Exception)
        {
            return WindowPlacementApplyResult.Create(
                WindowPlacementApplyStatus.Failed);
        }
    }

    public WindowPlacementCaptureResult Capture()
    {
        if (!TryGetShownWindowHandle(out nint windowHandle))
        {
            return WindowPlacementCaptureResult.CreateFailure(
                WindowPlacementCaptureStatus.WindowUnavailable);
        }

        try
        {
            var placement = new NativeMethods.NativeWindowPlacement
            {
                Length = (uint)Marshal.SizeOf<
                    NativeMethods.NativeWindowPlacement>(),
            };
            if (!NativeMethods.GetWindowPlacement(
                windowHandle,
                ref placement))
            {
                return WindowPlacementCaptureResult.CreateFailure(
                    WindowPlacementCaptureStatus.Failed);
            }

            bool isMinimized = NativeMethods.IsIconic(windowHandle);
            bool isMaximized = NativeMethods.IsZoomed(windowHandle)
                || isMinimized
                    && (placement.Flags
                        & NativeMethods.RestoreToMaximizedFlag) != 0;
            NativeMethods.NativeRect rectangle;
            if (isMaximized || isMinimized)
            {
                if (!TryConvertWorkspaceToScreen(
                    windowHandle,
                    placement.NormalPosition,
                    out rectangle))
                {
                    return WindowPlacementCaptureResult.CreateFailure(
                        WindowPlacementCaptureStatus.Failed);
                }
            }
            else if (!NativeMethods.GetWindowRect(
                windowHandle,
                out rectangle))
            {
                return WindowPlacementCaptureResult.CreateFailure(
                    WindowPlacementCaptureStatus.Failed);
            }

            if (!TryConvertRectangle(rectangle, out WindowBounds bounds))
            {
                return WindowPlacementCaptureResult.CreateFailure(
                    WindowPlacementCaptureStatus.InvalidBounds);
            }

            WindowPlacementState state = isMaximized
                ? WindowPlacementState.Maximized
                : WindowPlacementState.Normal;
            return WindowPlacementCaptureResult.CreateSuccess(
                new WindowPlacement(bounds, state));
        }
        catch (Exception)
        {
            return WindowPlacementCaptureResult.CreateFailure(
                WindowPlacementCaptureStatus.Failed);
        }
    }

    private bool TryGetShownWindowHandle(out nint windowHandle)
    {
        windowHandle = nint.Zero;
        try
        {
            nint candidate = windowHandleProvider();
            if (candidate == nint.Zero || !NativeMethods.IsWindow(candidate))
            {
                return false;
            }

            windowHandle = candidate;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static nint GetMainWindowHandle()
    {
        Window? window = Application.Current?.MainWindow;
        return window is not null
            && window.IsLoaded
            && PresentationSource.FromVisual(window) is HwndSource source
            ? source.Handle
            : nint.Zero;
    }

    private static bool TryRestore(nint windowHandle)
    {
        _ = NativeMethods.ShowWindow(
            windowHandle,
            NativeMethods.ShowWindowCommand.Restore);
        return !NativeMethods.IsIconic(windowHandle)
            && !NativeMethods.IsZoomed(windowHandle);
    }

    private static bool TryConvertWorkspaceToScreen(
        nint windowHandle,
        NativeMethods.NativeRect workspaceRectangle,
        out NativeMethods.NativeRect screenRectangle)
    {
        screenRectangle = default;
        nint monitor = NativeMethods.MonitorFromWindow(
            windowHandle,
            NativeMethods.MonitorDefaultTo.Nearest);
        if (monitor == nint.Zero)
        {
            return false;
        }

        var monitorInfo = new NativeMethods.NativeMonitorInfo
        {
            Size = (uint)Marshal.SizeOf<NativeMethods.NativeMonitorInfo>(),
        };
        if (!NativeMethods.GetMonitorInfo(monitor, ref monitorInfo))
        {
            return false;
        }

        long horizontalOffset = (long)monitorInfo.Work.Left
            - monitorInfo.Monitor.Left;
        long verticalOffset = (long)monitorInfo.Work.Top
            - monitorInfo.Monitor.Top;
        return TryCreateRectangle(
            workspaceRectangle.Left + horizontalOffset,
            workspaceRectangle.Top + verticalOffset,
            workspaceRectangle.Right + horizontalOffset,
            workspaceRectangle.Bottom + verticalOffset,
            out screenRectangle);
    }

    private static bool TryConvertBounds(
        WindowBounds bounds,
        out NativeMethods.NativeRect rectangle)
    {
        rectangle = default;
        if (!bounds.IsValid
            || !TryRoundToInt(bounds.Left, out int left)
            || !TryRoundToInt(bounds.Top, out int top)
            || !TryRoundToInt(bounds.Width, out int width)
            || !TryRoundToInt(bounds.Height, out int height)
            || width <= 0
            || height <= 0)
        {
            return false;
        }

        return TryCreateRectangle(
            left,
            top,
            (long)left + width,
            (long)top + height,
            out rectangle);
    }

    private static bool TryConvertRectangle(
        NativeMethods.NativeRect rectangle,
        out WindowBounds bounds)
    {
        long width = (long)rectangle.Right - rectangle.Left;
        long height = (long)rectangle.Bottom - rectangle.Top;
        bounds = new WindowBounds(
            rectangle.Left,
            rectangle.Top,
            width,
            height);
        return bounds.IsValid;
    }

    private static bool TryRoundToInt(double value, out int result)
    {
        result = default;
        double rounded = Math.Round(value, MidpointRounding.AwayFromZero);
        if (rounded < int.MinValue || rounded > int.MaxValue)
        {
            return false;
        }

        result = (int)rounded;
        return true;
    }

    private static bool TryCreateRectangle(
        long left,
        long top,
        long right,
        long bottom,
        out NativeMethods.NativeRect rectangle)
    {
        rectangle = default;
        if (left < int.MinValue || left > int.MaxValue
            || top < int.MinValue || top > int.MaxValue
            || right < int.MinValue || right > int.MaxValue
            || bottom < int.MinValue || bottom > int.MaxValue
            || right <= left
            || bottom <= top)
        {
            return false;
        }

        rectangle = new NativeMethods.NativeRect
        {
            Left = (int)left,
            Top = (int)top,
            Right = (int)right,
            Bottom = (int)bottom,
        };
        return true;
    }

    private static class NativeMethods
    {
        internal const uint RestoreToMaximizedFlag = 0x00000002;

        [Flags]
        internal enum SetWindowPositionFlags : uint
        {
            NoZOrder = 0x0004,
            NoActivate = 0x0010,
        }

        internal enum ShowWindowCommand
        {
            Maximize = 3,
            Restore = 9,
        }

        internal enum MonitorDefaultTo : uint
        {
            Nearest = 0x00000002,
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct NativePoint
        {
            internal int X;
            internal int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct NativeRect
        {
            internal int Left;
            internal int Top;
            internal int Right;
            internal int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct NativeWindowPlacement
        {
            internal uint Length;
            internal uint Flags;
            internal uint ShowCommand;
            internal NativePoint MinimumPosition;
            internal NativePoint MaximumPosition;
            internal NativeRect NormalPosition;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct NativeMonitorInfo
        {
            internal uint Size;
            internal NativeRect Monitor;
            internal NativeRect Work;
            internal uint Flags;
        }

        [DllImport(
            "user32.dll",
            ExactSpelling = true,
            SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetWindowPlacement(
            nint windowHandle,
            ref NativeWindowPlacement placement);

        [DllImport(
            "user32.dll",
            ExactSpelling = true,
            SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetWindowRect(
            nint windowHandle,
            out NativeRect rectangle);

        [DllImport(
            "user32.dll",
            ExactSpelling = true,
            SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetWindowPos(
            nint windowHandle,
            nint insertAfter,
            int x,
            int y,
            int width,
            int height,
            SetWindowPositionFlags flags);

        [DllImport(
            "user32.dll",
            ExactSpelling = true,
            SetLastError = false)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool ShowWindow(
            nint windowHandle,
            ShowWindowCommand command);

        [DllImport(
            "user32.dll",
            ExactSpelling = true,
            SetLastError = false)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsWindow(nint windowHandle);

        [DllImport(
            "user32.dll",
            ExactSpelling = true,
            SetLastError = false)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsIconic(nint windowHandle);

        [DllImport(
            "user32.dll",
            ExactSpelling = true,
            SetLastError = false)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsZoomed(nint windowHandle);

        [DllImport(
            "user32.dll",
            ExactSpelling = true,
            SetLastError = false)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern nint MonitorFromWindow(
            nint windowHandle,
            MonitorDefaultTo flags);

        [DllImport(
            "user32.dll",
            EntryPoint = "GetMonitorInfoW",
            ExactSpelling = true,
            SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetMonitorInfo(
            nint monitor,
            ref NativeMonitorInfo monitorInfo);
    }
}
