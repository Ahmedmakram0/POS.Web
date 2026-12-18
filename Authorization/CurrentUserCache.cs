using Microsoft.AspNetCore.Http;
using POS.Web.Models.Identity;

namespace POS.Web.Authorization;

/// <summary>
/// Holds the authenticated ApplicationUser for the lifetime of a single request. The cookie
/// validation hook already loads the user from the database, so filters and views can reuse it
/// instead of issuing a second query per request.
/// </summary>
public static class CurrentUserCache
{
    private const string ItemKey = "POS.CurrentUser";

    public static void Set(HttpContext context, ApplicationUser user) => context.Items[ItemKey] = user;

    public static ApplicationUser? Get(HttpContext context) =>
        context.Items.TryGetValue(ItemKey, out var value) ? value as ApplicationUser : null;
}
