namespace LabTrack;

public class LabCourse
{
    public string Name { get; }
    public string SectionExample { get; }

    private LabCourse(string name, string sectionExample)
    {
        Name = name;
        SectionExample = sectionExample;
    }

    public static readonly LabCourse Electrical = new("Electrical Lab", "EELAB-1A");
    public static readonly LabCourse Electronics = new("Electronics Lab", "ECELAB-1A");
    public static readonly LabCourse Chemistry = new("Chemistry Lab", "CHELAB-1A");

    public static readonly List<LabCourse> All = new() { Electrical, Electronics, Chemistry };

    public override string ToString() => Name;
}
