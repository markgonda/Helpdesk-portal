using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace PublicTicketSystem.Models
{
    public class Ticket
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        [Display(Name = "Affected User")]
        public string? AffectedUser { get; set; }

        [Display(Name = "Alternate Contact")]
        public string? AlternateContact { get; set; }

        public TicketClassification Classification { get; set; } = TicketClassification.General;


        public TicketStatus Status { get; set; } = TicketStatus.Active;
        public TicketPriority Priority { get; set; } = TicketPriority.Medium;

        [Display(Name = "Date Created")]
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;


[Display(Name = "Support Group")]
public string SupportGroup { get; set; } = "Help Desk";

[Display(Name = "Last Modified")]
public DateTimeOffset LastModifiedAt { get; set; } = DateTimeOffset.UtcNow;

        public int? ProjectId { get; set; }
        public Project? Project { get; set; }

        public int? SprintId { get; set; }
        public Sprint? Sprint { get; set; }

        public string CreatedByUserId { get; set; } = string.Empty;
        [Display(Name = "Reporter")]
        public ApplicationUser? CreatedByUser { get; set; }

        public string? AssignedToUserId { get; set; }
        [Display(Name = "Assigned User")]
        public ApplicationUser? AssignedToUser { get; set; }

        public List<TicketComment> Comments { get; set; } = new();
        public List<TicketAttachment> Attachments { get; set; } = new();
        // Allow users to star/bookmark tickets for quick access
        public bool IsStarred { get; set; } = false;
    }
}
