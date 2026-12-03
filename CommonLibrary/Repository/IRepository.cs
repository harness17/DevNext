using System.Linq.Expressions;
using AutoMapper;
using Dev.CommonLibrary.Common;
using Dev.CommonLibrary.Entity;

namespace Dev.CommonLibrary.Repository;

/// <summary>
/// エンティティ 1 種類に対する読み書きの窓口。
/// 検索条件の型（<typeparamref name="TCondModel"/>）ごとに一覧クエリの組み立て方を差し替えられるようにしている。
/// </summary>
public interface IRepository<TEntity, TCondModel>
    where TEntity : class, IEntity
    where TCondModel : class, IRepositoryCondModel
{
    /// <summary>主キーで 1 件取得する。</summary>
    TEntity? SelectById(object id);

    /// <summary>条件に合うものを一覧で取得する。条件なしなら全件。</summary>
    List<TEntity> Select(Expression<Func<TEntity, bool>>? filter = null);

    /// <summary>監査項目を埋めてから追加する。</summary>
    TEntity Insert(TEntity entity, bool isSaveChanges = false);

    /// <summary>監査項目に触れずに追加する。</summary>
    TEntity InsertSimple(TEntity entity, bool isSaveChanges = false);

    /// <summary>監査項目を埋めてから更新する。</summary>
    TEntity Update(TEntity entity, bool isSaveChanges = false);

    /// <summary>監査項目に触れずに更新する。</summary>
    TEntity UpdateSimple(TEntity entity, bool isSaveChanges = false);

    /// <summary>主キー指定で行を消す。対象がなければ null。</summary>
    TEntity? PhysicalDelete(object id, bool isSaveChanges = true);

    /// <summary>行を消す。</summary>
    TEntity PhysicalDelete(TEntity entity, bool isSaveChanges = false);

    /// <summary>削除フラグを立てる。</summary>
    TEntity LogicalDelete(TEntity entity, bool isSaveChanges = false);

    /// <summary>一覧クエリを AutoMapper で <typeparamref name="TModel"/> に射影して返す。</summary>
    IQueryable<TModel> GetQueryAs<TModel>(TCondModel? cond = null, MapperConfiguration? config = null);

    /// <summary>画面側の検索条件をリポジトリの検索条件に詰め替える。</summary>
    TCondModel GetCondModel<T>(T cond, MapperConfiguration? config = null);

    /// <summary>検索条件を反映した一覧クエリ。派生クラスで条件の当て方を決める。</summary>
    IQueryable<TEntity> GetBaseQuery(TCondModel? cond = null, bool includeDelete = false);
}

/// <summary>変更のたびに履歴テーブルへ 1 行残すリポジトリ。</summary>
public interface IRepositoryHistory<TEntity, TEntityHistory>
    where TEntity : class, IEntity
    where TEntityHistory : class, IEntityHistory
{
    /// <summary>エンティティの今の値を履歴として追加する。</summary>
    TEntityHistory InsertHistory(TEntity entity, bool isSaveChanges = false);
}

/// <summary>リポジトリに渡す検索条件。ページングの情報は必ず持たせる。</summary>
public interface IRepositoryCondModel
{
    CommonListPagerModel Pager { get; set; }
}
