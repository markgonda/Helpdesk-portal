using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace PublicTicketSystem.Utilities
{
    /// <summary>
    /// Helper extensions for PageModel redirects that preserve the current
    /// request query string by converting it to route values.
    /// </summary>
    public static class RedirectHelpers
    {
        /// <summary>
        /// Redirect to the specified Razor Page while preserving the current
        /// request query string as route values.
        /// </summary>
        /// <param name="pageModel">The calling PageModel.</param>
        /// <param name="pageName">The target page name (e.g. "./Index" or "/Knowledge/KbIndex").</param>
        public static IActionResult RedirectToPageWithQuery(this PageModel pageModel, string pageName)
        {
            ArgumentNullException.ThrowIfNull(pageModel);
            if (string.IsNullOrEmpty(pageName)) throw new ArgumentException("pageName is required", nameof(pageName));

            var req = pageModel.Request;
            var routeValues = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

            if (req?.Query != null)
            {
                foreach (var kv in req.Query)
                {
                    routeValues[kv.Key] = kv.Value.ToString();
                }
            }

            return pageModel.RedirectToPage(pageName, routeValues);
        }
    }
}
