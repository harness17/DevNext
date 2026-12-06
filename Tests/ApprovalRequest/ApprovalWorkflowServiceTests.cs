using Dev.CommonLibrary.Entity;
using Microsoft.AspNetCore.Identity;
using Moq;
using Site.Common;
using Site.Entity;
using Site.Models;
using Site.Repository;
using Site.Service;
using Tests.Infrastructure;
using Xunit;

namespace Tests.ApprovalRequest
{
    /// <summary>
    /// 承認ワークフローの所有者チェック（IDOR 対策）・状態遷移・通知連動を検証する。
    /// </summary>
    public class ApprovalWorkflowServiceTests : IDisposable
    {
        private const string Owner = "owner-user";
        private const string Other = "other-user";

        private readonly SqliteTestDb _db = new();
        private readonly DBContext _context;
        private readonly Mock<UserManager<ApplicationUser>> _userManager;
        private readonly ApprovalWorkflowService _service;

        public ApprovalWorkflowServiceTests()
        {
            _context = _db.CreateContext();
            _userManager = TestUserManager.Create()
                .WithUsers(new ApplicationUser { Id = Owner, UserName = "owner@sample.jp" });
            _userManager.Setup(x => x.GetUsersInRoleAsync("Admin")).ReturnsAsync(new List<ApplicationUser>
            {
                new() { Id = "admin-1" },
                new() { Id = "admin-2" },
            });
            _service = new ApprovalWorkflowService(
                _context,
                new ApprovalRequestRepository(_context),
                _userManager.Object,
                new NotificationService(new NotificationRepository(_context)));
        }

        public void Dispose()
        {
            _context.Dispose();
            _db.Dispose();
        }

        // ─── 作成 ──────────────────────────────────────────────────────────────

        [Fact]
        public async Task CreateAsync_DraftSave_SavesDraftWithoutNotification()
        {
            await _service.CreateAsync(new ApprovalRequestFormViewModel { Title = "下書き", Content = "本文" }, Owner);

            using var verify = _db.CreateContext();
            var saved = Assert.Single(verify.ApprovalRequest);
            Assert.Equal(ApprovalStatus.Draft, saved.Status);
            Assert.Equal(Owner, saved.RequesterUserId);
            Assert.Null(saved.RequestedDate);
            Assert.Empty(verify.Notification);
        }

        [Fact]
        public async Task CreateAsync_Submit_SavesPendingAndNotifiesAllAdmins()
        {
            await _service.CreateAsync(
                new ApprovalRequestFormViewModel { Title = "出張申請", Content = "本文", SubmitRequest = true }, Owner);

            using var verify = _db.CreateContext();
            var saved = Assert.Single(verify.ApprovalRequest);
            Assert.Equal(ApprovalStatus.Pending, saved.Status);
            Assert.NotNull(saved.RequestedDate);

            // ポイント: Admin ロールの全ユーザーに 1 件ずつ通知が作られ、遷移先は作成した申請の詳細になる
            var notifications = verify.Notification.OrderBy(n => n.RecipientUserId).ToList();
            Assert.Equal(new[] { "admin-1", "admin-2" }, notifications.Select(n => n.RecipientUserId));
            Assert.All(notifications, n =>
            {
                Assert.Equal("owner@sample.jp さんから申請「出張申請」が届きました", n.Message);
                Assert.Equal($"/ApprovalRequest/Detail/{saved.Id}", n.RelatedUrl);
                Assert.False(n.IsRead);
            });
        }

        [Fact]
        public async Task CreateAsync_SubmitWithUnknownRequester_UsesUserIdInMessage()
        {
            // 申請者が UserManager で見つからない場合はユーザー ID で代替表示する
            await _service.CreateAsync(
                new ApprovalRequestFormViewModel { Title = "申請", Content = "本文", SubmitRequest = true }, "unknown-user");

            using var verify = _db.CreateContext();
            Assert.All(verify.Notification, n => Assert.StartsWith("unknown-user さんから", n.Message));
        }

        // ─── 詳細 ──────────────────────────────────────────────────────────────

        [Fact]
        public async Task GetDetailAsync_ExistingRequest_ResolvesRequesterName()
        {
            var id = Seed(Owner, ApprovalStatus.Pending, "詳細テスト");

            var vm = await _service.GetDetailAsync(id);

            Assert.NotNull(vm);
            Assert.Equal("詳細テスト", vm!.Title);
            Assert.Equal("owner@sample.jp", vm.RequesterName);
        }

        [Fact]
        public async Task GetDetailAsync_UnknownRequester_FallsBackToUserId()
        {
            var id = Seed("deleted-user", ApprovalStatus.Pending);

            var vm = await _service.GetDetailAsync(id);

            Assert.Equal("deleted-user", vm!.RequesterName);
        }

        [Fact]
        public async Task GetDetailAsync_NotFoundOrDeleted_ReturnsNull()
        {
            var deletedId = Seed(Owner, ApprovalStatus.Draft, delFlag: true);

            Assert.Null(await _service.GetDetailAsync(9999));
            Assert.Null(await _service.GetDetailAsync(deletedId));
        }

        // ─── 編集用取得 ────────────────────────────────────────────────────────

        [Fact]
        public void GetForEdit_OwnerAndDraft_ReturnsForm()
        {
            var id = Seed(Owner, ApprovalStatus.Draft, "編集前");

            var form = _service.GetForEdit(id, Owner);

            Assert.NotNull(form);
            Assert.Equal(id, form!.Id);
            Assert.Equal("編集前", form.Title);
        }

        [Fact]
        public void GetForEdit_OtherUsersRequest_ReturnsNull()
        {
            // IDOR 対策: 他人の申請 ID を指定しても編集フォームを返さない
            var id = Seed(Owner, ApprovalStatus.Draft);

            Assert.Null(_service.GetForEdit(id, Other));
        }

        [Theory]
        [InlineData(ApprovalStatus.Pending)]
        [InlineData(ApprovalStatus.Approved)]
        [InlineData(ApprovalStatus.Rejected)]
        public void GetForEdit_NotDraft_ReturnsNull(ApprovalStatus status)
        {
            // 申請後（Draft 以外）は本人でも編集できない
            var id = Seed(Owner, status);

            Assert.Null(_service.GetForEdit(id, Owner));
        }

        [Fact]
        public void GetForEdit_NotFound_ReturnsNull()
        {
            Assert.Null(_service.GetForEdit(9999, Owner));
        }

        // ─── 更新 ──────────────────────────────────────────────────────────────

        [Fact]
        public async Task UpdateAsync_OwnerDraftSave_UpdatesFieldsAndStaysDraft()
        {
            var id = Seed(Owner, ApprovalStatus.Draft, "旧タイトル");

            var result = await _service.UpdateAsync(
                new ApprovalRequestFormViewModel { Id = id, Title = "新タイトル", Content = "新本文" }, Owner);

            Assert.True(result);
            using var verify = _db.CreateContext();
            var saved = verify.ApprovalRequest.Single();
            Assert.Equal("新タイトル", saved.Title);
            Assert.Equal("新本文", saved.Content);
            Assert.Equal(ApprovalStatus.Draft, saved.Status);
            Assert.Empty(verify.Notification);
        }

        [Fact]
        public async Task UpdateAsync_OwnerSubmit_ChangesToPendingAndNotifiesAdmins()
        {
            var id = Seed(Owner, ApprovalStatus.Draft);

            var result = await _service.UpdateAsync(
                new ApprovalRequestFormViewModel { Id = id, Title = "申請します", Content = "本文", SubmitRequest = true }, Owner);

            Assert.True(result);
            using var verify = _db.CreateContext();
            var saved = verify.ApprovalRequest.Single();
            Assert.Equal(ApprovalStatus.Pending, saved.Status);
            Assert.NotNull(saved.RequestedDate);
            Assert.Equal(2, verify.Notification.Count());
        }

        [Fact]
        public async Task UpdateAsync_OtherUsersRequest_ReturnsFalseAndKeepsData()
        {
            // IDOR 対策: 他人の申請は更新できず、DB の値も変わらない
            var id = Seed(Owner, ApprovalStatus.Draft, "元のタイトル");

            var result = await _service.UpdateAsync(
                new ApprovalRequestFormViewModel { Id = id, Title = "改ざん", Content = "改ざん", SubmitRequest = true }, Other);

            Assert.False(result);
            using var verify = _db.CreateContext();
            var saved = verify.ApprovalRequest.Single();
            Assert.Equal("元のタイトル", saved.Title);
            Assert.Equal(ApprovalStatus.Draft, saved.Status);
            Assert.Empty(verify.Notification);
        }

        [Fact]
        public async Task UpdateAsync_PendingRequest_ReturnsFalse()
        {
            var id = Seed(Owner, ApprovalStatus.Pending);

            var result = await _service.UpdateAsync(
                new ApprovalRequestFormViewModel { Id = id, Title = "変更", Content = "変更" }, Owner);

            Assert.False(result);
        }

        [Fact]
        public async Task UpdateAsync_NotFound_ReturnsFalse()
        {
            var result = await _service.UpdateAsync(
                new ApprovalRequestFormViewModel { Id = 9999, Title = "x", Content = "x" }, Owner);

            Assert.False(result);
        }

        // ─── 承認・却下 ────────────────────────────────────────────────────────

        [Fact]
        public async Task ApproveAsync_Pending_ApprovesAndNotifiesRequester()
        {
            var id = Seed(Owner, ApprovalStatus.Pending, "経費申請");

            var result = await _service.ApproveAsync(id, "問題ありません");

            Assert.True(result);
            using var verify = _db.CreateContext();
            var saved = verify.ApprovalRequest.Single();
            Assert.Equal(ApprovalStatus.Approved, saved.Status);
            Assert.Equal("問題ありません", saved.ApproverComment);
            Assert.NotNull(saved.ApprovedDate);

            var notification = Assert.Single(verify.Notification);
            Assert.Equal(Owner, notification.RecipientUserId);
            Assert.Equal("申請「経費申請」が承認されました", notification.Message);
        }

        [Theory]
        [InlineData(ApprovalStatus.Draft)]
        [InlineData(ApprovalStatus.Approved)]
        [InlineData(ApprovalStatus.Rejected)]
        public async Task ApproveAsync_NotPending_ReturnsFalseWithoutNotification(ApprovalStatus status)
        {
            // 状態遷移は Pending → Approved のみ許可する（二重承認・下書きの承認を防ぐ）
            var id = Seed(Owner, status);

            var result = await _service.ApproveAsync(id, null);

            Assert.False(result);
            using var verify = _db.CreateContext();
            Assert.Equal(status, verify.ApprovalRequest.Single().Status);
            Assert.Empty(verify.Notification);
        }

        [Fact]
        public async Task ApproveAsync_NotFound_ReturnsFalse()
        {
            Assert.False(await _service.ApproveAsync(9999, null));
        }

        [Fact]
        public async Task RejectAsync_Pending_RejectsAndNotifiesRequester()
        {
            var id = Seed(Owner, ApprovalStatus.Pending, "経費申請");

            var result = await _service.RejectAsync(id, "金額を確認してください");

            Assert.True(result);
            using var verify = _db.CreateContext();
            var saved = verify.ApprovalRequest.Single();
            Assert.Equal(ApprovalStatus.Rejected, saved.Status);
            Assert.Equal("金額を確認してください", saved.ApproverComment);
            Assert.NotNull(saved.ApprovedDate);

            var notification = Assert.Single(verify.Notification);
            Assert.Equal(Owner, notification.RecipientUserId);
            Assert.Equal("申請「経費申請」が却下されました", notification.Message);
        }

        [Theory]
        [InlineData(ApprovalStatus.Draft)]
        [InlineData(ApprovalStatus.Approved)]
        [InlineData(ApprovalStatus.Rejected)]
        public async Task RejectAsync_NotPending_ReturnsFalseWithoutNotification(ApprovalStatus status)
        {
            var id = Seed(Owner, status);

            var result = await _service.RejectAsync(id, null);

            Assert.False(result);
            using var verify = _db.CreateContext();
            Assert.Equal(status, verify.ApprovalRequest.Single().Status);
            Assert.Empty(verify.Notification);
        }

        // ─── 削除 ──────────────────────────────────────────────────────────────

        [Fact]
        public void GetForDelete_OwnerAndDraft_ReturnsViewModel()
        {
            var id = Seed(Owner, ApprovalStatus.Draft, "削除対象");

            var vm = _service.GetForDelete(id, Owner);

            Assert.NotNull(vm);
            Assert.Equal("削除対象", vm!.Title);
        }

        [Fact]
        public void GetForDelete_OtherUserOrNotDraft_ReturnsNull()
        {
            var draftId = Seed(Owner, ApprovalStatus.Draft);
            var pendingId = Seed(Owner, ApprovalStatus.Pending);

            Assert.Null(_service.GetForDelete(draftId, Other));
            Assert.Null(_service.GetForDelete(pendingId, Owner));
            Assert.Null(_service.GetForDelete(9999, Owner));
        }

        [Fact]
        public void Delete_OwnerAndDraft_LogicallyDeletes()
        {
            var id = Seed(Owner, ApprovalStatus.Draft);

            var result = _service.Delete(id, Owner);

            Assert.True(result);
            using var verify = _db.CreateContext();
            // ポイント: 物理削除ではなく DelFlag を立てるだけであることを確認する
            var saved = verify.ApprovalRequest.Single();
            Assert.True(saved.DelFlag);
            Assert.Null(_service.GetForEdit(id, Owner));
        }

        [Fact]
        public void Delete_OtherUsersRequest_ReturnsFalseAndKeepsData()
        {
            // IDOR 対策: 他人の申請は削除できない
            var id = Seed(Owner, ApprovalStatus.Draft);

            Assert.False(_service.Delete(id, Other));

            using var verify = _db.CreateContext();
            Assert.False(verify.ApprovalRequest.Single().DelFlag);
        }

        [Fact]
        public void Delete_PendingRequest_ReturnsFalse()
        {
            var id = Seed(Owner, ApprovalStatus.Pending);

            Assert.False(_service.Delete(id, Owner));
        }

        // ─── 一覧 ──────────────────────────────────────────────────────────────

        [Fact]
        public void GetList_Member_ReturnsOnlyOwnRequests()
        {
            Seed(Owner, ApprovalStatus.Draft, "自分の申請");
            Seed(Other, ApprovalStatus.Pending, "他人の申請");

            var model = _service.GetList(new ApprovalRequestIndexViewModel(), Owner, isAdmin: false);

            var row = Assert.Single(model.RowData!.Rows);
            Assert.Equal("自分の申請", row.Title);
        }

        [Fact]
        public void GetList_Admin_ReturnsAllRequests()
        {
            Seed(Owner, ApprovalStatus.Draft);
            Seed(Other, ApprovalStatus.Pending);

            var model = _service.GetList(new ApprovalRequestIndexViewModel(), "admin-1", isAdmin: true);

            Assert.Equal(2, model.RowData!.Rows.Count);
        }

        [Fact]
        public void GetList_NumericStatusCondition_FiltersByStatus()
        {
            Seed(Owner, ApprovalStatus.Draft);
            Seed(Owner, ApprovalStatus.Pending);

            var model = new ApprovalRequestIndexViewModel
            {
                Cond = new ApprovalRequestCondViewModel { Status = ((int)ApprovalStatus.Pending).ToString() },
            };
            model = _service.GetList(model, Owner, isAdmin: false);

            var row = Assert.Single(model.RowData!.Rows);
            Assert.Equal(ApprovalStatus.Pending, row.Status);
        }

        // 回帰防止: ドロップダウンは Enum 名（"Pending"）を送るため、int.TryParse に戻すと絞り込みが黙って無視される
        [Fact]
        public void GetList_StatusConditionFromDropdown_FiltersByStatus()
        {
            Seed(Owner, ApprovalStatus.Draft);
            Seed(Owner, ApprovalStatus.Pending);

            var model = _service.GetList(new ApprovalRequestIndexViewModel(), Owner, isAdmin: false);
            // 画面のドロップダウンが実際に送る値（StatusList の Value）で検索する
            var pendingValue = model.Cond!.StatusList.Single(x => x.Text == "申請中").Value;

            model = _service.GetList(new ApprovalRequestIndexViewModel
            {
                Cond = new ApprovalRequestCondViewModel { Status = pendingValue },
            }, Owner, isAdmin: false);

            var row = Assert.Single(model.RowData!.Rows);
            Assert.Equal(ApprovalStatus.Pending, row.Status);
        }

        [Theory]
        [InlineData("pending")] // 大文字小文字は区別しない
        [InlineData("PENDING")]
        public void GetList_StatusNameIgnoringCase_FiltersByStatus(string status)
        {
            Seed(Owner, ApprovalStatus.Draft);
            Seed(Owner, ApprovalStatus.Pending);

            var model = _service.GetList(new ApprovalRequestIndexViewModel
            {
                Cond = new ApprovalRequestCondViewModel { Status = status },
            }, Owner, isAdmin: false);

            Assert.Equal(ApprovalStatus.Pending, Assert.Single(model.RowData!.Rows).Status);
        }

        [Theory]
        [InlineData("99")]       // 未定義の数値
        [InlineData("0")]
        [InlineData("Unknown")]  // 未定義の名前
        [InlineData("")]         // 「すべて」選択
        [InlineData("1,2")]      // カンマ区切りの数値
        // 回帰防止: Enum.TryParse はカンマ区切りの名前を OR 結合し、"Draft,Pending" が 3（Approved）に化ける
        [InlineData("Draft,Pending")]
        public void GetList_InvalidOrEmptyStatus_IgnoresCondition(string status)
        {
            // URL 改ざん等で不正な値が来ても例外にせず、絞り込みなし（全状態）として扱う
            Seed(Owner, ApprovalStatus.Draft);
            Seed(Owner, ApprovalStatus.Pending);

            var model = _service.GetList(new ApprovalRequestIndexViewModel
            {
                Cond = new ApprovalRequestCondViewModel { Status = status },
            }, Owner, isAdmin: false);

            Assert.Equal(2, model.RowData!.Rows.Count);
        }

        [Fact]
        public void GetList_PopulatesStatusDropdown()
        {
            var model = _service.GetList(new ApprovalRequestIndexViewModel(), Owner, isAdmin: false);

            Assert.Equal(new[] { "下書き", "申請中", "承認済み", "却下" }, model.Cond!.StatusList.Select(x => x.Text));
        }

        // ─── ヘルパー ──────────────────────────────────────────────────────────

        private long Seed(string requester, ApprovalStatus status, string title = "申請", bool delFlag = false)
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
