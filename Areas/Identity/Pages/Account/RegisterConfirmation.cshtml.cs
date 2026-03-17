using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;
using PublicTicketSystem.Models;

namespace PublicTicketSystem.Areas.Identity.Pages.Account;

public class RegisterConfirmationModel : PageModel
{
    public string Email { get; set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync(string email)
    {
        if (string.IsNullOrEmpty(email)) return NotFound();
        Email = email;
        return Page();
    }
}
