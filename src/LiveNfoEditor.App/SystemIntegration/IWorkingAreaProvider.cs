using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.App.SystemIntegration;

public interface IWorkingAreaProvider
{
    IReadOnlyList<WindowBounds> GetWorkingAreas();
}

public interface IMonitorWorkingAreaSource
{
    MonitorWorkingAreaQueryResult Query();
}

public enum MonitorWorkingAreaQueryStatus
{
    Success,
    Unavailable,
}

public readonly record struct MonitorWorkingAreaPixels(
    int Left,
    int Top,
    int Width,
    int Height,
    uint DpiX,
    uint DpiY,
    bool IsPrimary = false)
{
    public bool IsValid => Width > 0 && Height > 0 && DpiX > 0 && DpiY > 0;
}

public sealed class MonitorWorkingAreaQueryResult
{
    private MonitorWorkingAreaQueryResult(
        MonitorWorkingAreaQueryStatus status,
        IReadOnlyList<MonitorWorkingAreaPixels> workingAreas)
    {
        Status = status;
        WorkingAreas = workingAreas;
    }

    public MonitorWorkingAreaQueryStatus Status { get; }

    public IReadOnlyList<MonitorWorkingAreaPixels> WorkingAreas { get; }

    public static MonitorWorkingAreaQueryResult CreateSuccess(
        IEnumerable<MonitorWorkingAreaPixels> workingAreas)
    {
        ArgumentNullException.ThrowIfNull(workingAreas);
        return new MonitorWorkingAreaQueryResult(
            MonitorWorkingAreaQueryStatus.Success,
            Array.AsReadOnly(workingAreas.ToArray()));
    }

    public static MonitorWorkingAreaQueryResult CreateUnavailable()
    {
        return new MonitorWorkingAreaQueryResult(
            MonitorWorkingAreaQueryStatus.Unavailable,
            Array.Empty<MonitorWorkingAreaPixels>());
    }
}
