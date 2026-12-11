namespace LabTrack;

public class MainMenu
{
    public LabTrackData data;

    public MainMenu(LabTrackData data)
    {
        this.data = data;
    }

    public void Run()
    {
        var items = new List<(string label, Action action)>();
        foreach (var lab in LabCourse.All)
        {
            var l = lab;
            items.Add((l.Name, () => EnterLab(l)));
        }

        Input.RunMenu("LABTRACK - ENGINEERING LABS", () =>
        {
            Console.WriteLine("  Choose your lab. Every lab has its own Lab Operators, NAS, Teachers, Students and equipment.");
            if (data.Accounts.Count == 0)
                Console.WriteLine("  No accounts yet. Choose a lab, then \"Create account\" and make the first Lab Operator account.");
        }, items, "Exit");
    }

    private void EnterLab(LabCourse lab)
    {
        var items = new List<(string label, Action action)>
        {
            ("Sign in", () => SignIn(lab)),
            ("Create account", () => AccountMenu.Create(data, null, lab))
        };

        Input.RunMenu(lab.Name.ToUpper() + " - SIGN IN", () =>
        {
            Console.WriteLine("  Accounts: Lab Operator, NAS and Teacher.  Students: choose Sign in, then type your section and the section password.");
            if (data.AccountsOf(lab).Count == 0)
                Console.WriteLine("  No accounts in this lab yet. Choose \"Create account\" and make the first Lab Operator account.");
        }, items);
    }

    private void SignIn(LabCourse lab)
    {
        Input.Title("SIGN IN - " + lab.Name.ToUpper());
        string name = Input.Ask("Username, or your section if you are a student (Enter to cancel): ");
        if (name.Length == 0) return;

        string password = Input.AskPassword("Password: ");

        var account = data.Authenticate(lab, name, password);
        if (account != null)
        {
            if (account.Role == Role.Teacher) new TeacherMenu(data, account, lab).Run();
            else new LabOperatorMenu(data, account, lab).Run();
            return;
        }

        var section = data.AuthenticateSection(lab, name, password);
        if (section != null) { new StudentMenu(data, section, lab).Run(); return; }

        Console.WriteLine($"\nThe username / section or the password is wrong, or it does not belong to the {lab.Name}.");
        Input.Pause();
    }
}
