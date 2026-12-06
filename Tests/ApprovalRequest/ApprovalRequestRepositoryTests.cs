using Dev.CommonLibrary.Common;
using Site.Common;
using Site.Entity;
using Site.Repository;
using Tests.Infrastructure;
using Xunit;

namespace Tests.ApprovalRequest
{
    /// <summary>
    /// 承認申請一覧の検索・ソート・ページングを検証する。
    /// </summary>
    public class ApprovalRequestRepositoryTests : IDisposable
    {
        private readonly SqliteTestDb _db = new();
        private readonly DBContext _context;
        private readonly ApprovalRequestRepository _repo;

        public ApprovalRequestRepositoryTests()
        {
            _context = _db.CreateContext();
            _repo = new ApprovalRequestRepository(_context);
        }

        public void Dispose()
        {
            _context.Dispose();
            _db.Dispose();
        }

        // ─── 検索条件 ──────────────────────────────────────────────────────────

        [Fact]
        public void GetList_ExcludesLogicallyDeleted()
        {
            Seed("有効");
            Seed("削除済み", delFlag: true);

            var result = _repo.GetList(new ApprovalRequestCondModel());

            Assert.Equal(new[] { "有効" }, result.Rows.Select(x => x.Title));
        }

        [Fact]
        public void GetList_RequesterCondition_FiltersByRequester()
        {
            Seed("A の申請", requester: "user-a");
            Seed("B の申請", requester: "user-b");

            var result = _repo.GetList(new ApprovalRequestCondModel { RequesterUserId = "user-a" });

            Assert.Equal(new[] { "A の申請" }, result.Rows.Select(x => x.Title));
        }

        [Fact]
        public void GetList_TitleCondition_MatchesPartially()
        {
            Seed("東京出張申請");
            Seed("大阪出張申請");
            Seed("備品購入");

            var result = _repo.GetList(new ApprovalRequestCondModel { Title = "出張" });

            Assert.Equal(2, result.Rows.Count);
            Assert.All(result.Rows, x => Assert.Contains("出張", x.Title));
        }

        [Fact]
        public void GetList_StatusCondition_FiltersByStatus()
        {
            Seed("下書き", status: ApprovalStatus.Draft);
            Seed("承認済み", status: ApprovalStatus.Approved);

            var result = _repo.GetList(new ApprovalRequestCondModel { Status = ApprovalStatus.Approved });

            Assert.Equal(new[] { "承認済み" }, result.Rows.Select(x => x.Title));
        }

        // ─── ソート ────────────────────────────────────────────────────────────

        [Fact]
        public void GetList_EmptySort_DefaultsToIdDescending()
        {
            var first = Seed("1件目");
            var second = Seed("2件目");

            var result = _repo.GetList(new ApprovalRequestCondModel { Pager = new CommonListPagerModel(1, "", "", 10) });

            Assert.Equal(new[] { second, first }, result.Rows.Select(x => x.Id));
        }

        [Theory]
        [InlineData("ASC", new[] { "A", "B", "C" })]
        [InlineData("DESC", new[] { "C", "B", "A" })]
        [InlineData("desc", new[] { "C", "B", "A" })]
        public void GetList_SortByTitle_OrdersByDirection(string sortDir, string[] expected)
        {
            Seed("B");
            Seed("C");
            Seed("A");

            var result = _repo.GetList(new ApprovalRequestCondModel { Pager = new CommonListPagerModel(1, "Title", sortDir, 10) });

            Assert.Equal(expected, result.Rows.Select(x => x.Title));
        }

        [Fact]
        public void GetList_UnknownSortColumn_FallsBackToId()
        {
            // 想定外の列名（URL 改ざんなど）は Id ソートにフォールバックし、例外にしない
            var first = Seed("1件目");
            var second = Seed("2件目");

            var result = _repo.GetList(new ApprovalRequestCondModel { Pager = new CommonListPagerModel(1, "DROP TABLE", "ASC", 10) });

            Assert.Equal(new[] { first, second }, result.Rows.Select(x => x.Id));
        }

        // ─── ページング ────────────────────────────────────────────────────────

        [Fact]
        public void GetList_SecondPage_ReturnsPageRowsAndSummary()
        {
            for (var i = 1; i <= 25; i++) Seed($"申請{i:00}");

            var result = _repo.GetList(new ApprovalRequestCondModel { Pager = new CommonListPagerModel(2, "Title", "ASC", 10) });

            Assert.Equal(10, result.Rows.Count);
            Assert.Equal("申請11", result.Rows.First().Title);
            Assert.Equal("申請20", result.Rows.Last().Title);
            Assert.Equal(25, result.Summary!.TotalRecords);
            Assert.Equal("25件中 11 - 20 を表示", result.Summary.Summary);
        }

        [Fact]
        public void GetList_LastPartialPage_ReturnsRemainingRows()
        {
            for (var i = 1; i <= 25; i++) Seed($"申請{i:00}");

            var result = _repo.GetList(new ApprovalRequestCondModel { Pager = new CommonListPagerModel(3, "Title", "ASC", 10) });

            Assert.Equal(5, result.Rows.Count);
            Assert.Equal("25件中 21 - 25 を表示", result.Summary!.Summary);
        }

        [Fact]
        public void GetList_NoRows_ReturnsZeroSummary()
        {
            var result = _repo.GetList(new ApprovalRequestCondModel());

            Assert.Empty(result.Rows);
            Assert.Equal("0件中 0 - 0 を表示", result.Summary!.Summary);
        }

        // ─── ヘルパー ──────────────────────────────────────────────────────────

        private long Seed(string title, string requester = "user-a", ApprovalStatus status = ApprovalStatus.Draft, bool delFlag = false)
        {
            using var seed = _db.CreateContext();
            var entity = new ApprovalRequestEntity
            {
                Title = title,
                Content = "内容",
                RequesterUserId = requester,
                Status = status,
                DelFlag = delFlag,
            };
            entity.SetForCreate();
            seed.ApprovalRequest.Add(entity);
            seed.SaveChanges();
            return entity.Id;
        }
    }
}
