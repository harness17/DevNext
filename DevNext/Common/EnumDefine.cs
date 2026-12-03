using System.ComponentModel.DataAnnotations;
using Dev.CommonLibrary.Attributes;

namespace Site.Common;

/// <summary>カルチャ判定に使う言語。</summary>
public enum LanguageMin
{
    ja = 1,
    en = 2,
}

/// <summary>
/// 一覧を再表示したきっかけ。画面の hidden 項目から名前で受け取るので、名前を変えるときはビューの JavaScript も合わせる。
/// </summary>
public enum PageRead
{
    /// <summary>検索ボタン</summary>
    Research,
    /// <summary>ページ移動</summary>
    Paging,
    /// <summary>列見出しでの並べ替え</summary>
    Sorting,
    /// <summary>表示件数の変更</summary>
    ChangeRecordNum,
}

/// <summary>Identity のロール。SubValue はロール ID。</summary>
public enum ApplicationRoleType
{
    [SubValue("1")]
    [Display(Name = "管理者", Order = 1)]
    Admin = 1,

    [SubValue("2")]
    [Display(Name = "運営者", Order = 2)]
    Member = 2,
}

/// <summary>承認申請の状態。DB に数値で保存するので、値は変えない。</summary>
public enum ApprovalStatus
{
    [Display(Name = "下書き")]
    Draft = 1,

    [Display(Name = "申請中")]
    Pending = 2,

    [Display(Name = "承認済み")]
    Approved = 3,

    [Display(Name = "却下")]
    Rejected = 4,
}
