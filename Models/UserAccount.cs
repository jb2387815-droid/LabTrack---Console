namespace LabTrack;

public class UserAccount
{
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public Role Role { get; set; }
    public string Password { get; set; } = "";
    public string Section { get; set; } = "";
    public string Lab { get; set; } = "";

    public string DisplayName => FullName.Length > 0 ? FullName : Username;

    public bool CheckPassword(string password) => string.Equals(Password, password ?? "", StringComparison.Ordinal);
}
