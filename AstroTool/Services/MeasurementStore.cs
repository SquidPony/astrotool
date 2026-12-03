using AstroTool.Core.Sky;

namespace AstroTool.Services;

/// <summary>The field log of recorded sightlines, persisted on the device.</summary>
public sealed class MeasurementStore
{
    private const string Key = "measurements.v1";
    private readonly List<Measurement> _items;

    public MeasurementStore() { _items = SkySettings.Load<List<Measurement>>(Key) ?? new(); }

    public IReadOnlyList<Measurement> Items => _items;
    public event Action? Changed;

    public void Add(Measurement m) { _items.Add(m); Save(); }
    public void Remove(Measurement m) { _items.Remove(m); Save(); }
    public void Clear() { _items.Clear(); Save(); }

    private void Save() { SkySettings.Store(Key, _items); Changed?.Invoke(); }

    public string Csv() => Measurements.ToCsv(_items);
}
