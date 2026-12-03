using Microsoft.AspNetCore.Identity;

namespace Dev.CommonLibrary.Entity;

/// <summary>ASP.NET Core Identity のロール。今は追加の項目を持たない。</summary>
public class ApplicationRole : IdentityRole
{
    public ApplicationRole()
    {
    }

    public ApplicationRole(string roleName) : base(roleName)
    {
    }
}
