namespace Site.Common;

/// <summary>アプリ全体で使う定数。</summary>
public static class Const
{
    /// <summary>
    /// 初期データ投入で作る管理者ユーザーの ID。
    /// このユーザーを消したり管理者ロールを外したりすると誰も管理画面に入れなくなるため、画面からは操作させない。
    /// </summary>
    public const string SystemAdminUserId = "1";
}
