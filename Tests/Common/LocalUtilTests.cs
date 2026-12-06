using System.Globalization;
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

        [Fact]
        public void SetPager_ページャーが無ければ画面の値で作る()
        {
            var cond = new SearchCondModelBase { Pager = null! };
            var screen = new SearchModelBase { Page = 3, Sort = "Title", SortDir = "DESC", RecordNum = 20 };

            LocalUtil.SetPager(cond, screen);

            Assert.Equal(3, cond.Pager.page);
            Assert.Equal("Title", cond.Pager.sort);
            Assert.Equal("DESC", cond.Pager.sortdir);
            Assert.Equal(20, cond.Pager.recordNumber);
        }

        [Fact]
        public void SetPager_再検索ならページャーは変えず保存済みの件数を画面に戻す()
        {
            var cond = CondWith(page: 2, recordNumber: 20);
            var screen = new SearchModelBase { PageRead = PageRead.Research, Page = 7, RecordNum = 10 };

            LocalUtil.SetPager(cond, screen);

            Assert.Equal(2, cond.Pager.page);
            Assert.Equal(20, screen.RecordNum);
        }

        [Fact]
        public void MapPageModelTo_保存が無ければ初期状態のまま()
        {
            var model = LocalUtil.MapPageModelTo<ApprovalRequestIndexViewModel>(null);

            Assert.Equal(1, model.Page);
            Assert.Equal(10, model.RecordNum);
        }

        [Fact]
        public void MapPageModelTo_ページング状態を写す()
        {
            var saved = new SearchModelBase { Page = 3, Sort = "Title", SortDir = "DESC", RecordNum = 30, PageRead = PageRead.Sorting };

            var model = LocalUtil.MapPageModelTo<ApprovalRequestIndexViewModel>(saved);

            Assert.Equal(3, model.Page);
            Assert.Equal("Title", model.Sort);
            Assert.Equal("DESC", model.SortDir);
            Assert.Equal(30, model.RecordNum);
            Assert.Equal(PageRead.Sorting, model.PageRead);
        }

        [Fact]
        public void AlertMessage_タイトルを埋め込む()
        {
            Assert.Equal("申請を登録しました。", LocalUtil.GetCreateAlertMessage("申請"));
            Assert.Equal("申請を更新しました。", LocalUtil.GetUpdateAlertMessage("申請"));
            Assert.Equal("申請を削除しました。", LocalUtil.GetDeleteAlertMessage("申請"));
            Assert.Equal("申請の処理に失敗しました。", LocalUtil.GetErrorAlertMessage("申請"));
        }

        private sealed class LangText : IMultipleLanguagesString
        {
            public string? Ja { get; set; }
            public string? En { get; set; }
        }

        [Fact]
        public void MultiLangStr_nullなら空文字()
        {
            Assert.Equal("", LocalUtil.MultiLangStr(null));
        }

        [Theory]
        [InlineData("ja-JP", "日本語")]
        [InlineData("en-US", "English")]
        public void MultiLangStr_今のカルチャの言語を返す(string culture, string expected)
        {
            var original = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);
                Assert.Equal(expected, LocalUtil.MultiLangStr(new LangText { Ja = "日本語", En = "English" }));
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
            }
        }
    }
}
