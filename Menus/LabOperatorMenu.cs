namespace LabTrack;

public class LabOperatorMenu
{
    private readonly LabTrackData data;
    private readonly UserAccount account;
    private readonly bool isAdmin;
    private readonly LabCourse lab;

    public LabOperatorMenu(LabTrackData data, UserAccount account, LabCourse lab)
    {
        this.data = data;
        this.account = account;
        this.lab = lab;
        isAdmin = account.Role == Role.Admin;
    }

    private List<Equipment> Inventory => data.InventoryOf(lab);
    private List<ExperimentSet> Sets => data.SetsOf(lab);

    public void Run()
    {
        var items = new List<(string label, Action action)>
        {
            ("Search equipment", () => { SearchInventory(Input.Ask("Search for: ")); Input.Pause(); })
        };

        if (isAdmin)
        {
            items.Add(("Add equipment", new Action(AddEquipment)));
            items.Add(("Remove equipment", new Action(RemoveEquipment)));
            items.Add(("Set how many units need replacement", new Action(SetReplacement)));
        }

        items.Add(("Experiment requests (mark released / returned / damaged / finish)", new Action(ManageRequests)));
        items.Add(("Damage reports (what groups damaged / remove paid or replaced)", new Action(ManageDamageReports)));
        items.Add(("Experiment sets", new Action(ManageSets)));

        if (isAdmin) items.Add(("Accounts (create / list)", new Action(ManageAccounts)));

        Input.RunMenu((isAdmin ? "LAB OPERATOR'S ACCOUNT" : "NAS ACCOUNT") + " - " + lab.Name.ToUpper(), () => SearchInventory(""), items, "Sign out");
    }

    public List<Equipment> SearchInventory(string keyword)
    {
        Console.WriteLine("REGISTERED EQUIPMENTS - " + lab.Name.ToUpper());
        var found = data.Search(lab, keyword);

        if (found.Count == 0)
            Console.WriteLine(Inventory.Count == 0
                ? (isAdmin ? "  No equipment registered yet. Choose Add equipment." : "  No equipment registered yet. The lab operator registers the equipment.")
                : "  Nothing found.");
        else if (isAdmin)
            Input.PrintTable(new[] { "No.", "Equipments", "Registered Quantity", "Borrowed", "Needs Replacement", "Available" },
                found.Select((e, i) => new[] { (i + 1).ToString(), e.Name, e.Total.ToString(), e.Borrowed.ToString(), e.NeedsReplacement.ToString(), e.Available.ToString() }).ToList());
        else
            Input.PrintTable(new[] { "No.", "Equipments", "Registered Quantity", "Borrowed", "Available" },
                found.Select((e, i) => new[] { (i + 1).ToString(), e.Name, e.Total.ToString(), e.Borrowed.ToString(), e.Available.ToString() }).ToList());
        return found;
    }

    public void AddEquipment()
    {
        string name = Input.Ask("\nEquipment name (Enter to cancel): ");
        if (name.Length == 0) return;

        int? qty = Input.AskNumber("Registered quantity: ");
        if (qty == null) return;

        var existing = data.FindEquipment(lab, name);
        var similar = existing == null ? data.FindSimilarEquipment(lab, name) : null;
        if (similar != null)
        {
            Console.WriteLine($"\n\"{name}\" looks like \"{similar.Name}\", which is already registered ({similar.Total}).");

            string answer;
            do answer = Input.Ask("  y = same equipment, n = different equipment, c = cancel: ").ToLower();
            while (answer != "y" && answer != "n" && answer != "c");

            if (answer == "c") return;
            if (answer == "y") { name = similar.Name; existing = similar; }
        }

        int before = existing?.Total ?? 0;
        string existingName = existing?.Name;

        data.AddEquipment(lab, name, qty.Value);

        Console.WriteLine(existingName != null
            ? $"\n\"{existingName}\" was already registered, so {qty.Value} was added to it.\nRegistered quantity: {before} + {qty.Value} = {before + qty.Value}"
            : $"\n\"{name}\" was added with {qty.Value} registered.");
        Input.Pause();
    }

    private Equipment PickEquipment(string question)
    {
        if (Inventory.Count == 0)
        {
            Console.WriteLine("\nThere is no equipment yet.");
            Input.Pause();
            return null;
        }

        int? pick = Input.AskIndex(question, Inventory.Count);
        return pick == null ? null : Inventory[pick.Value];
    }

    public void RemoveEquipment()
    {
        var equipment = PickEquipment("\nType the number of the equipment to remove (Enter to cancel): ");
        if (equipment == null) return;

        if (!Input.Confirm($"Remove \"{equipment.Name}\" ({equipment.Total} registered)? It will also be taken out of every experiment set that uses it."))
            return;

        Console.WriteLine(data.RemoveEquipment(equipment, out string error) ? "\nRemoved." : "\n" + error);
        Input.Pause();
    }

    public void SetReplacement()
    {
        var equipment = PickEquipment("\nType the number of the equipment (Enter to cancel): ");
        if (equipment == null) return;

        int? units = Input.AskNumber($"How many units of \"{equipment.Name}\" need replacement (0 to {equipment.Total})? ", 0);
        if (units == null) return;

        Console.WriteLine(data.SetNeedsReplacement(equipment, units.Value, out string error)
            ? $"\n{equipment.Name}: {units.Value} unit(s) need replacement. Available now: {equipment.Available}."
            : "\n" + error);
        Input.Pause();
    }

    private List<Experiment> ActiveRequests() => data.ExperimentsOf(lab).Where(x => !x.Finished).OrderBy(x => x.Schedule).ToList();

    private List<BorrowingRecord> RecordsOf(Experiment experiment) =>
        data.BorrowingRecords.Where(r => r.Experiment == experiment).ToList();

    private void ShowRequests()
    {
        Console.WriteLine("EXPERIMENT REQUESTS FROM TEACHERS");
        var active = ActiveRequests();
        if (active.Count == 0) Console.WriteLine("  No experiment requests from teachers yet.");

        for (int i = 0; i < active.Count; i++)
        {
            var x = active[i];
            Console.WriteLine($"\n  [{i + 1}] {x.Name}  -  {data.TeacherName(x)}  -  Section {(x.Section.Length > 0 ? x.Section : "-")}  -  {x.ScheduleText}");
            Console.WriteLine("      Per group: " + string.Join(", ", x.Requirements.Select(r => $"{r.Equipment.Name} x{r.QuantityPerGroup}")));

            if (!x.Released)
            {
                int groups = x.Groups.Count;
                Console.WriteLine($"      REQUESTED - {groups} group(s). Total to prepare: " +
                                  string.Join(", ", x.Requirements.Select(r => $"{r.Equipment.Name} x{(long)r.QuantityPerGroup * groups}")));
                if (!data.CheckAvailability(x.Requirements, groups, out string shortage))
                    Console.WriteLine("      Not enough stock right now: " + shortage.Replace(Environment.NewLine, "; "));
                continue;
            }

            Input.PrintTable(new[] { "No.", "Group No.", "Section", "Status", "Damaged" },
                RecordsOf(x).Select((r, n) => new[] { (n + 1).ToString(), r.Group.Number, r.Group.Section, r.Status, r.DamagedText }).ToList());

            int missing = data.MissingGroups(x);
            if (missing > 0)
                Console.WriteLine($"      Section {x.Section} now has {x.Groups.Count + missing} group(s), but only {x.Groups.Count} got equipment. " +
                                  $"Choose \"Mark a request as released\" for this request to register the other {missing}.");
        }
    }

    private void ManageRequests()
    {
        var items = new List<(string label, Action action)>
        {
            ("Mark a request as released (all its groups become borrowed)", new Action(ReleaseRequest)),
            ("Mark a group as returned", new Action(ReturnAGroup)),
            ("Mark equipment of a group as damaged", new Action(MarkDamaged)),
            ("Finish an experiment", new Action(FinishExperiment))
        };
        Input.RunMenu("EXPERIMENT REQUESTS", ShowRequests, items);
    }

    private Experiment PickRequest()
    {
        var active = ActiveRequests();
        if (active.Count == 0) { Console.WriteLine("\nThere are no experiment requests yet."); Input.Pause(); return null; }

        int? index = Input.AskIndex("\nExperiment number (Enter to cancel): ", active.Count);
        return index == null ? null : active[index.Value];
    }

    private void ReleaseRequest()
    {
        var experiment = PickRequest();
        if (experiment == null) return;

        if (experiment.Released)
        {
            int missing = data.MissingGroups(experiment);
            if (missing == 0) { Console.WriteLine("\nThat request was already released, with all the groups of its section."); Input.Pause(); return; }

            Console.WriteLine(data.ReleaseMissingGroups(experiment, out string extraError)
                ? $"\n{missing} more group(s) of {experiment.Section} were registered and marked as borrowed ({experiment.Groups.Count} group(s) in all)."
                : "\n" + extraError);
            Input.Pause();
            return;
        }

        Console.WriteLine(data.ReleaseExperiment(experiment, out string error)
            ? $"\n\"{experiment.Name}\" for {data.TeacherName(experiment)} is released: all {experiment.Groups.Count} group(s) are now marked as borrowed."
            : "\n" + error);
        Input.Pause();
    }

    private void ReturnAGroup()
    {
        var experiment = PickRequest();
        if (experiment == null) return;

        if (!experiment.Released) { Console.WriteLine("\nThat request is not released yet, so nothing is borrowed."); Input.Pause(); return; }

        var records = RecordsOf(experiment);
        int? number = Input.AskIndex("Group number in the table (Enter to cancel): ", records.Count);
        if (number == null) return;

        var record = records[number.Value];
        if (record.Returned)
        {
            Console.WriteLine("That group already returned its equipment.");
            Input.Pause();
            return;
        }

        MarkGroupReturned(record);
        Console.WriteLine($"Group {record.Group.Number} ({record.Group.Section}) is marked as returned.");
        Input.Pause();
    }

    public void MarkGroupReturned(BorrowingRecord record) => data.MarkGroupReturned(record);

    private void MarkDamaged()
    {
        var experiment = PickRequest();
        if (experiment == null) return;

        if (!experiment.Released) { Console.WriteLine("\nThat request is not released yet, so no group has equipment."); Input.Pause(); return; }

        var records = RecordsOf(experiment);
        int? number = Input.AskIndex("Group number in the table (Enter to cancel): ", records.Count);
        if (number == null) return;
        var record = records[number.Value];

        if (experiment.Requirements.Count == 0) { Console.WriteLine("\nThis experiment has no equipment left."); Input.Pause(); return; }

        Console.WriteLine($"\nGroup {record.Group.Number} ({record.Group.Section}) - equipment of \"{experiment.Name}\":");
        Input.PrintTable(new[] { "No.", "Equipment", "Per group", "Already damaged" },
            experiment.Requirements.Select((r, i) => new[] { (i + 1).ToString(), r.Equipment.Name, r.QuantityPerGroup.ToString(), record.DamagedUnits(r.Equipment).ToString() }).ToList());

        int? pick = Input.AskIndex("\nType the number of the damaged equipment (Enter to cancel): ", experiment.Requirements.Count);
        if (pick == null) return;
        var requirement = experiment.Requirements[pick.Value];

        int? quantity = Input.AskNumber($"How many {requirement.Equipment.Name} were damaged? ", 1);
        if (quantity == null) return;

        if (!data.ReportDamage(record, requirement.Equipment, quantity.Value, account, out string error))
        {
            Console.WriteLine("\n" + error);
            Input.Pause();
            return;
        }

        var item = requirement.Equipment;
        Console.WriteLine($"\nGroup {record.Group.Number} ({record.Group.Section}): {quantity.Value} {item.Name} marked as damaged.");
        Console.WriteLine($"{item.Name} now: {item.NeedsReplacement} need replacement, {item.Available} available.");
        Input.Pause();
    }

    private List<(DamageReport report, BorrowingRecord record)> ShowDamageReports()
    {
        Input.Title("DAMAGE REPORTS - " + lab.Name.ToUpper());
        var reports = data.DamageReportsOf(lab);

        if (reports.Count == 0) { Console.WriteLine("  No damaged equipment was reported yet."); return reports; }

        Input.PrintTable(new[] { "No.", "Date", "Experiment", "Section", "Group", "Equipment", "Qty", "Marked by", "Group returned" },
            reports.Select((x, i) => new[]
            {
                (i + 1).ToString(),
                x.report.Reported == DateTime.MinValue ? "-" : x.report.Reported.ToString("yyyy-MM-dd HH:mm"),
                x.record.Experiment.Name, x.record.Group.Section, x.record.Group.Number,
                x.report.Equipment.Name, x.report.Quantity.ToString(), x.report.ReportedBy,
                x.record.Returned ? "Yes" : "No"
            }).ToList());

        Console.WriteLine($"\n  Total damaged units reported: {reports.Sum(x => x.report.Quantity)}");
        return reports;
    }

    private void ManageDamageReports()
    {
        while (true)
        {
            var reports = ShowDamageReports();
            if (reports.Count == 0) { Input.Pause(); return; }

            int? pick = Input.AskIndex("\nType the number of a report that was PAID or REPLACED to remove it (Enter to go back): ", reports.Count);
            if (pick == null) return;

            var (report, record) = reports[pick.Value];
            Console.WriteLine($"\nGroup {record.Group.Number} ({record.Group.Section}) - {report.Quantity} {report.Equipment.Name}, from \"{record.Experiment.Name}\".");

            if (!record.Returned)
            {
                Console.WriteLine("That group has not returned its equipment yet. Mark the group as returned first.");
                Input.Pause();
                continue;
            }

            bool replaced = Input.Confirm("Did the group BUY the equipment to replace it? (Choose n if they only paid money)");
            string effect = replaced
                ? $"The {report.Quantity} {report.Equipment.Name} will not count as \"needs replacement\" any more."
                : "The units stay in \"needs replacement\" until you lower it with \"Set how many units need replacement\".";
            if (!Input.Confirm($"Remove this report? {effect}")) continue;

            if (!data.SettleDamage(record, report, replaced, out string error)) { Console.WriteLine("\n" + error); Input.Pause(); continue; }

            Console.WriteLine($"\nReport removed. {report.Equipment.Name} now: {report.Equipment.NeedsReplacement} need replacement, {report.Equipment.Available} available.");
            Input.Pause();
        }
    }

    private void FinishExperiment()
    {
        var experiment = PickRequest();
        if (experiment == null) return;

        Console.WriteLine(data.FinishExperiment(experiment, out string error)
            ? $"\n\"{experiment.Name}\" is finished and removed from the list."
            : "\n" + error + " Mark every group as returned first.");
        Input.Pause();
    }

    private void ShowSets()
    {
        Console.WriteLine("EXPERIMENT SETS");
        if (Sets.Count == 0)
            Console.WriteLine(isAdmin ? "  No experiment sets yet. Choose Create an experiment set." : "  No experiment sets yet. The lab operator prepares them.");
        else
            Input.PrintTable(new[] { "No.", "Experiment set", "What each group needs" },
                Sets.Select((s, i) => new[]
                {
                    (i + 1).ToString(), s.Name,
                    s.Requirements.Count == 0 ? "(no equipment left)" : string.Join(", ", s.Requirements.Select(r => $"{r.Equipment.Name} x{r.QuantityPerGroup}"))
                }).ToList());
    }

    private void ManageSets()
    {
        var items = new List<(string label, Action action)>();
        if (isAdmin)
        {
            items.Add(("Create an experiment set", new Action(CreateSet)));
            items.Add(("Remove an experiment set", new Action(RemoveSet)));
        }
        Input.RunMenu("EXPERIMENT SETS", ShowSets, items);
    }

    private void CreateSet()
    {
        if (Inventory.Count == 0) { Console.WriteLine("\nRegister equipment first. An experiment set is made of equipment."); Input.Pause(); return; }

        string name = Input.Ask("\nExperiment set name (Enter to cancel): ");
        if (name.Length == 0) return;

        var requirements = new List<EquipmentRequirement>();
        while (true)
        {
            Console.WriteLine();
            SearchInventory("");
            int? pick = Input.AskIndex("\nType the number of an equipment this experiment uses (Enter when you are done): ", Inventory.Count);
            if (pick == null) break;

            var equipment = Inventory[pick.Value];
            int? qty = Input.AskNumber($"How many {equipment.Name} does each group need? ");
            if (qty == null) continue;

            var existing = requirements.FirstOrDefault(r => r.Equipment == equipment);
            if (existing != null) existing.QuantityPerGroup = qty.Value;
            else requirements.Add(new EquipmentRequirement { Equipment = equipment, QuantityPerGroup = qty.Value });

            Console.WriteLine("\n  Chosen so far:");
            Input.PrintTable(new[] { "Equipments", "Quantity (per group)" },
                requirements.Select(r => new[] { r.Equipment.Name, r.QuantityPerGroup.ToString() }).ToList());
        }

        var set = data.AddExperimentSet(lab, name, requirements, out string error);
        Console.WriteLine(set == null ? "\n" + error : $"\nThe experiment set \"{set.Name}\" was saved.");
        Input.Pause();
    }

    private void RemoveSet()
    {
        if (Sets.Count == 0) { Console.WriteLine("\nThere are no experiment sets."); Input.Pause(); return; }

        int? index = Input.AskIndex("\nType the number of the set to remove (Enter to cancel): ", Sets.Count);
        if (index == null) return;

        var set = Sets[index.Value];
        if (!Input.Confirm($"Remove \"{set.Name}\"? Requests that teachers already made for it are not changed.")) return;

        data.RemoveExperimentSet(set);
        Console.WriteLine("\nRemoved.");
        Input.Pause();
    }

    private void ManageAccounts()
    {
        var items = new List<(string label, Action action)> { ("Create an account", () => AccountMenu.Create(data, account, lab)) };
        Input.RunMenu("ACCOUNTS - " + lab.Name.ToUpper(), () => AccountMenu.ShowAll(data, lab), items);
    }
}
