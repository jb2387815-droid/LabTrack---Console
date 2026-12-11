using System.Globalization;
using System.Text;

namespace LabTrack;

public static class FileManager
{
    public static readonly string DataFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LabTrack");

    private static readonly string[] FileNames =
    {
        "equipment.csv", "experiments.csv", "groups.csv", "requirements.csv", "records.csv",
        "accounts.csv", "sections.csv", "sets.csv", "setrequirements.csv", "damages.csv"
    };
    private static readonly string[] Headers =
    {
        "Id,Name,Total,Borrowed,NeedsReplacement,Lab", "Id,Name,Finished,Teacher,Section,Schedule,Released", "Id,ExperimentId,Number,Section",
        "ExperimentId,EquipmentId,QuantityPerGroup", "ExperimentId,GroupId,Returned",
        "Id,Username,FullName,Role,Password,Section,Lab", "Section,Teacher,Lab,Password,Members,GroupSize", "Id,Name,Lab", "SetId,EquipmentId,QuantityPerGroup",
        "ExperimentId,GroupId,EquipmentId,Quantity,Reported,ReportedBy"
    };

    private const int RequiredFiles = 5;

    private const string DateFormat = "yyyy-MM-dd HH:mm";

    private static readonly Encoding Utf8 = new UTF8Encoding(true);

    public static void Save(LabTrackData data)
    {
        Directory.CreateDirectory(DataFolder);

        var equipmentIds = new Dictionary<Equipment, int>();
        var experimentIds = new Dictionary<Experiment, int>();
        var groupIds = new Dictionary<LabGroup, int>();

        var setIds = new Dictionary<ExperimentSet, int>();

        var tables = Headers.Select(h => new List<string> { h }).ToArray();
        var (equipment, experiments, groups, requirements, records) = (tables[0], tables[1], tables[2], tables[3], tables[4]);
        var (accounts, sections, sets, setRequirements) = (tables[5], tables[6], tables[7], tables[8]);
        var damages = tables[9];

        foreach (var e in data.Inventory)
        {
            equipmentIds[e] = equipmentIds.Count + 1;
            equipment.Add(Line(equipmentIds[e], e.Name, e.Total, e.Borrowed, e.NeedsReplacement, e.Lab));
        }

        foreach (var x in data.Experiments)
        {
            experimentIds[x] = experimentIds.Count + 1;
            experiments.Add(Line(experimentIds[x], x.Name, x.Finished, x.Teacher, x.Section, FormatDate(x.Schedule), x.Released));

            foreach (var g in x.Groups)
            {
                groupIds[g] = groupIds.Count + 1;
                groups.Add(Line(groupIds[g], experimentIds[x], g.Number, g.Section));
            }

            foreach (var r in x.Requirements)
                if (equipmentIds.TryGetValue(r.Equipment, out int equipmentId))
                    requirements.Add(Line(experimentIds[x], equipmentId, r.QuantityPerGroup));
        }

        foreach (var r in data.BorrowingRecords)
            if (experimentIds.TryGetValue(r.Experiment, out int experimentId) && groupIds.TryGetValue(r.Group, out int groupId))
            {
                records.Add(Line(experimentId, groupId, r.Returned));

                foreach (var d in r.Damages)
                    if (equipmentIds.TryGetValue(d.Equipment, out int damagedEquipmentId))
                        damages.Add(Line(experimentId, groupId, damagedEquipmentId, d.Quantity, FormatDate(d.Reported), d.ReportedBy));
            }

        foreach (var a in data.Accounts)
            accounts.Add(Line(accounts.Count, a.Username, a.FullName, a.Role.ToString(), a.Password, a.Section, a.Lab));

        foreach (var s in data.Sections)
            sections.Add(Line(s.Section, s.Teacher, s.Lab, s.Password, string.Join(";", s.Members), s.GroupSize));

        foreach (var set in data.ExperimentSets)
        {
            setIds[set] = setIds.Count + 1;
            sets.Add(Line(setIds[set], set.Name, set.Lab));

            foreach (var r in set.Requirements)
                if (equipmentIds.TryGetValue(r.Equipment, out int equipmentId))
                    setRequirements.Add(Line(setIds[set], equipmentId, r.QuantityPerGroup));
        }

        for (int i = 0; i < FileNames.Length; i++)
            File.WriteAllText(Path.Combine(DataFolder, FileNames[i] + ".tmp"), string.Join("\r\n", tables[i]) + "\r\n", Utf8);

        foreach (var name in FileNames)
        {
            string path = Path.Combine(DataFolder, name);
            File.Move(path + ".tmp", path, true);
        }
    }

    private static string FormatDate(DateTime date) =>
        date == DateTime.MinValue ? "" : date.ToString(DateFormat, CultureInfo.InvariantCulture);

    private static string Line(params object[] values) =>
        string.Join(",", values.Select(v => Cell(v is bool b ? (b ? "true" : "false") : Convert.ToString(v, CultureInfo.InvariantCulture))));

    private static string Cell(string text)
    {
        text ??= "";
        bool needsQuotes = text.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 || text != text.Trim();
        return needsQuotes ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
    }

    private const string DataVersion = "LabTrack data version 2";

    public static string MoveOldData(out string problem)
    {
        problem = null;
        string versionFile = Path.Combine(DataFolder, "dataversion.txt");

        try
        {
            if (File.Exists(versionFile) && File.ReadAllText(versionFile).Trim() == DataVersion) return null;

            var oldFiles = FileNames.Select(n => Path.Combine(DataFolder, n)).Where(File.Exists).ToList();
            string archive = null;

            if (oldFiles.Count > 0)
            {
                archive = Path.Combine(DataFolder, "old-data-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                Directory.CreateDirectory(archive);
                foreach (string path in oldFiles)
                    File.Move(path, Path.Combine(archive, Path.GetFileName(path)));
            }

            Directory.CreateDirectory(DataFolder);
            File.WriteAllText(versionFile, DataVersion);
            return archive;
        }
        catch (Exception ex)
        {
            problem = "The old data could not be moved (" + ex.Message + ").";
            return null;
        }
    }

    public static bool InstallSampleData()
    {
        var assembly = typeof(FileManager).Assembly;
        var streams = FileNames.Select(n => assembly.GetManifestResourceStream("SeedData." + n)).ToList();

        try
        {
            if (streams.Any(s => s == null)) return false;

            Directory.CreateDirectory(DataFolder);
            for (int i = 0; i < FileNames.Length; i++)
            {
                using var file = File.Create(Path.Combine(DataFolder, FileNames[i]));
                streams[i].CopyTo(file);
            }
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        finally { foreach (var s in streams) s?.Dispose(); }
    }

    public static LabTrackData Load(out string problem)
    {
        problem = null;
        var paths = FileNames.Select(n => Path.Combine(DataFolder, n)).ToArray();
        if (!paths.Any(File.Exists)) return null;

        try
        {
            var missing = FileNames.Where((n, i) => i < RequiredFiles && !File.Exists(paths[i])).ToList();
            if (missing.Count > 0) throw new FileNotFoundException("missing file(s): " + string.Join(", ", missing));
            return Read(paths);
        }
        catch (Exception ex)
        {

            string backup = Path.Combine(DataFolder, "unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            try
            {
                Directory.CreateDirectory(backup);
                foreach (string p in paths.Where(File.Exists))
                    File.Copy(p, Path.Combine(backup, Path.GetFileName(p)));
            }
            catch { }

            problem = "The saved data files could not be read (" + ex.Message + ").\n\n" +
                      "A copy was kept in:\n" + backup + "\n\nLabTrack will start with fresh data.";
            return null;
        }
    }

    private static LabTrackData Read(string[] paths)
    {
        var data = new LabTrackData();
        var equipment = new Dictionary<int, Equipment>();
        var experiments = new Dictionary<int, Experiment>();
        var groups = new Dictionary<int, LabGroup>();
        var sets = new Dictionary<int, ExperimentSet>();

        foreach (var r in ReadTable(paths[0], Headers[0]))
        {
            var item = new Equipment
            {
                Name = r[1], Total = ToInt(r[2], "equipment.csv"), Borrowed = ToInt(r[3], "equipment.csv"),
                NeedsReplacement = ToInt(r[4], "equipment.csv"), Lab = r[5]
            };
            equipment[ToInt(r[0], "equipment.csv")] = item;
            data.Inventory.Add(item);
        }

        foreach (var r in ReadTable(paths[1], Headers[1], "Id,Name,Finished", new[] { "", "", "", "true" }))
        {
            var experiment = new Experiment
            {
                Name = r[1], Finished = ToBool(r[2], "experiments.csv"), Teacher = r[3], Section = r[4],
                Schedule = ToDate(r[5], "experiments.csv"), Released = ToBool(r[6], "experiments.csv")
            };
            experiments[ToInt(r[0], "experiments.csv")] = experiment;
            data.Experiments.Add(experiment);
        }

        foreach (var r in ReadTable(paths[2], Headers[2]))
        {
            var group = new LabGroup { Number = r[2], Section = r[3] };
            groups[ToInt(r[0], "groups.csv")] = group;
            Find(experiments, r[1], "groups.csv").Groups.Add(group);
        }

        foreach (var r in ReadTable(paths[3], Headers[3]))
            Find(experiments, r[0], "requirements.csv").Requirements.Add(new EquipmentRequirement
            {
                Equipment = Find(equipment, r[1], "requirements.csv"),
                QuantityPerGroup = ToInt(r[2], "requirements.csv")
            });

        foreach (var r in ReadTable(paths[4], Headers[4]))
            data.BorrowingRecords.Add(new BorrowingRecord
            {
                Experiment = Find(experiments, r[0], "records.csv"),
                Group = Find(groups, r[1], "records.csv"),
                Returned = ToBool(r[2], "records.csv")
            });

        var oldStudents = new List<UserAccount>();
        foreach (var r in ReadTable(paths[5], Headers[5], "Id,Username,FullName,Role,Salt,PasswordHash,Section",
                     upgrade: old => new[] { old[0], old[1], old[2], old[3], "labtrack123", old[6], "" }, optional: true))
        {
            var account = new UserAccount
            {
                Username = r[1], FullName = r[2], Role = ToRole(r[3], "accounts.csv"), Password = r[4], Section = r[5], Lab = r[6]
            };

            if (account.Role == Role.Student) oldStudents.Add(account);
            else data.Accounts.Add(account);
        }

        string sectionsHeader = File.Exists(paths[6]) ? File.ReadLines(paths[6]).FirstOrDefault() : null;
        var sectionRows = sectionsHeader == "Section,Teacher,Lab,Password,Members"
            ? ReadTable(paths[6], sectionsHeader).Select(r => r.Append("0").ToArray()).ToList()
            : ReadTable(paths[6], Headers[6], "Section,Teacher,Lab", new[] { "labtrack123", "", "0" }, optional: true);

        foreach (var r in sectionRows)
        {
            var claim = new SectionClaim { Section = r[0], Teacher = r[1], Lab = r[2], Password = r[3], GroupSize = ToInt(r[5], "sections.csv") };
            claim.Members.AddRange(r[4].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            data.Sections.Add(claim);
        }

        foreach (var student in oldStudents)
        {
            var claim = data.Sections.FirstOrDefault(c => string.Equals(c.Section, student.Section, StringComparison.OrdinalIgnoreCase));
            string name = LabTrackData.NormalizeName(student.FullName.Length > 0 ? student.FullName : student.Username).Replace(';', ',');
            if (claim != null && name.Length > 0 && !claim.Members.Contains(name, StringComparer.OrdinalIgnoreCase)) claim.Members.Add(name);
        }
        foreach (var claim in data.Sections) claim.SortMembers();

        foreach (var r in ReadTable(paths[7], Headers[7], optional: true))
        {
            var set = new ExperimentSet { Name = r[1], Lab = r[2] };
            sets[ToInt(r[0], "sets.csv")] = set;
            data.ExperimentSets.Add(set);
        }

        foreach (var r in ReadTable(paths[8], Headers[8], optional: true))
            Find(sets, r[0], "setrequirements.csv").Requirements.Add(new EquipmentRequirement
            {
                Equipment = Find(equipment, r[1], "setrequirements.csv"),
                QuantityPerGroup = ToInt(r[2], "setrequirements.csv")
            });

        foreach (var r in ReadTable(paths[9], Headers[9], optional: true))
        {
            var experiment = Find(experiments, r[0], "damages.csv");
            var group = Find(groups, r[1], "damages.csv");
            var record = data.BorrowingRecords.FirstOrDefault(b => b.Experiment == experiment && b.Group == group)
                         ?? throw new InvalidDataException("damages.csv: a damage report points to a group that was never borrowed");

            record.Damages.Add(new DamageReport
            {
                Equipment = Find(equipment, r[2], "damages.csv"), Quantity = ToInt(r[3], "damages.csv"),
                Reported = ToDate(r[4], "damages.csv"), ReportedBy = r[5]
            });
        }

        return data;
    }

    private static List<string[]> ReadTable(string path, string header, string legacyHeader = null, string[] legacyDefaults = null, bool optional = false, Func<string[], string[]> upgrade = null)
    {
        if (optional && !File.Exists(path)) return new List<string[]>();

        var rows = ParseCsv(File.ReadAllText(path));
        string name = Path.GetFileName(path);

        if (rows.Count == 0) throw new InvalidDataException($"{name}: the first line should be \"{header}\"");

        string first = string.Join(",", rows[0]);
        bool legacy = legacyHeader != null && first == legacyHeader;
        if (first != header && !legacy) throw new InvalidDataException($"{name}: the first line should be \"{header}\"");

        int columns = (legacy ? legacyHeader : header).Split(',').Length;

        rows.RemoveAt(0);
        for (int i = 0; i < rows.Count; i++)
            if (rows[i].Length != columns)
                throw new InvalidDataException($"{name} line {i + 2}: expected {columns} columns but found {rows[i].Length}");

        if (legacy)
            for (int i = 0; i < rows.Count; i++)
                rows[i] = upgrade != null ? upgrade(rows[i]) : rows[i].Concat(legacyDefaults).ToArray();

        return rows;
    }

    private static List<string[]> ParseCsv(string text)
    {
        var rows = new List<string[]>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];

            if (inQuotes)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else if (c == '"') inQuotes = false;
                else cell.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == ',') { row.Add(cell.ToString()); cell.Clear(); }
            else if (c == '\r' || c == '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                if (row.Count == 0 && cell.Length == 0) continue;
                row.Add(cell.ToString());
                cell.Clear();
                rows.Add(row.ToArray());
                row.Clear();
            }
            else cell.Append(c);
        }

        if (inQuotes) throw new FormatException("a quote was opened but never closed");
        if (row.Count > 0 || cell.Length > 0)
        {
            row.Add(cell.ToString());
            rows.Add(row.ToArray());
        }
        return rows;
    }

    private static int ToInt(string text, string file)
    {
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
            throw new InvalidDataException($"{file}: \"{text}\" is not a whole number");
        return number;
    }

    private static DateTime ToDate(string text, string file)
    {
        if (text.Length == 0) return DateTime.MinValue;
        if (!DateTime.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date))
            throw new InvalidDataException($"{file}: \"{text}\" is not a date like 2026-11-20 08:30");
        return date;
    }

    private static Role ToRole(string text, string file)
    {
        if (!Enum.TryParse(text, out Role role) || !Enum.IsDefined(role))
            throw new InvalidDataException($"{file}: \"{text}\" is not a role (Admin, Staff, Teacher or Student)");
        return role;
    }

    private static bool ToBool(string text, string file)
    {
        if (!bool.TryParse(text, out bool value))
            throw new InvalidDataException($"{file}: \"{text}\" should be true or false");
        return value;
    }

    private static T Find<T>(Dictionary<int, T> items, string idText, string file)
    {
        int id = ToInt(idText, file);
        if (!items.TryGetValue(id, out T item))
            throw new InvalidDataException($"{file}: there is no item with id {id}");
        return item;
    }
}
