using Microsoft.AspNetCore.Identity;

namespace TotpAuth.Models;

public class ApplicationUser : IdentityUser
{
    public string? EncryptedTotpSecret { get; set; }
    public bool IsTotpEnabled { get; set; }
}
