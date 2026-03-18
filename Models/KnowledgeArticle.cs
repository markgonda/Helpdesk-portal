using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace PublicTicketSystem.Models
{
    public class KnowledgeArticle
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty; // HTML
        public string? Category { get; set; }
        // The property mapped to the DB column (timestamp with time zone).
        public DateTimeOffset CreatedAt { get; set; }

        // Keep a legacy/alias property `CreatedAtUtc` so code that references it keeps working.
        // This alias is not mapped by EF and simply proxies the mapped `CreatedAt` property.
        [NotMapped]
        public DateTimeOffset CreatedAtUtc
        {
            get => CreatedAt;
            set => CreatedAt = value;
        }
        public string? CreatedByUserId { get; set; }
    }
}
