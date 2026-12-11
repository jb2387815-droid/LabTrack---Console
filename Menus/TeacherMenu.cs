namespace LabTrack;

public class TeacherMenu
{
    private readonly LabTrackData data;
    private readonly UserAccount account;
    private readonly LabCourse lab;

    public TeacherMenu(LabTrackData data, UserAccount account, LabCourse lab)
    {
        this.data = data;
        this.account = account;
        this.lab = lab;
    }

    public void Run()
    {
        var items = new List<(string label, Action action)>
        {
            ("My section accounts (create / password / remove)", new Action(ManageSections)),
            ("Request an experiment set", new Action(RequestExperiment)),
            ("My requests (see / cancel)", new Action(ManageRequests)),
            ("The students in my sections (A-Z)", new Action(ShowStudents))
        };

        Input.RunMenu("TEACHER'S ACCOUNT - " + lab.Name.ToUpper(), () => Console.WriteLine($"  Signed in as {account.DisplayName}"), items, "Sign out");
    }

    private void ShowSections()
    {
        Console.WriteLine("MY SECTION ACCOUNTS");
        var mine = data.SectionsOf(account.Username);

        if (mine.Count == 0) Console.WriteLine("  No section accounts yet. Choose Create a section account.");
        else
        {
            Input.PrintTable(new[] { "No.", "Section", "Password", "Students", "Per group" },
                mine.Select((s, i) => new[] { (i + 1).ToString(), s.Section, s.Password, s.Members.Count.ToString(), s.GroupSize > 0 ? s.GroupSize.ToString() : "-" }).ToList());
            Console.WriteLine("\n  Give the section name and its password to your students. They sign in with those two.");
        }
    }

    private void ManageSections()
    {
        var items = new List<(string label, Action action)>
        {
            ("Create a section account", new Action(AddSection)),
            ("Arrange the students into groups", new Action(ArrangeGroups)),
            ("Change a section's password", new Action(ChangePassword)),
            ("Remove a section account", new Action(RemoveSection))
        };
        Input.RunMenu("MY SECTION ACCOUNTS", ShowSections, items);
    }

    private void AddSection()
    {
        string section = Input.Ask($"\nSection (example: {lab.SectionExample}, Enter to cancel): ");
        if (section.Length == 0) return;

        string password = Input.AskPassword("Password for this section (at least 6 characters): ");
        if (password != Input.AskPassword("Type the password again: "))
        {
            Console.WriteLine("\nThe two passwords are not the same.");
            Input.Pause();
            return;
        }

        var claim = data.ClaimSection(account, section, password, out string error);
        Console.WriteLine(claim == null ? "\n" + error : $"\nSection account {claim.Section} was created. Students sign in with the section name and this password, then add their names.");
        Input.Pause();
    }

    private void ArrangeGroups()
    {
        var mine = data.SectionsOf(account.Username);
        if (mine.Count == 0) { Console.WriteLine("\nYou have no section accounts."); Input.Pause(); return; }

        int? index = Input.AskIndex("\nType the number of the section (Enter to cancel): ", mine.Count);
        if (index == null) return;
        var claim = mine[index.Value];

        if (claim.Members.Count == 0) { Console.WriteLine("\nNo students have added their names to this section yet."); Input.Pause(); return; }

        int? size = Input.AskNumber($"How many students in one group? ({claim.Members.Count} student(s) in {claim.Section}, 0 removes the groups, Enter to cancel): ", 0);
        if (size == null) return;

        if (!data.SetGroupSize(claim, account, size.Value, out string error)) { Console.WriteLine("\n" + error); Input.Pause(); return; }

        if (size.Value == 0) Console.WriteLine("\nThe groups were removed.");
        else
        {
            Console.WriteLine($"\n{claim.Section}: {claim.ArrangedGroups().Count} group(s) with about {size.Value} student(s) each, arranged A-Z.");
            Input.PrintGroups(claim);
            if (claim.LeftoverFormsOwnGroup)
                Console.WriteLine($"\n  {claim.Leftover} student(s) were left over, one short of a complete group, so they formed the last group.");
            else if (claim.Leftover > 0)
                Console.WriteLine($"\n  {claim.Leftover} student(s) were left over, so they were shared out to the complete groups (starting from group 1).");
            Console.WriteLine("\n  The students see their group when they sign in. If a name is added or removed, the groups change automatically.");
        }
        Input.Pause();
    }

    private void ChangePassword()
    {
        var mine = data.SectionsOf(account.Username);
        if (mine.Count == 0) { Console.WriteLine("\nYou have no section accounts."); Input.Pause(); return; }

        int? index = Input.AskIndex("\nType the number of the section (Enter to cancel): ", mine.Count);
        if (index == null) return;

        string password = Input.AskPassword("New password (at least 6 characters): ");
        if (password != Input.AskPassword("Type the password again: "))
        {
            Console.WriteLine("\nThe two passwords are not the same.");
            Input.Pause();
            return;
        }

        Console.WriteLine(data.ChangeSectionPassword(mine[index.Value], account, password, out string error) ? "\nThe password was changed." : "\n" + error);
        Input.Pause();
    }

    private void RemoveSection()
    {
        var mine = data.SectionsOf(account.Username);
        if (mine.Count == 0) { Console.WriteLine("\nYou have no section accounts."); Input.Pause(); return; }

        int? index = Input.AskIndex("\nType the number of the section to remove (Enter to cancel): ", mine.Count);
        if (index == null) return;

        var claim = mine[index.Value];
        string names = claim.Members.Count > 0 ? $" Its list of {claim.Members.Count} student name(s) will be deleted too." : "";
        if (!Input.Confirm($"Remove section {claim.Section}?{names}")) return;

        Console.WriteLine(data.RemoveSection(claim, out string error) ? "\nRemoved." : "\n" + error);
        Input.Pause();
    }

    private void RequestExperiment()
    {
        Input.Title("REQUEST AN EXPERIMENT SET");

        var mine = data.SectionsOf(account.Username);
        if (mine.Count == 0) { Console.WriteLine("Add a section first (My sections)."); Input.Pause(); return; }
        if (data.SetsOf(lab).Count == 0)
        {
            Console.WriteLine("There is no experiment set in this lab yet. The lab operator has to prepare one first.");
            Input.Pause();
            return;
        }

        Console.WriteLine("Section:");
        var section = Input.Pick("Choose the section (Enter to cancel): ", mine, s => s.Section);
        if (section == null) return;

        Console.WriteLine("\nExperiment set:");
        var set = Input.Pick("Choose the experiment set (Enter to cancel): ", data.SetsOf(lab), s => s.Name);
        if (set == null) return;

        var schedule = Input.AskDateTime("\nSchedule, like 2026-11-20 08:30 (Enter to cancel): ");
        if (schedule == null) return;

        int? groups;
        int arranged = section.GroupSize > 0 ? section.ArrangedGroups().Count : 0;
        if (arranged > 0)
        {
            groups = arranged;
            Console.WriteLine($"\n{section.Section} is arranged into {arranged} group(s) of about {section.GroupSize}, so {arranged} group(s) will be requested.");
        }
        else
        {
            groups = Input.AskNumber("How many groups? ");
            if (groups == null) return;
        }

        Console.WriteLine($"\nRequest \"{set.Name}\" for section {section.Section}, {groups.Value} group(s), on {schedule.Value:ddd, MMM d, yyyy h:mm tt}.");
        if (!Input.Confirm("Send this request?")) { Console.WriteLine("Cancelled."); Input.Pause(); return; }

        var request = data.RequestExperiment(account, section.Section, schedule.Value, set, groups.Value, out string error);
        Console.WriteLine(request == null
            ? "\n" + error
            : "\nRequested. The lab operator and the NAS can now see it and prepare the equipment.");
        Input.Pause();
    }

    private List<Experiment> MyRequests() =>
        data.Experiments.Where(x => string.Equals(x.Teacher, account.Username, StringComparison.OrdinalIgnoreCase))
                        .OrderBy(x => x.Finished).ThenBy(x => x.Schedule).ToList();

    private void ShowRequests()
    {
        Console.WriteLine("MY REQUESTS");
        var mine = MyRequests();

        if (mine.Count == 0) Console.WriteLine("  No requests yet.");
        else
            Input.PrintTable(new[] { "No.", "Schedule", "Section", "Experiment set", "Groups", "Status" },
                mine.Select((x, i) => new[] { (i + 1).ToString(), x.ScheduleText, x.Section, x.Name, data.GroupsText(x), data.DescribeStatus(x) }).ToList());
    }

    private void ManageRequests()
    {
        Input.RunMenu("MY REQUESTS", ShowRequests, new List<(string label, Action action)> { ("Cancel a request", new Action(CancelRequest)) });
    }

    private void CancelRequest()
    {
        var mine = MyRequests();
        if (mine.Count == 0) { Console.WriteLine("\nYou have no requests."); Input.Pause(); return; }

        int? index = Input.AskIndex("\nType the number of the request to cancel (Enter to cancel): ", mine.Count);
        if (index == null) return;

        var request = mine[index.Value];
        if (!Input.Confirm($"Cancel \"{request.Name}\" ({request.Section}, {request.ScheduleText})?")) return;

        Console.WriteLine(data.CancelRequest(request, account, out string error) ? "\nThe request was cancelled." : "\n" + error);
        Input.Pause();
    }

    private void ShowStudents()
    {
        Input.Title("STUDENTS IN MY SECTIONS");
        var mine = data.SectionsOf(account.Username);

        if (mine.Count == 0) Console.WriteLine("  You have no section accounts yet.");
        else
            foreach (var claim in mine.OrderBy(s => s.Section, StringComparer.OrdinalIgnoreCase))
            {
                Console.WriteLine($"{claim.Section}  ({claim.Members.Count} student(s)" + (claim.GroupSize > 0 ? $", about {claim.GroupSize} per group)" : ")"));
                if (claim.Members.Count == 0) Console.WriteLine("  No names yet.");
                else if (claim.GroupSize > 0) Input.PrintGroups(claim);
                else
                    Input.PrintTable(new[] { "No.", "Name" }, claim.Members.Select((m, i) => new[] { (i + 1).ToString(), m }).ToList());
                Console.WriteLine();
            }

        Input.Pause();
    }
}
