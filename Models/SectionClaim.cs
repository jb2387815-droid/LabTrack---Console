namespace LabTrack;

public class SectionClaim
{
    public string Section { get; set; } = "";
    public string Teacher { get; set; } = "";
    public string Lab { get; set; } = "";
    public string Password { get; set; } = "";
    public List<string> Members { get; set; } = new();

    public int GroupSize { get; set; }

    public int Leftover => GroupSize < 1 || Members.Count < GroupSize ? 0 : Members.Count % GroupSize;

    public bool LeftoverFormsOwnGroup => Leftover >= 2 && Leftover == GroupSize - 1;

    public List<List<string>> ArrangedGroups()
    {
        if (GroupSize < 1 || Members.Count == 0) return new List<List<string>>();

        int complete = Math.Max(1, Members.Count / GroupSize);
        var groups = Enumerable.Range(0, complete).Select(g => Members.Skip(g * GroupSize).Take(GroupSize).ToList()).ToList();

        var leftovers = Members.Skip(complete * GroupSize).ToList();
        if (LeftoverFormsOwnGroup) groups.Add(leftovers);
        else
            for (int i = 0; i < leftovers.Count; i++) groups[i % complete].Add(leftovers[i]);

        foreach (var group in groups) group.Sort(StringComparer.InvariantCultureIgnoreCase);
        return groups;
    }

    public bool CheckPassword(string password) => string.Equals(Password, password ?? "", StringComparison.Ordinal);

    public void SortMembers() => Members.Sort(StringComparer.InvariantCultureIgnoreCase);

    public override string ToString() => Section;
}
