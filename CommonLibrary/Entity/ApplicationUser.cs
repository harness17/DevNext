using Microsoft.AspNetCore.Identity;

namespace Dev.CommonLibrary.Entity;

/// <summary>ASP.NET Core Identity のユーザーに、パスワード期限と履歴の項目を足したもの。</summary>
public class ApplicationUser : IdentityUser
{
    /// <summary>過去に使ったパスワード（同じものの再利用を防ぐため）。</summary>
    public virtual IList<UserPreviousPassword> PreviousUserPasswords { get; set; } = new List<UserPreviousPassword>();

    /// <summary>パスワード再設定リンクの有効期限。</summary>
    public DateTime? ResetPasswordTimeOut { get; set; }

    /// <summary>今のパスワードを使える期限。</summary>
    public DateTime? PasswordAvailableEndDate { get; set; }

    /// <summary>一覧表示用に持っているロール名。</summary>
    public string? ApplicationRoleName { get; set; }

    public string? UpdateApplicationUserId { get; set; }
}
