using System.ComponentModel.DataAnnotations;

namespace PublicTicketSystem.Models
{
    public enum TicketStatus
    {
        [Display(Name = "Active")]
        Active = 0,

        [Display(Name = "In Progress")]
        InProgress = 1,

        [Display(Name = "Resolved")]
        Resolved = 2
    }
}
