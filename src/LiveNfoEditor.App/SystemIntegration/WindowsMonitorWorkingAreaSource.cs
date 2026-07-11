using System.Runtime.InteropServices;

namespace LiveNfoEditor.App.SystemIntegration;

public sealed class WindowsMonitorWorkingAreaSource : IMonitorWorkingAreaSource
{
    public MonitorWorkingAreaQueryResult Query()
    {
        try
        {
            var workingAreas = new List<MonitorWorkingAreaPixels>();
            bool callbackFailed = false;

            bool CaptureWorkingArea(
                nint monitor,
                nint deviceContext,
                ref NativeMethods.NativeRect monitorRectangle,
                nint data)
            {
                _ = deviceContext;
                _ = monitorRectangle;
                _ = data;
                try
                {
                    var monitorInfo = new NativeMethods.MonitorInfo
                    {
                        Size = (uint)Marshal.SizeOf<NativeMethods.MonitorInfo>(),
                    };
                    if (!NativeMethods.GetMonitorInfo(monitor, ref monitorInfo)
                        || NativeMethods.GetDpiForMonitor(
                            monitor,
                            NativeMethods.MonitorDpiType.Effective,
                            out uint dpiX,
                            out uint dpiY) != 0)
                    {
                        return true;
                    }

                    long width = (long)monitorInfo.Work.Right
                        - monitorInfo.Work.Left;
                    long height = (long)monitorInfo.Work.Bottom
                        - monitorInfo.Work.Top;
                    if (width is <= 0 or > int.MaxValue
                        || height is <= 0 or > int.MaxValue)
                    {
                        return true;
                    }

                    workingAreas.Add(new MonitorWorkingAreaPixels(
                        monitorInfo.Work.Left,
                        monitorInfo.Work.Top,
                        (int)width,
                        (int)height,
                        dpiX,
                        dpiY,
                        (monitorInfo.Flags
                            & NativeMethods.PrimaryMonitorFlag) != 0));
                    return true;
                }
                catch (Exception)
                {
                    // A managed exception must never escape through a native callback.
                    callbackFailed = true;
                    return false;
                }
            }

            NativeMethods.MonitorEnumCallback callback = CaptureWorkingArea;

            bool enumerated = NativeMethods.EnumDisplayMonitors(
                nint.Zero,
                nint.Zero,
                callback,
                nint.Zero);
            GC.KeepAlive(callback);

            return enumerated && !callbackFailed
                ? MonitorWorkingAreaQueryResult.CreateSuccess(
                    workingAreas.OrderByDescending(
                        static area => area.IsPrimary))
                : MonitorWorkingAreaQueryResult.CreateUnavailable();
        }
        catch (Exception)
        {
            return MonitorWorkingAreaQueryResult.CreateUnavailable();
        }
    }

    private static class NativeMethods
    {
        internal const uint PrimaryMonitorFlag = 0x00000001;

        internal enum MonitorDpiType
        {
            Effective = 0,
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
        internal struct MonitorInfo
        {
            internal uint Size;
            internal NativeRect Monitor;
            internal NativeRect Work;
            internal uint Flags;
        }

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal delegate bool MonitorEnumCallback(
            nint monitor,
            nint deviceContext,
            ref NativeRect monitorRectangle,
            nint data);

        [DllImport(
            "user32.dll",
            ExactSpelling = true,
            SetLastError = false)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool EnumDisplayMonitors(
            nint deviceContext,
            nint clipRectangle,
            MonitorEnumCallback callback,
            nint data);

        [DllImport(
            "user32.dll",
            EntryPoint = "GetMonitorInfoW",
            ExactSpelling = true,
            SetLastError = false)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetMonitorInfo(
            nint monitor,
            ref MonitorInfo monitorInfo);

        [DllImport(
            "shcore.dll",
            ExactSpelling = true,
            SetLastError = false)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int GetDpiForMonitor(
            nint monitor,
            MonitorDpiType dpiType,
            out uint dpiX,
            out uint dpiY);
    }
}
