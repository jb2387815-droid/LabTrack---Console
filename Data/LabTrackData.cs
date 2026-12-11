using System.Text.RegularExpressions;

namespace LabTrack;

public class LabTrackData
{
    public List<Equipment> Inventory { get; set; } = new();
    public List<Experiment> Experiments { get; set; } = new();
    public List<BorrowingRecord> BorrowingRecords { get; set; } = new();
    public List<UserAccount> Accounts { get; set; } = new();
    public List<SectionClaim> Sections { get; set; } = new();
    public List<ExperimentSet> ExperimentSets { get; set; } = new();

    public string LoadProblem { get; private set; }

    public event EventHandler DataChanged;
    public event EventHandler<string> SaveFailed;

    public void SaveData()
    {
        try { FileManager.Save(this); }
        catch (Exception ex) { SaveFailed?.Invoke(this, ex.Message); }
    }

    public static bool LoadSampleDataWhenEmpty = false;

    public void LoadData()
    {
        string archive = FileManager.MoveOldData(out string moveProblem);

        var loaded = FileManager.Load(out string problem);
        LoadProblem = problem;
        if (archive != null)
            LoadProblem = "The data saved by the earlier version was moved to:\n" + archive +
                          "\n\nLabTrack starts empty. (You can delete that folder when you do not need the old data any more.)";
        else if (moveProblem != null)
            LoadProblem = moveProblem;
        Use(loaded);
        bool groupsFixed = SyncAllRequests();

        if (LoadSampleDataWhenEmpty && IsEmpty() && FileManager.InstallSampleData())
        {
            var sample = FileManager.Load(out string sampleProblem);
            if (sample != null) { Use(sample); return; }
            LoadProblem = sampleProblem ?? LoadProblem;
        }

        if (loaded == null || groupsFixed) SaveData();
    }

    private void Use(LabTrackData source)
    {
        Inventory = source?.Inventory ?? new List<Equipment>();
        Experiments = source?.Experiments ?? new List<Experiment>();
        BorrowingRecords = source?.BorrowingRecords ?? new List<BorrowingRecord>();
        Accounts = source?.Accounts ?? new List<UserAccount>();
        Sections = source?.Sections ?? new List<SectionClaim>();
        ExperimentSets = source?.ExperimentSets ?? new List<ExperimentSet>();
    }

    private bool IsEmpty() =>
        Inventory.Count == 0 && Experiments.Count == 0 && Accounts.Count == 0 && Sections.Count == 0 && ExperimentSets.Count == 0;

    public void NotifyChanged()
    {
        SaveData();
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    public static string NormalizeName(string name) => Regex.Replace((name ?? "").Trim(), @"\s+", " ");

    private static string Key(string name) => Regex.Replace(name ?? "", @"\s+", "").ToLowerInvariant();

    public List<Equipment> InventoryOf(LabCourse lab) => Inventory.Where(e => Same(e.Lab, lab.Name)).ToList();

    public Equipment FindEquipment(LabCourse lab, string name)
    {
        string key = Key(name);
        return InventoryOf(lab).FirstOrDefault(e => Key(e.Name) == key);
    }

    public Equipment FindSimilarEquipment(LabCourse lab, string name)
    {
        string key = Key(name);
        if (key.Length == 0) return null;

        return InventoryOf(lab)
            .Select(e => new { Item = e, Other = Key(e.Name) })
            .Where(x => x.Other != key)
            .Select(x => new { x.Item, Distance = EditDistance(key, x.Other), Longest = Math.Max(key.Length, x.Other.Length) })
            .Where(x => x.Distance <= (x.Longest <= 4 ? 0 : x.Longest <= 8 ? 2 : 3))
            .OrderBy(x => x.Distance)
            .Select(x => x.Item)
            .FirstOrDefault();
    }

    private static int EditDistance(string a, string b)
    {
        var prev = Enumerable.Range(0, b.Length + 1).ToArray();
        var cur = new int[b.Length + 1];

        for (int i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            for (int j = 1; j <= b.Length; j++)
                cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (prev, cur) = (cur, prev);
        }
        return prev[b.Length];
    }

    public List<Equipment> Search(LabCourse lab, string keyword)
    {
        keyword = (keyword ?? "").Trim();
        return InventoryOf(lab).Where(e => keyword.Length == 0 || e.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public Equipment AddEquipment(LabCourse lab, string name, int quantity)
    {
        name = NormalizeName(name);
        var item = FindEquipment(lab, name);

        if (item == null) Inventory.Add(item = new Equipment { Name = name, Total = quantity, Lab = lab.Name });
        else item.Total += quantity;

        NotifyChanged();
        return item;
    }

    public bool RemoveEquipment(Equipment equipment, out string error)
    {
        error = !Inventory.Contains(equipment) ? "That equipment is no longer in the inventory."
              : equipment.Borrowed > 0 ? $"{equipment.Name} cannot be removed: {equipment.Borrowed} unit(s) are still borrowed. Mark those groups as returned first."
              : null;
        if (error != null) return false;

        Inventory.Remove(equipment);

        foreach (var set in ExperimentSets) set.Requirements.RemoveAll(r => r.Equipment == equipment);
        foreach (var pending in Experiments.Where(e => !e.Released)) pending.Requirements.RemoveAll(r => r.Equipment == equipment);

        NotifyChanged();
        return true;
    }

    public bool SetNeedsReplacement(Equipment equipment, int count, out string error)
    {
        error = !Inventory.Contains(equipment) ? "That equipment is no longer in the inventory."
              : count < 0 || count > equipment.Total ? $"Enter a number from 0 to {equipment.Total} (the registered quantity)."
              : null;
        if (error != null) return false;

        equipment.NeedsReplacement = count;
        NotifyChanged();
        return true;
    }

    private static bool Same(string a, string b) => string.Equals(NormalizeName(a), NormalizeName(b), StringComparison.OrdinalIgnoreCase);

    public UserAccount FindAccount(string username) => Accounts.FirstOrDefault(a => Same(a.Username, username));

    public List<UserAccount> AccountsOf(LabCourse lab) => Accounts.Where(a => Same(a.Lab, lab.Name)).ToList();

    public UserAccount Authenticate(LabCourse lab, string username, string password)
    {
        var account = FindAccount(username);
        bool inLab = account != null && (Same(account.Lab, lab.Name) || (account.Lab.Length == 0 && account.Role == Role.Admin));
        return inLab && account.CheckPassword(password) ? account : null;
    }

    public UserAccount CreateAccount(UserAccount creator, Role role, LabCourse lab, string username, string fullName, string password, out string error)
    {
        username = NormalizeName(username);
        fullName = NormalizeName(fullName);

        error = role == Role.Student ? "Students do not have their own accounts. The teacher creates a section account for them."
              : username.Length == 0 ? "Enter a username."
              : username.Any(char.IsWhiteSpace) ? "The username cannot contain spaces."
              : FindAccount(username) != null ? "That username is already taken."
              : (password ?? "").Length < 6 ? "The password must be at least 6 characters."
              : null;
        if (error != null) return null;

        var account = new UserAccount { Username = username, FullName = fullName, Role = role, Lab = lab.Name, Password = password };
        Accounts.Add(account);

        NotifyChanged();
        return account;
    }

    public string TeacherName(Experiment experiment) =>
        experiment.Teacher.Length == 0 ? "no teacher" : FindAccount(experiment.Teacher)?.DisplayName ?? experiment.Teacher;

    public SectionClaim FindSectionOwner(string section) => Sections.FirstOrDefault(s => Same(s.Section, section));

    public List<SectionClaim> SectionsOf(string teacher) => Sections.Where(s => Same(s.Teacher, teacher)).ToList();

    public SectionClaim AuthenticateSection(LabCourse lab, string section, string password)
    {
        var claim = FindSectionOwner(section);
        return claim != null && Same(claim.Lab, lab.Name) && claim.CheckPassword(password) ? claim : null;
    }

    public bool AddMember(SectionClaim claim, string name, out string error)
    {
        name = NormalizeName(name);

        error = !Sections.Contains(claim) ? "That section no longer exists."
              : name.Length == 0 ? "Enter your name."
              : name.Contains(';') ? "The name cannot contain a semicolon (;)."
              : claim.Members.Any(m => Same(m, name)) ? $"\"{name}\" is already in the list."
              : null;
        if (error != null) return false;

        claim.Members.Add(name);
        claim.SortMembers();
        SyncGroups(claim);
        NotifyChanged();
        return true;
    }

    public bool RemoveMember(SectionClaim claim, string name)
    {
        bool removed = claim.Members.RemoveAll(m => Same(m, name)) > 0;
        if (removed)
        {
            SyncGroups(claim);
            NotifyChanged();
        }
        return removed;
    }

    public SectionClaim ClaimSection(UserAccount teacher, string section, string password, out string error)
    {
        section = NormalizeName(section);
        var owner = FindSectionOwner(section);

        error = teacher.Role != Role.Teacher ? "Only teachers can register sections."
              : section.Length == 0 ? "Enter the section."
              : owner != null && Same(owner.Teacher, teacher.Username) ? $"You already registered section \"{owner.Section}\"."
              : owner != null ? $"Section \"{owner.Section}\" already belongs to another teacher."
              : (password ?? "").Length < 6 ? "The password must be at least 6 characters."
              : null;
        if (error != null) return null;

        var claim = new SectionClaim { Section = section, Teacher = teacher.Username, Lab = teacher.Lab, Password = password };
        Sections.Add(claim);
        NotifyChanged();
        return claim;
    }

    public bool RemoveSection(SectionClaim claim, out string error)
    {
        error = !Sections.Contains(claim) ? "That section no longer exists."
              : Experiments.Any(x => !x.Finished && Same(x.Teacher, claim.Teacher) && Same(x.Section, claim.Section)) ? "This section still has experiment requests that are not finished. Cancel or finish them first."
              : null;
        if (error != null) return false;

        Sections.Remove(claim);
        NotifyChanged();
        return true;
    }

    public bool SetGroupSize(SectionClaim claim, UserAccount teacher, int size, out string error)
    {
        error = !Sections.Contains(claim) ? "That section no longer exists."
              : !Same(claim.Teacher, teacher.Username) ? "You can only arrange the groups of your own sections."
              : size < 0 ? "Enter 0 or more."
              : size > 0 && claim.Members.Count == 0 ? "No students have added their names yet."
              : size > claim.Members.Count ? $"The section has only {claim.Members.Count} student(s). Enter a number from 1 to {claim.Members.Count}."
              : null;
        if (error != null) return false;

        claim.GroupSize = size;
        SyncGroups(claim);
        NotifyChanged();
        return true;
    }

    public bool ChangeSectionPassword(SectionClaim claim, UserAccount teacher, string password, out string error)
    {
        error = !Sections.Contains(claim) ? "That section no longer exists."
              : !Same(claim.Teacher, teacher.Username) ? "You can only change the password of your own sections."
              : (password ?? "").Length < 6 ? "The password must be at least 6 characters."
              : null;
        if (error != null) return false;

        claim.Password = password;
        NotifyChanged();
        return true;
    }

    public List<ExperimentSet> SetsOf(LabCourse lab) => ExperimentSets.Where(s => Same(s.Lab, lab.Name)).ToList();

    public ExperimentSet FindSet(LabCourse lab, string name) => SetsOf(lab).FirstOrDefault(s => Same(s.Name, name));

    public string LabOf(Experiment experiment) => FindSectionOwner(experiment.Section)?.Lab ?? "";

    public List<Experiment> ExperimentsOf(LabCourse lab) => Experiments.Where(x => Same(LabOf(x), lab.Name)).ToList();

    public ExperimentSet AddExperimentSet(LabCourse lab, string name, List<EquipmentRequirement> requirements, out string error)
    {
        name = NormalizeName(name);

        error = name.Length == 0 ? "Enter the experiment set name."
              : FindSet(lab, name) != null ? $"An experiment set named \"{name}\" already exists."
              : requirements.Count == 0 ? "Choose at least one equipment for this set."
              : requirements.Any(r => !Inventory.Contains(r.Equipment)) ? "Some equipment was removed from the inventory. Close this window and try again."
              : null;
        if (error != null) return null;

        var set = new ExperimentSet { Name = name, Lab = lab.Name, Requirements = requirements };
        ExperimentSets.Add(set);
        NotifyChanged();
        return set;
    }

    public bool RemoveExperimentSet(ExperimentSet set)
    {
        if (!ExperimentSets.Remove(set)) return false;
        NotifyChanged();
        return true;
    }

    public bool CheckAvailability(IEnumerable<EquipmentRequirement> requirements, int groupCount, out string message)
    {
        var problems = requirements
            .Where(r => (long)r.QuantityPerGroup * groupCount > r.Equipment.Available)
            .Select(r => $"{r.Equipment.Name}: need {(long)r.QuantityPerGroup * groupCount} ({r.QuantityPerGroup} x {groupCount} group(s)), only {r.Equipment.Available} available")
            .ToList();

        message = string.Join(Environment.NewLine, problems);
        return problems.Count == 0;
    }

    public const int MaxYearsBack = 3;

    public Experiment RequestExperiment(UserAccount teacher, string section, DateTime schedule, ExperimentSet set, int groupCount, out string error)
    {
        schedule = new DateTime(schedule.Year, schedule.Month, schedule.Day, schedule.Hour, schedule.Minute, 0);
        var claim = FindSectionOwner(section);

        error = teacher.Role != Role.Teacher ? "Only teachers can request an experiment set."
              : claim == null || !Same(claim.Teacher, teacher.Username) ? "Choose one of your own sections (add it first)."
              : set == null || !ExperimentSets.Contains(set) || !Same(set.Lab, teacher.Lab) ? "Choose an experiment set of your lab."
              : set.Requirements.Count == 0 ? "That experiment set has no equipment. Ask the lab operator to prepare it."
              : groupCount < 1 ? "There must be at least 1 group."
              : schedule < DateTime.Now.AddYears(-MaxYearsBack) ? $"The schedule is too far in the past. The earliest allowed date is {DateTime.Now.AddYears(-MaxYearsBack):yyyy-MM-dd}."
              : Experiments.Any(x => !x.Finished && Same(x.Teacher, teacher.Username) && Same(x.Section, claim.Section) && Same(x.Name, set.Name) && x.Schedule == schedule)
                  ? "You already requested this experiment set for this section at this schedule."
              : null;
        if (error != null) return null;

        var experiment = new Experiment
        {
            Name = set.Name, Teacher = teacher.Username, Section = claim.Section, Schedule = schedule,
            Requirements = set.Requirements.Select(r => new EquipmentRequirement { Equipment = r.Equipment, QuantityPerGroup = r.QuantityPerGroup }).ToList(),
            Groups = Enumerable.Range(1, groupCount).Select(n => new LabGroup { Number = n.ToString(), Section = claim.Section }).ToList()
        };
        Experiments.Add(experiment);

        NotifyChanged();
        return experiment;
    }

    public bool CancelRequest(Experiment experiment, UserAccount teacher, out string error)
    {
        error = !Experiments.Contains(experiment) ? "That request no longer exists."
              : !Same(experiment.Teacher, teacher.Username) ? "You can only cancel your own requests."
              : experiment.Released ? "The equipment was already released, so this request cannot be cancelled."
              : null;
        if (error != null) return false;

        Experiments.Remove(experiment);
        NotifyChanged();
        return true;
    }

    public bool ReleaseExperiment(Experiment experiment, out string error)
    {
        error = null;

        var claim = FindSectionOwner(experiment.Section);
        if (claim != null && Same(claim.Teacher, experiment.Teacher)) SyncGroups(claim);

        if (!Experiments.Contains(experiment)) error = "That request no longer exists.";
        else if (experiment.Released) error = "This request was already released.";
        else if (experiment.Requirements.Count == 0) error = "This experiment set has no equipment left (it was removed from the inventory).";
        else if (!CheckAvailability(experiment.Requirements, experiment.Groups.Count, out string stockProblem))
            error = "Not enough available stock to release this request:\n\n" + stockProblem;

        if (error != null) return false;

        experiment.Released = true;
        BorrowingRecords.AddRange(experiment.Groups.Select(g => new BorrowingRecord { Experiment = experiment, Group = g }));

        foreach (var req in experiment.Requirements)
            req.Equipment.Borrowed += req.QuantityPerGroup * experiment.Groups.Count;

        NotifyChanged();
        return true;
    }

    public string DescribeStatus(Experiment experiment)
    {
        if (experiment.Finished) return "Finished";
        if (!experiment.Released) return "Requested";

        var records = BorrowingRecords.Where(r => r.Experiment == experiment).ToList();
        return $"Borrowed ({records.Count(r => r.Returned)} of {records.Count} groups returned)";
    }

    public int GroupsOf(SectionClaim claim) => claim.GroupSize > 0 ? claim.ArrangedGroups().Count : 0;

    private bool SyncGroups(SectionClaim claim)
    {
        int count = GroupsOf(claim);
        if (count == 0) return false;

        bool changed = false;
        foreach (var request in Experiments.Where(e => !e.Finished && !e.Released && Same(e.Teacher, claim.Teacher) && Same(e.Section, claim.Section)))
        {
            while (request.Groups.Count > count) { request.Groups.RemoveAt(request.Groups.Count - 1); changed = true; }
            while (request.Groups.Count < count)
            {
                request.Groups.Add(new LabGroup { Number = (request.Groups.Count + 1).ToString(), Section = request.Section });
                changed = true;
            }
        }
        return changed;
    }

    private bool SyncAllRequests()
    {
        bool changed = false;
        foreach (var claim in Sections) changed |= SyncGroups(claim);

        foreach (var request in Experiments.ToList())
        {
            int missing = MissingGroups(request);
            if (missing > 0 && CheckAvailability(request.Requirements, missing, out _))
            {
                RegisterGroups(request, missing);
                changed = true;
            }
        }
        return changed;
    }

    private void RegisterGroups(Experiment experiment, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var group = new LabGroup { Number = (experiment.Groups.Count + 1).ToString(), Section = experiment.Section };
            experiment.Groups.Add(group);
            BorrowingRecords.Add(new BorrowingRecord { Experiment = experiment, Group = group });
        }

        foreach (var req in experiment.Requirements)
            req.Equipment.Borrowed += req.QuantityPerGroup * count;
    }

    public int MissingGroups(Experiment experiment)
    {
        if (experiment.Finished || !experiment.Released) return 0;

        var claim = FindSectionOwner(experiment.Section);
        if (claim == null || !Same(claim.Teacher, experiment.Teacher)) return 0;

        return Math.Max(0, GroupsOf(claim) - experiment.Groups.Count);
    }

    public string GroupsText(Experiment experiment)
    {
        int missing = MissingGroups(experiment);
        return missing > 0 ? $"{experiment.Groups.Count} ({experiment.Groups.Count + missing} in the section)" : experiment.Groups.Count.ToString();
    }

    public bool ReleaseMissingGroups(Experiment experiment, out string error)
    {
        int missing = Experiments.Contains(experiment) ? MissingGroups(experiment) : 0;

        error = !Experiments.Contains(experiment) ? "That request no longer exists."
              : !experiment.Released ? "This request is not released yet. When you release it, all the groups of its section are included."
              : missing == 0 ? "This request already has all the groups of its section."
              : !CheckAvailability(experiment.Requirements, missing, out string stockProblem) ? "Not enough available stock for the extra group(s):\n\n" + stockProblem
              : null;
        if (error != null) return false;

        RegisterGroups(experiment, missing);

        NotifyChanged();
        return true;
    }

    public bool MarkGroupReturned(BorrowingRecord record)
    {
        bool done = record.MarkReturned();
        if (done) NotifyChanged();
        return done;
    }

    public bool ReportDamage(BorrowingRecord record, Equipment equipment, int quantity, UserAccount reporter, out string error)
    {
        var requirement = record.Experiment?.Requirements.FirstOrDefault(r => r.Equipment == equipment);
        int already = requirement == null ? 0 : record.DamagedUnits(equipment);

        error = !BorrowingRecords.Contains(record) ? "That group no longer exists."
              : record.Experiment.Finished ? "This experiment is already finished. Mark the damage before finishing it."
              : requirement == null ? "That equipment is not part of this experiment."
              : !Inventory.Contains(equipment) ? "That equipment is no longer in the inventory."
              : quantity < 1 ? "Enter at least 1 damaged unit."
              : already + quantity > requirement.QuantityPerGroup
                  ? $"Each group has {requirement.QuantityPerGroup} {equipment.Name}" + (already > 0 ? $" and {already} already marked damaged." : ".") + $" You can mark at most {requirement.QuantityPerGroup - already} more."
              : null;
        if (error != null) return false;

        record.Damages.Add(new DamageReport
        {
            Equipment = equipment, Quantity = quantity, Reported = DateTime.Now,
            ReportedBy = reporter.Username
        });

        if (!record.Returned) equipment.Borrowed = Math.Max(0, equipment.Borrowed - quantity);
        equipment.NeedsReplacement = Math.Min(equipment.Total, equipment.NeedsReplacement + quantity);

        NotifyChanged();
        return true;
    }

    public bool SettleDamage(BorrowingRecord record, DamageReport report, bool replacedInStock, out string error)
    {
        error = !BorrowingRecords.Contains(record) || !record.Damages.Contains(report) ? "That damage report no longer exists."
              : !record.Returned ? "That group has not returned its equipment yet. Mark the group as returned first."
              : null;
        if (error != null) return false;

        record.Damages.Remove(report);

        if (replacedInStock && Inventory.Contains(report.Equipment))
            report.Equipment.NeedsReplacement = Math.Max(0, report.Equipment.NeedsReplacement - report.Quantity);

        NotifyChanged();
        return true;
    }

    public List<(DamageReport report, BorrowingRecord record)> DamageReportsOf(LabCourse lab) =>
        BorrowingRecords.Where(r => Same(LabOf(r.Experiment), lab.Name))
                        .SelectMany(r => r.Damages.Select(d => (report: d, record: r)))
                        .OrderByDescending(x => x.report.Reported).ToList();

    public bool FinishExperiment(Experiment experiment, out string error)
    {
        error = !experiment.Released ? "This request has not been released yet."
              : BorrowingRecords.Any(r => r.Experiment == experiment && !r.Returned) ? "Some groups have not returned their equipment yet."
              : null;
        if (error != null) return false;

        experiment.Finished = true;
        NotifyChanged();
        return true;
    }
}
