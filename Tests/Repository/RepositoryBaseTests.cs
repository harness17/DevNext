using Xunit;
using Dev.CommonLibrary.Common;
using Dev.CommonLibrary.Entity;
using Dev.CommonLibrary.Repository;
using Microsoft.EntityFrameworkCore;

namespace Tests.Repository
{
    /// <summary>RepositoryBase（履歴なし・履歴あり）の追加・更新・削除の動きを InMemory DB で確かめる。</summary>
    public class RepositoryBaseTests
    {
        public class ItemEntity : SiteEntityBase
        {
            public string Name { get; set; } = "";
        }

        public class ItemEntityHistory : IEntityHistory
        {
            public long HistoryId { get; set; }
            public long Id { get; set; }
            public string Name { get; set; } = "";
            public bool DelFlag { get; set; }
            public string? CreateApplicationUserId { get; set; }
            public DateTime CreateDate { get; set; }
            public string? UpdateApplicationUserId { get; set; }
            public DateTime UpdateDate { get; set; }
        }

        public class ItemCond : IRepositoryCondModel
        {
            public CommonListPagerModel Pager { get; set; } = new();
            public string? Name { get; set; }
        }

        public class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options)
        {
            public DbSet<ItemEntity> Items => Set<ItemEntity>();
            public DbSet<ItemEntityHistory> ItemHistories => Set<ItemEntityHistory>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<ItemEntityHistory>().HasKey(h => h.HistoryId);
            }
        }

        public class ItemRepository(DbContext context) : RepositoryBase<ItemEntity, ItemCond>(context)
        {
            public override IQueryable<ItemEntity> GetBaseQuery(ItemCond? cond = null, bool includeDelete = false)
            {
                IQueryable<ItemEntity> query = dbSet;
                if (!includeDelete) query = query.Where(x => !x.DelFlag);
                if (!string.IsNullOrEmpty(cond?.Name)) query = query.Where(x => x.Name.Contains(cond.Name));
                return query;
            }
        }

        public class ItemHistoryRepository(DbContext context) : RepositoryBase<ItemEntity, ItemEntityHistory, ItemCond>(context)
        {
            public override IQueryable<ItemEntity> GetBaseQuery(ItemCond? cond = null, bool includeDelete = false)
                => includeDelete ? dbSet : dbSet.Where(x => !x.DelFlag);
        }

        public class ItemNameModel
        {
            public string Name { get; set; } = "";
        }

        private static TestDbContext NewContext()
            => new(new DbContextOptionsBuilder<TestDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        [Fact]
        public void Insert_監査項目を埋めて保存する()
        {
            using var db = NewContext();
            var repo = new ItemRepository(db);

            var saved = repo.Insert(new ItemEntity { Name = "a" });

            Assert.NotEqual(0, saved.Id);
            Assert.NotEqual(default, saved.CreateDate);
            Assert.Equal(saved.CreateDate, saved.UpdateDate);
            Assert.Equal(string.Empty, saved.CreateApplicationUserId);
            Assert.Single(db.Items);
        }

        [Fact]
        public void Insert_isSaveChangesがfalseならSaveChangesまで保存しない()
        {
            using var db = NewContext();
            var repo = new ItemRepository(db);

            repo.Insert(new ItemEntity { Name = "a" }, isSaveChanges: false);
            Assert.Empty(db.Items.AsNoTracking());

            repo.SaveChanges();
            Assert.Single(db.Items.AsNoTracking());
        }

        [Fact]
        public void LogicalDelete_削除フラグを立てて一覧から外れる()
        {
            using var db = NewContext();
            var repo = new ItemRepository(db);
            var item = repo.Insert(new ItemEntity { Name = "a" });

            repo.LogicalDelete(item);

            Assert.True(db.Items.AsNoTracking().Single().DelFlag);
            Assert.Empty(repo.GetBaseQuery());
            Assert.Single(repo.GetBaseQuery(includeDelete: true));
        }

        [Fact]
        public void PhysicalDelete_存在しないIdならnullを返す()
        {
            using var db = NewContext();
            var repo = new ItemRepository(db);

            Assert.Null(repo.PhysicalDelete(999L));
        }

        [Fact]
        public void PhysicalDeletes_条件に合う行だけ消す()
        {
            using var db = NewContext();
            var repo = new ItemRepository(db);
            repo.Insert(new ItemEntity { Name = "keep" });
            repo.Insert(new ItemEntity { Name = "drop1" });
            repo.Insert(new ItemEntity { Name = "drop2" });

            repo.PhysicalDeletes(x => x.Name.StartsWith("drop"));

            Assert.Equal("keep", db.Items.AsNoTracking().Single().Name);
        }

        [Fact]
        public void GetQueryAs_検索条件を当てて別の型に射影する()
        {
            using var db = NewContext();
            var repo = new ItemRepository(db);
            repo.Insert(new ItemEntity { Name = "apple" });
            repo.Insert(new ItemEntity { Name = "banana" });

            var names = repo.GetQueryAs<ItemNameModel>(new ItemCond { Name = "app" }).Select(x => x.Name).ToList();

            Assert.Equal(new[] { "apple" }, names);
        }

        [Fact]
        public void 履歴あり_追加更新論理削除のたびに履歴が1行ずつ増える()
        {
            using var db = NewContext();
            var repo = new ItemHistoryRepository(db);

            var item = repo.Insert(new ItemEntity { Name = "v1" });
            item.Name = "v2";
            repo.Update(item);
            repo.LogicalDelete(item);

            var histories = db.ItemHistories.AsNoTracking().OrderBy(h => h.HistoryId).ToList();
            Assert.Equal(new[] { "v1", "v2", "v2" }, histories.Select(h => h.Name));
            Assert.All(histories, h => Assert.Equal(item.Id, h.Id));
            Assert.True(histories[^1].DelFlag);
        }
    }
}
