namespace Site.Common;

/// <summary>セッションに保存するときのキー。一覧の検索条件とページング状態は、詳細から戻ったときに再現するために残す。</summary>
public static class SessionKey
{
    /// <summary>画面遷移後に 1 回だけ出す完了メッセージ。</summary>
    public const string Message = "Message";

    public const string UserManagementCondViewModel = "UserManagementCondViewModel";
    public const string UserManagementPageModel = "UserManagementPageModel";

    public const string ApprovalRequestCondViewModel = "ApprovalRequestCondViewModel";
    public const string ApprovalRequestPageModel = "ApprovalRequestPageModel";
}
