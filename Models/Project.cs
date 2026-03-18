using System;
using System.Collections.Generic;

namespace PublicTicketSystem.Models
{
    public class Project
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

        public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
        public ICollection<Sprint> Sprints { get; set; } = new List<Sprint>();
    }
}
