namespace LabTrack;

public enum Role { Admin, Staff, Teacher, Student }

public static class Roles
{
    public static string Name(Role role) => role switch
    {
        Role.Admin => "Lab Operator",
        Role.Staff => "NAS",
        Role.Teacher => "Teacher",
        _ => "Student"
    };
}
