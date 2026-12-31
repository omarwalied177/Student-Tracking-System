using System.ComponentModel.DataAnnotations;

namespace StudentTrackingSystem.PL.DTOs
{
    public class SignInDTO
    {
        [Required(ErrorMessage = " Email Is Required")]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password Is Required")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;


        public bool RememberMy { get; set; }

    }
}
