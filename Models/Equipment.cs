
namespace LabTrack;

public class Equipment
{
    public string Name { get; set; } = "";
    public string Lab { get; set; } = "";
    public int Total { get; set; }
    public int Borrowed { get; set; }
    public int NeedsReplacement { get; set; }

    public int Available => Math.Max(0, Total - Borrowed - NeedsReplacement);
}
