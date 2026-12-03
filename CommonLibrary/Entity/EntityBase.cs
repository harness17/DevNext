using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace Dev.CommonLibrary.Entity;

/// <summary>
/// 論理削除フラグと監査項目（作成者・作成日時・更新者・更新日時）を持つエンティティの土台。
/// 操作したユーザーは HttpContext のログイン情報から取る。
/// </summary>
public abstract class EntityBase : IEntity
{
    /// <summary>起動時に DI から設定する。未設定（バッチなど）のときはユーザー ID を空のままにする。</summary>
    public static IHttpContextAccessor? HttpContextAccessor { get; set; }

    public bool DelFlag { get; set; }

    public string? CreateApplicationUserId { get; set; }
    public DateTime CreateDate { get; set; }

    public string? UpdateApplicationUserId { get; set; }
    public DateTime UpdateDate { get; set; }

    public void SetForCreate()
    {
        var now = DateTime.Now;
        var userId = CurrentUserId();

        CreateApplicationUserId = PickUserId(userId, CreateApplicationUserId);
        CreateDate = now;
        UpdateApplicationUserId = PickUserId(userId, UpdateApplicationUserId);
        UpdateDate = now;
    }

    public void SetForUpdate()
    {
        UpdateApplicationUserId = PickUserId(CurrentUserId(), UpdateApplicationUserId);
        UpdateDate = DateTime.Now;
    }

    public void SetForLogicalDelete()
    {
        DelFlag = true;
        SetForUpdate();
    }

    private static string? CurrentUserId()
        => HttpContextAccessor?.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    /// <summary>
    /// ログイン中ならそのユーザー ID。ログイン情報がなければ、すでに入っている値を残す（null は空文字にする）。
    /// バッチや初期データ投入のように、呼び出し側でユーザー ID を入れてから保存する場合に備えている。
    /// </summary>
    private static string PickUserId(string? loggedIn, string? existing)
        => loggedIn ?? existing ?? string.Empty;
}
