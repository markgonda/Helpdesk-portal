using System;

namespace PublicTicketSystem.Models
{
    // Represents an item shown in the "Viewed" tab on the For You feed.
    // Can be a Ticket or a Knowledge Article.
    public class ForYouViewedItem
    {
        public string Kind { get; set; } = ""; // "Ticket" | "Article"
        public int EntityId { get; set; }
        public string Title { get; set; } = "";
        public string? Category { get; set; }
        public DateTimeOffset ViewedAt { get; set; }
    }
}
