namespace LabTrack;

public class StudentMenu
{
    private readonly LabTrackData data;
    private readonly SectionClaim section;
    private readonly LabCourse lab;

    public StudentMenu(LabTrackData data, SectionClaim section, LabCourse lab)
    {
        this.data = data;
        this.section = section;
        this.lab = lab;
    }

    public void Run()
    {
        var items = new List<(string label, Action action)>
        {
            ("Add my name to the list", new Action(AddName)),
            ("Remove a name (for example a wrong spelling)", new Action(RemoveName)),
            ("See the scheduled experiments of my section", new Action(ShowExperiments))
        };

        Input.RunMenu("SECTION ACCOUNT - " + lab.Name.ToUpper(), ShowInfo, items, "Sign out");
    }

    private void ShowInfo()
    {
        Console.WriteLine($"  Section: {section.Section}");
        Console.WriteLine($"  Teacher: {data.FindAccount(section.Teacher)?.DisplayName ?? section.Teacher}\n");

        if (section.GroupSize > 0 && section.Members.Count > 0)
        {
            Console.WriteLine($"  GROUPS - about {section.GroupSize} student(s) per group, {section.Members.Count} student(s) in all, A-Z");
            Input.PrintGroups(section);
            return;
        }

        Console.WriteLine($"  STUDENTS ({section.Members.Count}), A-Z");
        if (section.Members.Count == 0) Console.WriteLine("    No names yet. Choose Add my name to the list.");
        else
            Input.PrintTable(new[] { "No.", "Name" },
                section.Members.Select((m, i) => new[] { (i + 1).ToString(), m }).ToList());
    }

    private void AddName()
    {
        string name = Input.Ask("\nYour name, Last name first like Dela Cruz, Juan (Enter to cancel): ");
        if (name.Length == 0) return;

        Console.WriteLine(data.AddMember(section, name, out string error) ? "\nYour name was added to the list." : "\n" + error);
        Input.Pause();
    }

    private void RemoveName()
    {
        if (section.Members.Count == 0) { Console.WriteLine("\nThe list is empty."); Input.Pause(); return; }

        int? index = Input.AskIndex("\nType the number of the name to remove (Enter to cancel): ", section.Members.Count);
        if (index == null) return;

        string name = section.Members[index.Value];
        if (!Input.Confirm($"Remove \"{name}\" from the list?")) return;

        Console.WriteLine(data.RemoveMember(section, name) ? "\nRemoved." : "\nThat name is not in the list any more.");
        Input.Pause();
    }

    private void ShowExperiments()
    {
        Input.Title("SCHEDULED EXPERIMENTS FOR " + section.Section.ToUpper());

        var shown = data.Experiments.Where(x => string.Equals(x.Teacher, section.Teacher, StringComparison.OrdinalIgnoreCase)
                                             && string.Equals(x.Section, section.Section, StringComparison.OrdinalIgnoreCase))
                                    .OrderBy(x => x.Finished).ThenBy(x => x.Schedule).ToList();

        if (shown.Count == 0) Console.WriteLine("  Nothing scheduled for your section yet.");
        else
            Input.PrintTable(new[] { "Schedule", "Experiment set", "Teacher", "Status" },
                shown.Select(x => new[] { x.ScheduleText, x.Name, data.TeacherName(x), data.DescribeStatus(x) }).ToList());

        Input.Pause();
    }
}
