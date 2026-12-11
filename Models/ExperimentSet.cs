namespace LabTrack;

public class ExperimentSet
{
    public string Name { get; set; } = "";
    public string Lab { get; set; } = "";
    public List<EquipmentRequirement> Requirements { get; set; } = new();

    public override string ToString() => Name;
}
