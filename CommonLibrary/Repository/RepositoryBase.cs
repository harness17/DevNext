using System.Linq.Expressions;
using AutoMapper;
using AutoMapper.QueryableExtensions;
using Dev.CommonLibrary.Entity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dev.CommonLibrary.Repository;

/// <summary>
/// EF Core の DbSet を包む汎用リポジトリ。
/// 各メソッドの <c>isSaveChanges</c> を false にすると、呼び出し側でまとめて <see cref="SaveChanges"/> できる。
/// </summary>
public abstract class RepositoryBase<TEntity, TCondModel> : IRepository<TEntity, TCondModel>
    where TEntity : class, IEntity
    where TCondModel : class, IRepositoryCondModel
{
    protected DbContext context;
    protected DbSet<TEntity> dbSet;

    protected RepositoryBase(DbContext context)
    {
        this.context = context;
        dbSet = context.Set<TEntity>();
    }

    // ---- 取得 ----

    public virtual TEntity? SelectById(object id) => dbSet.Find(id);

    public List<TEntity> Select(Expression<Func<TEntity, bool>>? filter = null)
        => (filter is null ? dbSet : dbSet.Where(filter)).ToList();

    /// <summary>検索条件を反映した一覧クエリ。条件の当て方は派生クラスが決める。</summary>
    public abstract IQueryable<TEntity> GetBaseQuery(TCondModel? cond = null, bool includeDelete = false);

    public virtual IQueryable<TModel> GetQueryAs<TModel>(TCondModel? cond = null, MapperConfiguration? config = null)
        => GetBaseQuery(cond).ProjectTo<TModel>(config ?? MapConfig<TEntity, TModel>());

    public virtual TCondModel GetCondModel<T>(T viewCondModel, MapperConfiguration? config = null)
        => (config ?? MapConfig<T, TCondModel>()).CreateMapper().Map<TCondModel>(viewCondModel);

    // ---- 追加 ----

    public virtual TEntity Insert(TEntity entity, bool isSaveChanges = true)
    {
        entity.SetForCreate();
        return InsertSimple(entity, isSaveChanges);
    }

    public virtual TEntity InsertSimple(TEntity entity, bool isSaveChanges = true)
    {
        dbSet.Add(entity);
        Commit(isSaveChanges);
        return entity;
    }

    /// <summary>まとめて追加し、その場で保存する。監査項目は呼び出し側で埋めておく。</summary>
    public virtual void BatchInsert(IEnumerable<TEntity> insertlist)
    {
        context.AddRange(insertlist);
        Commit(true);
    }

    // ---- 更新 ----

    public virtual TEntity Update(TEntity entity, bool isSaveChanges = true)
    {
        entity.SetForUpdate();
        return UpdateSimple(entity, isSaveChanges);
    }

    public virtual TEntity UpdateSimple(TEntity entity, bool isSaveChanges = true)
    {
        MarkModified(entity);
        Commit(isSaveChanges);
        return entity;
    }

    // ---- 削除 ----

    public virtual TEntity? PhysicalDelete(object id, bool isSaveChanges = true)
        => dbSet.Find(id) is { } found ? PhysicalDelete(found, isSaveChanges) : null;

    public virtual TEntity PhysicalDelete(TEntity entity, bool isSaveChanges = true)
    {
        AttachIfDetached(entity);
        dbSet.Remove(entity);
        Commit(isSaveChanges);
        return entity;
    }

    /// <summary>条件に合う行をすべて消す。</summary>
    public virtual void PhysicalDeletes(Expression<Func<TEntity, bool>> filter, bool isSaveChanges = true)
    {
        dbSet.RemoveRange(dbSet.Where(filter).ToList());
        Commit(isSaveChanges);
    }

    /// <summary>主キー指定で削除フラグを立てる。</summary>
    public virtual TEntity LogicalDelete(object id, bool isSaveChanges = true)
        => LogicalDelete(dbSet.Find(id)!, isSaveChanges);

    public virtual TEntity LogicalDelete(TEntity entity, bool isSaveChanges = true)
    {
        entity.SetForLogicalDelete();
        MarkModified(entity);
        Commit(isSaveChanges);
        return entity;
    }

    /// <summary>渡したものすべてに削除フラグを立てる。保存は最後に 1 回だけ行う。</summary>
    public virtual void LogicalDeletes(List<TEntity> entities, bool isSaveChanges = true)
    {
        entities.ForEach(e => LogicalDelete(e, isSaveChanges: false));
        Commit(isSaveChanges);
    }

    /// <summary>ここまでの変更を DB に反映する。</summary>
    public void SaveChanges() => context.SaveChanges();

    // ---- 内部処理 ----

    /// <summary>保存指定があるときだけ SaveChanges する。</summary>
    protected void Commit(bool isSaveChanges)
    {
        if (isSaveChanges)
        {
            context.SaveChanges();
        }
    }

    private void AttachIfDetached(TEntity entity)
    {
        if (context.Entry(entity).State == EntityState.Detached)
        {
            dbSet.Attach(entity);
        }
    }

    private void MarkModified(TEntity entity)
    {
        dbSet.Attach(entity);
        context.Entry(entity).State = EntityState.Modified;
    }

    /// <summary>型 A から型 B への単純な対応だけを持つ AutoMapper 設定を作る。</summary>
    protected static MapperConfiguration MapConfig<TSource, TDestination>()
        => new(cfg => cfg.CreateMap<TSource, TDestination>(), NullLoggerFactory.Instance);
}

/// <summary>
/// 追加・更新・論理削除のたびに履歴テーブルへ 1 行残す汎用リポジトリ。
/// 履歴エンティティは本体と同じ名前のプロパティを持つ前提で、AutoMapper でコピーする。
/// </summary>
public abstract class RepositoryBase<TEntity, TEntityHistory, TCondModel>
    : RepositoryBase<TEntity, TCondModel>, IRepositoryHistory<TEntity, TEntityHistory>
    where TEntity : class, IEntity
    where TEntityHistory : class, IEntityHistory
    where TCondModel : class, IRepositoryCondModel
{
    protected DbSet<TEntityHistory> dbSetHistory;

    protected RepositoryBase(DbContext context) : base(context)
    {
        dbSetHistory = context.Set<TEntityHistory>();
    }

    public override TEntity InsertSimple(TEntity entity, bool isSaveChanges = true)
        => WithHistory(base.InsertSimple(entity, isSaveChanges), isSaveChanges);

    public override TEntity UpdateSimple(TEntity entity, bool isSaveChanges = true)
        => WithHistory(base.UpdateSimple(entity, isSaveChanges), isSaveChanges);

    public override TEntity LogicalDelete(TEntity entity, bool isSaveChanges = true)
        => WithHistory(base.LogicalDelete(entity, isSaveChanges), isSaveChanges);

    public TEntityHistory InsertHistory(TEntity entity, bool isSaveChanges = true)
    {
        var history = MapConfig<TEntity, TEntityHistory>().CreateMapper().Map<TEntityHistory>(entity);
        dbSetHistory.Add(history);
        Commit(isSaveChanges);
        return history;
    }

    private TEntity WithHistory(TEntity entity, bool isSaveChanges)
    {
        InsertHistory(entity, isSaveChanges);
        return entity;
    }
}
