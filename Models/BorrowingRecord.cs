
namespace LabTrack;

public class BorrowingRecord
{
    public Experiment Experiment { get; set; }
    public LabGroup Group { get; set; }
    public bool Returned { get; set; }
    public List<DamageReport> Damages { get; set; } = new();

    public int DamagedUnits(Equipment equipment) => Damages.Where(d => d.Equipment == equipment).Sum(d => d.Quantity);

    public string DamagedText => Damages.Count == 0 ? "-"
        : string.Join(", ", Damages.GroupBy(d => d.Equipment).Select(g => $"{g.Key.Name} x{g.Sum(d => d.Quantity)}"));

    public string Status => Returned ? "Returned" : "Borrowed";

    public bool MarkReturned()
    {
        if (Returned) return false;

        foreach (var req in Experiment.Requirements)
            req.Equipment.Borrowed = Math.Max(0, req.Equipment.Borrowed - (req.QuantityPerGroup - DamagedUnits(req.Equipment)));

        Returned = true;
        return true;
    }
}
