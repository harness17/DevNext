using Site.Common;
using Site.Entity;
using Site.Repository;
using Site.Service;
using Tests.Infrastructure;
using Xunit;

namespace Tests.Notification
{
    /// <summary>
    /// 通知の作成・取得・既読更新を検証する。
    /// 既読更新は ExecuteUpdateAsync で SQL を直接発行するため、SQLite 上で実際の更新結果を確認する。
    /// </summary>
    public class NotificationServiceTests : IDisposable
    {
        private const string Me = "me";
        private const string Other = "other";

        private readonly SqliteTestDb _db = new();
        private readonly DBContext _context;
        private readonly NotificationService _service;

        public NotificationServiceTests()
        {
            _context = _db.CreateContext();
            _service = new NotificationService(new NotificationRepository(_context));
        }

        public void Dispose()
        {
            _context.Dispose();
            _db.Dispose();
        }

        // ─── 作成 ──────────────────────────────────────────────────────────────

        [Fact]
        public async Task CreateAsync_SavesUnreadNotification()
        {
            await _service.CreateAsync(Me, "メッセージ", "/ApprovalRequest/Detail/1");

            using var verify = _db.CreateContext();
            var saved = Assert.Single(verify.Notification);
            Assert.Equal(Me, saved.RecipientUserId);
            Assert.Equal("メッセージ", saved.Message);
            Assert.Equal("/ApprovalRequest/Detail/1", saved.RelatedUrl);
            Assert.False(saved.IsRead);
        }

        [Fact]
        public async Task CreateForMultipleAsync_CreatesOnePerRecipient()
        {
            await _service.CreateForMultipleAsync(new[] { "a", "b", "c" }, "一斉通知");

            using var verify = _db.CreateContext();
            Assert.Equal(new[] { "a", "b", "c" }, verify.Notification.Select(n => n.RecipientUserId).OrderBy(x => x));
            Assert.All(verify.Notification, n => Assert.Equal("一斉通知", n.Message));
        }

        [Fact]
        public async Task CreateForMultipleAsync_EmptyRecipients_CreatesNothing()
        {
            // Admin が 0 人の場合など、宛先が空でも例外にならず何も登録しない
            await _service.CreateForMultipleAsync(Array.Empty<string>(), "通知");

            using var verify = _db.CreateContext();
            Assert.Empty(verify.Notification);
        }

        // ─── 取得 ──────────────────────────────────────────────────────────────

        [Fact]
        public async Task GetUnreadCountAsync_CountsOnlyOwnUnreadAndNotDeleted()
        {
            Seed(Me);
            Seed(Me);
            Seed(Me, isRead: true);
            Seed(Me, delFlag: true);
            Seed(Other);

            Assert.Equal(2, await _service.GetUnreadCountAsync(Me));
        }

        [Fact]
        public async Task GetUnreadCountAsync_NoNotifications_ReturnsZero()
        {
            Assert.Equal(0, await _service.GetUnreadCountAsync(Me));
        }

        [Fact]
        public async Task GetRecentAsync_ReturnsOwnNotificationsNewestFirst()
        {
            var baseTime = new DateTime(2026, 5, 1, 9, 0, 0);
            Seed(Me, message: "古い", createDate: baseTime);
            Seed(Me, message: "新しい", createDate: baseTime.AddHours(2));
            Seed(Me, message: "中間", createDate: baseTime.AddHours(1));
            Seed(Me, message: "削除済み", createDate: baseTime.AddHours(3), delFlag: true);
            Seed(Other, message: "他人宛", createDate: baseTime.AddHours(4));

            var result = await _service.GetRecentAsync(Me);

            Assert.Equal(new[] { "新しい", "中間", "古い" }, result.Select(n => n.Message));
        }

        [Fact]
        public async Task GetRecentAsync_MoreThanCount_ReturnsLatestOnly()
        {
            var baseTime = new DateTime(2026, 5, 1, 9, 0, 0);
            for (var i = 0; i < 12; i++)
                Seed(Me, message: $"通知{i}", createDate: baseTime.AddMinutes(i));

            var defaultResult = await _service.GetRecentAsync(Me);
            var limited = await _service.GetRecentAsync(Me, count: 3);

            // ポイント: 既定の上限は 10 件
            Assert.Equal(10, defaultResult.Count);
            Assert.Equal(new[] { "通知11", "通知10", "通知9" }, limited.Select(n => n.Message));
        }

        // ─── 既読更新 ──────────────────────────────────────────────────────────

        [Fact]
        public async Task MarkAsReadAsync_OwnNotification_MarksAsRead()
        {
            var id = Seed(Me);

            await _service.MarkAsReadAsync(id, Me);

            using var verify = _db.CreateContext();
            var saved = verify.Notification.Single();
            Assert.True(saved.IsRead);
            Assert.Equal(Me, saved.UpdateApplicationUserId);
        }

        [Fact]
        public async Task MarkAsReadAsync_OtherUsersNotification_DoesNotChange()
        {
            // IDOR 対策: 他人の通知 ID を指定しても既読にならない
            var id = Seed(Other);

            await _service.MarkAsReadAsync(id, Me);

            using var verify = _db.CreateContext();
            Assert.False(verify.Notification.Single().IsRead);
        }

        [Fact]
        public async Task MarkAsReadAsync_NotFound_DoesNotThrow()
        {
            await _service.MarkAsReadAsync(9999, Me);
        }

        [Fact]
        public async Task MarkAllAsReadAsync_MarksOnlyOwnUnread()
        {
            Seed(Me);
            Seed(Me);
            Seed(Other);

            await _service.MarkAllAsReadAsync(Me);

            using var verify = _db.CreateContext();
            Assert.All(verify.Notification.Where(n => n.RecipientUserId == Me), n => Assert.True(n.IsRead));
            Assert.False(verify.Notification.Single(n => n.RecipientUserId == Other).IsRead);
            Assert.Equal(0, await _service.GetUnreadCountAsync(Me));
        }

        // ─── ヘルパー ──────────────────────────────────────────────────────────

        private long Seed(string recipient, string message = "通知", bool isRead = false, bool delFlag = false, DateTime? createDate = null)
        {
            using var seed = _db.CreateContext();
            var entity = new NotificationEntity
            {
                RecipientUserId = recipient,
                Message = message,
                IsRead = isRead,
                DelFlag = delFlag,
            };
            entity.SetForCreate();
            // 並び順を検証するテストのため、作成日時は明示指定できるようにする
            if (createDate.HasValue) entity.CreateDate = createDate.Value;
            seed.Notification.Add(entity);
            seed.SaveChanges();
            return entity.Id;
        }
    }
}
