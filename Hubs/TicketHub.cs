using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;

namespace PublicTicketSystem.Hubs
{
    public class TicketHub : Hub
    {
        public async Task NotifyTicketUpdated(int ticketId)
        {
            await Clients.All.SendAsync("TicketUpdated", ticketId);
        }
    }
}
