using LiveNfoEditor.Core.Portability;

namespace LiveNfoEditor.App.SystemIntegration;

public sealed class WindowsWorkingAreaProvider : IWorkingAreaProvider
{
    private readonly IMonitorWorkingAreaSource source;

    public WindowsWorkingAreaProvider(IMonitorWorkingAreaSource source)
    {
        this.source = source ?? throw new ArgumentNullException(nameof(source));
    }

    public IReadOnlyList<WindowBounds> GetWorkingAreas()
    {
        try
        {
            MonitorWorkingAreaQueryResult result = source.Query();
            if (result.Status != MonitorWorkingAreaQueryStatus.Success)
            {
                return Array.Empty<WindowBounds>();
            }

            var converted = new List<WindowBounds>(result.WorkingAreas.Count);
            foreach (MonitorWorkingAreaPixels area in
                result.WorkingAreas.OrderByDescending(
                    static area => area.IsPrimary))
            {
                if (!area.IsValid)
                {
                    continue;
                }

                var bounds = new WindowBounds(
                    area.Left,
                    area.Top,
                    area.Width,
                    area.Height);
                if (bounds.IsValid)
                {
                    converted.Add(bounds);
                }
            }

            return converted.Count == 0
                ? Array.Empty<WindowBounds>()
                : Array.AsReadOnly(converted.ToArray());
        }
        catch (Exception)
        {
            return Array.Empty<WindowBounds>();
        }
    }
}
