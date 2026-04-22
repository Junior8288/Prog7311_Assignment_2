using System.ComponentModel.DataAnnotations;

namespace TechMove2.Models
{
    public class Client
    {
        public int Id { get; set; }

        [Required, MaxLength(150)]
        [Display(Name = "Client Name")]
        public string Name { get; set; } = string.Empty;

        [Required, MaxLength(200)]
        [Display(Name = "Contact Details")]
        public string ContactDetails { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        [Display(Name = "Region")]
        public string Region { get; set; } = string.Empty;

        // Navigation
        public ICollection<Contract> Contracts { get; set; } = new List<Contract>();
    }
}
