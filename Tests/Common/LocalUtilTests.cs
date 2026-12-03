using Xunit;
using Dev.CommonLibrary.Common;
using Site.Common;
using Site.Models;

namespace Tests.Common
{
    /// <summary>一覧のページング状態を扱う LocalUtil の動きを確かめる。</summary>
    public class LocalUtilTests
    {
        private static SearchCondModelBase CondWith(int page, int recordNumber, string sort = "", string sortdir = "ASC")
            => new() { Pager = new CommonListPagerModel(page, sort, sortdir, recordNumber) };

        [Fact]
        public void SetPager_件数変更なら1ページ目に戻して件数を差し替える()
        {
            var cond = CondWith(page: 3, recordNumber: 10);
            var screen = new SearchModelBase { PageRead = PageRead.ChangeRecordNum, RecordNum = 30 };

            LocalUtil.SetPager(cond, screen);

            Assert.Equal(1, cond.Pager.page);
            Assert.Equal(30, cond.Pager.recordNumber);
        }

        [Fact]
        public void SetPager_ページ移動ならページを変えて保存済みの件数を画面に戻す()
        {
            var cond = CondWith(page: 1, recordNumber: 20);
            var screen = new SearchModelBase { PageRead = PageRead.Paging, Page = 4, RecordNum = 10 };

            LocalUtil.SetPager(cond, screen);

            Assert.Equal(4, cond.Pager.page);
            Assert.Equal(20, screen.RecordNum);
        }

        [Fact]
        public void SetPager_並べ替えなら列と向きを差し替える()
        {
            var cond = CondWith(page: 2, recordNumber: 20);
            var screen = new SearchModelBase { PageRead = PageRead.Sorting, Sort = "Name", SortDir = "DESC" };

            LocalUtil.SetPager(cond, screen);

            Assert.Equal("Name", cond.Pager.sort);
            Assert.Equal("DESC", cond.Pager.sortdir);
            Assert.Equal(2, cond.Pager.page);
            Assert.Equal(20, screen.RecordNum);
        }

        [Fact]
        public void SetPager_きっかけが無ければ何も変えない()
        {
            var cond = CondWith(page: 2, recordNumber: 20);
            var screen = new SearchModelBase { PageRead = null, Page = 9, RecordNum = 30 };

            LocalUtil.SetPager(cond, screen);

            Assert.Equal(2, cond.Pager.page);
            Assert.Equal(30, screen.RecordNum);
        }

        [Fact]
        public void SetTakeSkip_指定ページの分だけ取り出す()
        {
            IQueryable<int> query = Enumerable.Range(1, 25).AsQueryable();

            LocalUtil.SetTakeSkip(ref query, CondWith(page: 3, recordNumber: 10));

            Assert.Equal(new[] { 21, 22, 23, 24, 25 }, query.ToArray());
        }

        [Fact]
        public void SetTakeSkip_件数0なら全件のまま()
        {
            IQueryable<int> query = Enumerable.Range(1, 25).AsQueryable();

            LocalUtil.SetTakeSkip(ref query, CondWith(page: 3, recordNumber: 0));

            Assert.Equal(25, query.Count());
        }

        [Fact]
        public void SetRecordNumberList_10件20件30件の3つ()
        {
            var items = LocalUtil.SetRecordNumberList().ToList();

            Assert.Equal(new[] { "10", "20", "30" }, items.Select(i => i.Value));
            Assert.Equal("10件", items[0].Text);
        }
    }
}
