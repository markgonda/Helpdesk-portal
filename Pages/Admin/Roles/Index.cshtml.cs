using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using PublicTicketSystem.Models;

namespace PublicTicketSystem.Pages.Admin.Roles
{
    [Authorize(Roles = "Admin")]
    public class IndexModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public IndexModel(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager)
        {
            _userManager = userManager;
            _roleManager = roleManager;
        }

        public List<UserItem> Users { get; private set; } = new();
        public IReadOnlyList<string> AllRoles { get; } = new[] { "Admin", "Developer", "IT", "Reporter" };

        public class UserItem
        {
            public string Id { get; set; } = string.Empty;
            public string? Email { get; set; }
            public string? FullName { get; set; }
            public List<string> Roles { get; set; } = new();
        }

        public async Task OnGetAsync()
        {
            var users = await _userManager.Users.AsNoTracking().ToListAsync();
            foreach (var u in users)
            {
                var roles = await _userManager.GetRolesAsync(u);
                Users.Add(new UserItem
                {
                    Id = u.Id,
                    Email = u.Email,
                    FullName = u.FullName,
                    Roles = roles.OrderBy(r => r).ToList()
                });
            }
        }

        public async Task<IActionResult> OnPostAssignAsync(string userId, string role)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(role))
                return new JsonResult(new { success = true });

            if (!AllRoles.Contains(role))
                return new JsonResult(new { success = true });

            var user = await _userManager.FindByIdAsync(userId);
            if (user is null)
                return new JsonResult(new { success = true });

            if (!await _roleManager.RoleExistsAsync(role))
                await _roleManager.CreateAsync(new IdentityRole(role));

            if (!await _userManager.IsInRoleAsync(user, role))
                await _userManager.AddToRoleAsync(user, role);

            return new JsonResult(new { success = true });
        }

        public async Task<IActionResult> OnPostRemoveAsync(string userId, string role)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(role))
                return new JsonResult(new { success = true });

            var user = await _userManager.FindByIdAsync(userId);
            if (user is null)
                return new JsonResult(new { success = true });

            if (await _userManager.IsInRoleAsync(user, role))
                await _userManager.RemoveFromRoleAsync(user, role);

            return new JsonResult(new { success = true });
        }
    }
}
