using System.ComponentModel.DataAnnotations;

namespace StudentTrackingSystem.PL.DTOs
{
    public class ResetPasswordDTO
    {
        [Required(ErrorMessage = "Password Is Required")]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; } = string.Empty;



        [Required(ErrorMessage = "Password Is Required")]
        [DataType(DataType.Password)]
        [Compare(nameof(NewPassword), ErrorMessage = "Confirm Password dose'nt match the password !!")]
        public string ConfirmPassword { get; set; } = string.Empty;

    }
}
