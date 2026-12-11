
namespace LabTrack;

public class Experiment
{
    public string Name { get; set; } = "";
    public string Teacher { get; set; } = "";
    public string Section { get; set; } = "";
    public DateTime Schedule { get; set; }
    public List<EquipmentRequirement> Requirements { get; set; } = new();
    public List<LabGroup> Groups { get; set; } = new();
    public bool Released { get; set; }
    public bool Finished { get; set; }

    public string ScheduleText => Schedule == DateTime.MinValue ? "no schedule" : Schedule.ToString("ddd, MMM d, yyyy h:mm tt");
}
