using System;

namespace PublicTicketSystem.Models
{
    public class TicketStar
    {
        public int Id { get; set; }
        public int TicketId { get; set; }
        public string UserId { get; set; } = string.Empty;
        public DateTimeOffset StarredAt { get; set; } = DateTimeOffset.UtcNow;
    }
}