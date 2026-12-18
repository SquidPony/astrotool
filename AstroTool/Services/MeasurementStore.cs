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

    /// <summary>Put <paramref name="edited"/> in the place of <paramref name="original"/> (the same instance from
    /// <see cref="Items"/>), keeping the log's order. False, and nothing saved, when the original is no longer there.</summary>
    public bool Replace(Measurement original, Measurement edited)
    {
        int i = _items.FindIndex(x => ReferenceEquals(x, original));
        if (i < 0) return false;
        _items[i] = edited;
        Save();
        return true;
    }
    public void Clear() { _items.Clear(); Save(); }

    /// <summary>
    /// Append the sightlines of an import that are not already in the log (same time within 1 s and azimuth within
    /// 0.0005°: <see cref="FieldData.SameSighting"/>), worked out against the log as it is now. Never removes or
    /// changes a saved sightline; saves once, and only when something was added.
    /// </summary>
    public FieldMerge Merge(IEnumerable<Measurement> incoming)
    {
        var plan = FieldData.PlanMerge(_items, incoming);
        if (plan.ToAdd.Count == 0) return plan;
        _items.AddRange(plan.ToAdd);
        Save();
        return plan;
    }

    private void Save() { SkySettings.Store(Key, _items); Changed?.Invoke(); }

    public string Csv() => Measurements.ToCsv(_items);
}
