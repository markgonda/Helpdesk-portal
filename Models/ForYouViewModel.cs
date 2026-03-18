using System.Collections.Generic;
using System.Linq;

namespace PublicTicketSystem.Models
{
    public class ForYouViewModel
    {
        public IEnumerable<Ticket> WorkedOn { get; set; } = Enumerable.Empty<Ticket>();
        public IEnumerable<ForYouViewedItem> Viewed { get; set; } = Enumerable.Empty<ForYouViewedItem>();
        public IEnumerable<Ticket> AssignedToMe { get; set; } = Enumerable.Empty<Ticket>();
        public IEnumerable<Ticket> Starred { get; set; } = Enumerable.Empty<Ticket>();
    }
}
