namespace MYV.Entities.Users;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Reception = "Reception";
    public const string Patient = "Patient";

    public static readonly string[] All = { Admin, Reception, Patient };
}
