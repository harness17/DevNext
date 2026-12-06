using Xunit;
using Dev.CommonLibrary.Entity;

namespace Tests.Common
{
    /// <summary>エンティティの監査項目の埋め方を確かめる（HttpContext が無い場合）。</summary>
    public class EntityBaseTests
    {
        private class Item : SiteEntityBase
        {
        }

        [Fact]
        public void SetForCreate_ログイン情報が無ければ入っているユーザーIDを残す()
        {
            var item = new Item { CreateApplicationUserId = "batch", UpdateApplicationUserId = null };

            item.SetForCreate();

            Assert.Equal("batch", item.CreateApplicationUserId);
            Assert.Equal(string.Empty, item.UpdateApplicationUserId);
            Assert.Equal(item.CreateDate, item.UpdateDate);
        }

        [Fact]
        public void SetForCreate_ログイン情報もユーザーIDも無ければ空文字を入れる()
        {
            // null のままだと NOT NULL 制約に違反するため空文字で埋める
            var item = new Item();

            item.SetForCreate();

            Assert.Equal(string.Empty, item.CreateApplicationUserId);
            Assert.Equal(string.Empty, item.UpdateApplicationUserId);
            Assert.False(item.DelFlag);
        }

        [Fact]
        public void SetForUpdate_更新日時だけ進めて作成日時は変えない()
        {
            var created = new DateTime(2020, 1, 1);
            var item = new Item { CreateDate = created, UpdateDate = created };

            item.SetForUpdate();

            Assert.Equal(created, item.CreateDate);
            Assert.True(item.UpdateDate > created);
        }

        [Fact]
        public void SetForLogicalDelete_削除フラグを立てる()
        {
            var item = new Item();

            item.SetForLogicalDelete();

            Assert.True(item.DelFlag);
            Assert.NotEqual(default, item.UpdateDate);
        }
    }
}
