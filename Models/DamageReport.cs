namespace LabTrack;

public class DamageReport
{
    public Equipment Equipment { get; set; }
    public int Quantity { get; set; }
    public DateTime Reported { get; set; }
    public string ReportedBy { get; set; } = "";
}
