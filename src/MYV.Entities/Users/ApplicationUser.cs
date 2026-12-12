using Microsoft.AspNetCore.Identity;
using MYV.Entities.Patients;

namespace MYV.Entities.Users;

public class ApplicationUser : IdentityUser
{
    public Patient? Patient { get; set; }
}
