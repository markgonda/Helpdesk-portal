using System.Collections.Generic;

namespace PublicTicketSystem.Models.ViewModels
{
    public class KanbanBoardViewModel
    {
        public Project Project { get; set; } = default!;
        public List<Ticket> Tickets { get; set; } = new();
    }
}
