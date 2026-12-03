namespace Dev.CommonLibrary.Entity;

/// <summary>リポジトリで扱うエンティティ。保存の直前に監査項目を自分で埋める。</summary>
public interface IEntity
{
    /// <summary>新規作成時の監査項目を埋める。</summary>
    void SetForCreate();

    /// <summary>更新時の監査項目を埋める。</summary>
    void SetForUpdate();

    /// <summary>削除フラグを立て、更新の監査項目も埋める。</summary>
    void SetForLogicalDelete();
}

/// <summary>履歴テーブル用のエンティティ。履歴ごとの連番を持つ。</summary>
public interface IEntityHistory
{
    long HistoryId { get; set; }
}
