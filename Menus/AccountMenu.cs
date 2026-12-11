namespace LabTrack;

internal static class AccountMenu
{

    public static UserAccount Create(LabTrackData data, UserAccount creator, LabCourse lab)
    {
        Input.Title("CREATE ACCOUNT - " + lab.Name.ToUpper());

        var roles = new List<Role> { Role.Admin, Role.Staff, Role.Teacher };

        Console.WriteLine("Account type:");
        for (int i = 0; i < roles.Count; i++) Console.WriteLine($"  {i + 1}. {Roles.Name(roles[i])}");

        int? index = Input.AskIndex("Choose (Enter to cancel): ", roles.Count);
        if (index == null) return null;
        var role = roles[index.Value];

        string username = Input.Ask("\nUsername (Enter to cancel): ");
        if (username.Length == 0) return null;

        string fullName = Input.Ask("Full name: ");
        string password = Input.AskPassword("Password (at least 6 characters): ");
        string confirm = Input.AskPassword("Type the password again: ");
        if (password != confirm)
        {
            Console.WriteLine("\nThe two passwords are not the same.");
            Input.Pause();
            return null;
        }

        var account = data.CreateAccount(creator, role, lab, username, fullName, password, out string error);
        Console.WriteLine(account == null ? "\n" + error : $"\nThe {Roles.Name(role)} account \"{account.Username}\" was created in the {lab.Name}.");
        Input.Pause();
        return account;
    }

    public static void ShowAll(LabTrackData data, LabCourse lab)
    {
        Console.WriteLine("ALL ACCOUNTS - " + lab.Name.ToUpper());
        Input.PrintTable(new[] { "No.", "Username", "Name", "Account type" },
            data.AccountsOf(lab).OrderBy(a => a.Role).ThenBy(a => a.Username)
                .Select((a, i) => new[] { (i + 1).ToString(), a.Username, a.FullName, Roles.Name(a.Role) }).ToList());
    }
}
