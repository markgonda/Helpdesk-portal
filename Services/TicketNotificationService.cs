using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Data;
using PublicTicketSystem.Hubs;
using PublicTicketSystem.Models;

namespace PublicTicketSystem.Services
{
    public sealed class TicketNotificationService
    {
        private readonly ApplicationDbContext _db;
        private readonly IEmailService _email;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IHubContext<TicketHub> _hub;

        public TicketNotificationService(ApplicationDbContext db, IEmailService email, UserManager<ApplicationUser> userManager, IHubContext<TicketHub> hub)
        {
            _db = db;
            _email = email;
            _userManager = userManager;
            _hub = hub;
        }

        public async Task NotifyAssignedAsync(int ticketId, string? assignedToUserId, string? actorUserId, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(assignedToUserId))
                return;

            var user = await _userManager.FindByIdAsync(assignedToUserId);
            if (user?.Email is null)
                return;

            var ticket = await _db.Tickets.AsNoTracking().Include(t => t.Project).FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);
            if (ticket is null)
                return;

            var subject = $"Ticket assigned: {ticket.Title}";
            var body = $"You have been assigned ticket #{ticket.Id} in project '{ticket.Project?.Name}'.\n\nTitle: {ticket.Title}\nPriority: {ticket.Priority}\nStatus: {ticket.Status}";

            await _email.SendAsync(user.Email, subject, body, cancellationToken);
            await _hub.Clients.All.SendAsync("TicketEvent", new { type = "assigned", ticketId, message = subject }, cancellationToken);
        }

        public async Task NotifyStatusChangedAsync(int ticketId, TicketStatus from, TicketStatus to, string? actorUserId, CancellationToken cancellationToken = default)
        {
            var ticket = await _db.Tickets.AsNoTracking().Include(t => t.Project).FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);
            if (ticket is null)
                return;

            if (string.IsNullOrWhiteSpace(ticket.AssignedToUserId))
                return;

            var user = await _userManager.FindByIdAsync(ticket.AssignedToUserId);
            if (user?.Email is null)
                return;

            var subject = $"Ticket status changed: {ticket.Title}";
            var body = $"Ticket #{ticket.Id} status changed: {from} -> {to}\nProject: {ticket.Project?.Name}\nTitle: {ticket.Title}";

            await _email.SendAsync(user.Email, subject, body, cancellationToken);
            await _hub.Clients.All.SendAsync("TicketEvent", new { type = "status", ticketId, message = subject }, cancellationToken);
        }

        public async Task NotifyCommentAddedAsync(int ticketId, string commentPreview, string? actorUserId, CancellationToken cancellationToken = default)
        {
            var ticket = await _db.Tickets.AsNoTracking().Include(t => t.Project).FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);
            if (ticket is null)
                return;

            if (string.IsNullOrWhiteSpace(ticket.AssignedToUserId))
                return;

            var user = await _userManager.FindByIdAsync(ticket.AssignedToUserId);
            if (user?.Email is null)
                return;

            var subject = $"New comment: {ticket.Title}";
            var body = $"A new comment was added to ticket #{ticket.Id} (Project: {ticket.Project?.Name}).\n\n{commentPreview}";

            await _email.SendAsync(user.Email, subject, body, cancellationToken);
            await _hub.Clients.All.SendAsync("TicketEvent", new { type = "comment", ticketId, message = subject }, cancellationToken);
        }
    }
}
