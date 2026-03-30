using System.ComponentModel.DataAnnotations;

namespace TotpAuth.Models.ViewModels;

public class TotpVerifyViewModel
{
    [Required]
    [StringLength(6, MinimumLength = 6, ErrorMessage = "Code must be 6 digits.")]
    public string Code { get; set; } = string.Empty;
}
