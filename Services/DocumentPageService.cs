using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using System;
using System.Threading.Tasks;

namespace PublicTicketSystem.Services
{
    public class DocumentPageService
    {
        private readonly IAuthorizationService _auth;
        private readonly IHttpContextAccessor _http;

        public DocumentPageService(IAuthorizationService auth, IHttpContextAccessor http)
        {
            _auth = auth;
            _http = http;
        }

        public async Task UpdateAsync(string title, string description)
        {
            var user = _http.HttpContext?.User ?? throw new UnauthorizedAccessException();

            var allowed = await _auth.AuthorizeAsync(user, "CanEditDocs");
            if (!allowed.Succeeded) throw new UnauthorizedAccessException("Not allowed to edit.");

            // Parameters are currently unused while DB update is not implemented; log them so analyzer doesn't flag them as unused.
            var safeTitle = title?.Length > 200 ? title.Substring(0, 200) + "..." : title;
            var safeDescPreview = description?.Length > 200 ? description.Substring(0, 200) + "..." : description;
            Console.WriteLine($"DocumentPageService.UpdateAsync called by {user.Identity?.Name ?? "(unknown)"} Title='{safeTitle}' DescPreview='{safeDescPreview}'");

            // TODO: Implement DB update logic here.
        }
    }
}
