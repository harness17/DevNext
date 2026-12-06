using Dev.CommonLibrary.Entity;
using Microsoft.AspNetCore.Identity;
using Moq;
using Site.Common;
using Site.Entity;
using Site.Entity.Enums;
using Site.Models;
using Site.Repository;
using Site.Service;
using Tests.Infrastructure;
using Xunit;

namespace Tests.Schedule
{
    /// <summary>
    /// スケジュールの閲覧権限・作成者チェック（IDOR 対策）・参加者管理・期間取得を検証する。
    /// </summary>
    public class ScheduleServiceTests : IDisposable
    {
        private const string Owner = "owner-user";
        private const string Guest = "guest-user";
        private const string Other = "other-user";

        private readonly SqliteTestDb _db = new();
        private readonly DBContext _context;
        private readonly Mock<UserManager<ApplicationUser>> _userManager;
        private readonly ScheduleService _service;

        public ScheduleServiceTests()
        {
            _context = _db.CreateContext();
            SeedUsers();
            _userManager = TestUserManager.Create().WithUsers(_context.Users.ToArray());
            // ポイント: 参加者候補リストは Users に対して ToListAsync を呼ぶため、非同期クエリに対応した DbSet を返す
            _userManager.Setup(x => x.Users).Returns(_context.Users);
            _service = new ScheduleService(_context, _userManager.Object, new ScheduleRepository(_context));
        }

        public void Dispose()
        {
            _context.Dispose();
            _db.Dispose();
        }

        // ─── 作成 ──────────────────────────────────────────────────────────────

        [Fact]
        public void Create_ExcludesOwnerAndDuplicatesFromParticipants()
        {
            var vm = NewForm("会議");
            vm.ParticipantUserIds = new List<string> { Guest, Owner, Guest, Other };

            _service.Create(vm, Owner);

            using var verify = _db.CreateContext();
            var ev = verify.ScheduleEvent.Single();
            Assert.Equal(Owner, ev.OwnerId);
            // ポイント: 作成者自身は参加者に含めず、重複指定は 1 件にまとめる
            var participants = verify.ScheduleEventParticipant.OrderBy(p => p.UserId).ToList();
            Assert.Equal(new[] { Guest, Other }, participants.Select(p => p.UserId));
            Assert.All(participants, p =>
            {
                Assert.Equal(ev.Id, p.EventId);
                Assert.Equal(ParticipantStatus.Invited, p.Status);
            });
        }

        [Fact]
        public void Create_Weekly_StoresSortedDistinctDaysOfWeek()
        {
            var vm = NewForm("週次");
            vm.RecurrenceType = RecurrenceType.Weekly;
            vm.RecurrenceEndDate = new DateTime(2026, 6, 30);
            vm.SelectedDaysOfWeek = new List<int> { 5, 1, 3, 1 };

            _service.Create(vm, Owner);

            using var verify = _db.CreateContext();
            var ev = verify.ScheduleEvent.Single();
            Assert.Equal("1,3,5", ev.RecurrenceDaysOfWeek);
            Assert.Equal(new DateTime(2026, 6, 30), ev.RecurrenceEndDate);
        }

        [Fact]
        public void Create_NonRecurring_ClearsRecurrenceEndDateAndDays()
        {
            // 繰り返しなしの場合、フォームに残った終了日・曜日は保存しない
            var vm = NewForm("単発");
            vm.RecurrenceEndDate = new DateTime(2026, 6, 30);
            vm.SelectedDaysOfWeek = new List<int> { 1 };

            _service.Create(vm, Owner);

            using var verify = _db.CreateContext();
            var ev = verify.ScheduleEvent.Single();
            Assert.Null(ev.RecurrenceEndDate);
            Assert.Null(ev.RecurrenceDaysOfWeek);
        }

        [Fact]
        public void Create_DailyWithDays_DoesNotStoreDaysOfWeek()
        {
            // 曜日指定は週次のときだけ意味を持つ
            var vm = NewForm("毎日");
            vm.RecurrenceType = RecurrenceType.Daily;
            vm.SelectedDaysOfWeek = new List<int> { 1, 2 };

            _service.Create(vm, Owner);

            using var verify = _db.CreateContext();
            Assert.Null(verify.ScheduleEvent.Single().RecurrenceDaysOfWeek);
        }

        // ─── 詳細（閲覧権限） ─────────────────────────────────────────────────

        [Fact]
        public async Task GetDetailAsync_SharedEvent_VisibleToAnyUser()
        {
            var id = SeedEvent(Owner, isShared: true);

            Assert.NotNull(await _service.GetDetailAsync(id, Other));
        }

        [Fact]
        public async Task GetDetailAsync_OwnPrivateEvent_Visible()
        {
            var id = SeedEvent(Owner, isShared: false);

            var dto = await _service.GetDetailAsync(id, Owner);

            Assert.NotNull(dto);
            Assert.Equal("owner@sample.jp", dto!.OwnerName);
        }

        [Fact]
        public async Task GetDetailAsync_PrivateEventAsParticipant_Visible()
        {
            var id = SeedEvent(Owner, isShared: false, participants: (Guest, ParticipantStatus.Accepted));

            Assert.NotNull(await _service.GetDetailAsync(id, Guest));
        }

        [Fact]
        public async Task GetDetailAsync_OtherUsersPrivateEvent_ReturnsNull()
        {
            // IDOR 対策: 共有でも本人でも参加者でもない予定は詳細を返さない
            var id = SeedEvent(Owner, isShared: false, participants: (Guest, ParticipantStatus.Invited));

            Assert.Null(await _service.GetDetailAsync(id, Other));
        }

        [Fact]
        public async Task GetDetailAsync_NotFoundOrDeleted_ReturnsNull()
        {
            var deletedId = SeedEvent(Owner, isShared: true, delFlag: true);

            Assert.Null(await _service.GetDetailAsync(9999, Owner));
            Assert.Null(await _service.GetDetailAsync(deletedId, Owner));
        }

        [Fact]
        public async Task GetDetailAsync_MapsParticipantStatusLabels()
        {
            var id = SeedEvent(Owner, isShared: true,
                participants: new[]
                {
                    (Guest, ParticipantStatus.Accepted),
                    (Other, ParticipantStatus.Declined),
                    ("unknown-user", ParticipantStatus.Tentative),
                });

            var dto = await _service.GetDetailAsync(id, Owner);

            var labels = dto!.Participants.ToDictionary(p => p.UserId);
            Assert.Equal("承諾", labels[Guest].StatusLabel);
            Assert.Equal("guest@sample.jp", labels[Guest].UserName);
            Assert.Equal("辞退", labels[Other].StatusLabel);
            // ポイント: 未定義の表示ラベル（Tentative 等）は「未回答」扱い、未登録ユーザーは ID で代替表示する
            Assert.Equal("未回答", labels["unknown-user"].StatusLabel);
            Assert.Equal("unknown-user", labels["unknown-user"].UserName);
        }

        // ─── 編集用取得 ────────────────────────────────────────────────────────

        [Fact]
        public async Task GetForEditAsync_Owner_ReturnsFormWithParticipantsAndUserList()
        {
            var id = SeedEvent(Owner, isShared: true, participants: (Guest, ParticipantStatus.Accepted));

            var form = await _service.GetForEditAsync(id, Owner);

            Assert.NotNull(form);
            Assert.Equal(new[] { Guest }, form!.ParticipantUserIds);
            // 参加者候補には作成者本人を含めない
            Assert.DoesNotContain(form.UserList, u => u.Value == Owner);
            Assert.Equal(2, form.UserList.Count);
        }

        [Fact]
        public async Task GetForEditAsync_InvalidDaysOfWeekData_SkipsInvalidValues()
        {
            // DB に不整合な曜日文字列が入っていても例外にせず、有効な値だけを復元する
            var id = SeedEvent(Owner, isShared: false, daysOfWeek: "1, x,3,");

            var form = await _service.GetForEditAsync(id, Owner);

            Assert.Equal(new[] { 1, 3 }, form!.SelectedDaysOfWeek);
        }

        [Fact]
        public async Task GetForEditAsync_NonOwner_ReturnsNull()
        {
            // 参加者であっても編集は作成者のみ
            var id = SeedEvent(Owner, isShared: true, participants: (Guest, ParticipantStatus.Accepted));

            Assert.Null(await _service.GetForEditAsync(id, Guest));
            Assert.Null(await _service.GetForEditAsync(9999, Owner));
        }

        [Fact]
        public async Task BuildCreateFormAsync_DefaultStart_SetsOneHourRangeAndExcludesSelf()
        {
            var start = new DateTime(2026, 5, 1, 13, 0, 0);

            var form = await _service.BuildCreateFormAsync(Owner, start);

            Assert.Equal(start, form.StartDate);
            Assert.Equal(start.AddHours(1), form.EndDate);
            Assert.DoesNotContain(form.UserList, u => u.Value == Owner);
        }

        // ─── 更新 ──────────────────────────────────────────────────────────────

        [Fact]
        public void Update_Owner_SavesHistoryOfPreviousStateAndUpdates()
        {
            var id = SeedEvent(Owner, isShared: false, title: "旧件名");

            var vm = NewForm("新件名");
            vm.Id = id;
            var result = _service.Update(vm, Owner);

            Assert.True(result);
            using var verify = _db.CreateContext();
            Assert.Equal("新件名", verify.ScheduleEvent.Single().Title);
            // ポイント: 更新前の状態が履歴テーブルに残ることを確認する
            var history = Assert.Single(verify.ScheduleEventHistory);
            Assert.Equal(id, history.Id);
            Assert.Equal("旧件名", history.Title);
        }

        [Fact]
        public void Update_KeepsExistingParticipantStatusAndInvitesNewOnes()
        {
            var id = SeedEvent(Owner, isShared: true,
                participants: new[] { (Guest, ParticipantStatus.Accepted), (Other, ParticipantStatus.Declined) });

            var vm = NewForm("更新");
            vm.Id = id;
            vm.IsShared = true;
            // Other を外し、新たに third-user を追加する
            vm.ParticipantUserIds = new List<string> { Guest, "third-user" };
            _service.Update(vm, Owner);

            using var verify = _db.CreateContext();
            var active = verify.ScheduleEventParticipant.Where(p => !p.DelFlag).ToDictionary(p => p.UserId);
            Assert.Equal(2, active.Count);
            Assert.Equal(ParticipantStatus.Accepted, active[Guest].Status);
            Assert.Equal(ParticipantStatus.Invited, active["third-user"].Status);
            // 外した参加者は論理削除される
            Assert.Contains(verify.ScheduleEventParticipant, p => p.UserId == Other && p.DelFlag);
        }

        [Fact]
        public void Update_NonOwner_ReturnsFalseAndKeepsData()
        {
            // IDOR 対策: 参加者であっても作成者以外は更新できない
            var id = SeedEvent(Owner, isShared: true, title: "元の件名", participants: (Guest, ParticipantStatus.Accepted));

            var vm = NewForm("改ざん");
            vm.Id = id;
            var result = _service.Update(vm, Guest);

            Assert.False(result);
            using var verify = _db.CreateContext();
            Assert.Equal("元の件名", verify.ScheduleEvent.Single().Title);
            Assert.Empty(verify.ScheduleEventHistory);
        }

        [Fact]
        public void Update_NotFound_ReturnsFalse()
        {
            var vm = NewForm("x");
            vm.Id = 9999;

            Assert.False(_service.Update(vm, Owner));
        }

        // ─── 削除 ──────────────────────────────────────────────────────────────

        [Fact]
        public void Delete_Owner_LogicallyDeletesEventAndParticipants()
        {
            var id = SeedEvent(Owner, isShared: true, participants: (Guest, ParticipantStatus.Accepted));

            var result = _service.Delete(id, Owner);

            Assert.True(result);
            using var verify = _db.CreateContext();
            Assert.True(verify.ScheduleEvent.Single().DelFlag);
            Assert.All(verify.ScheduleEventParticipant, p => Assert.True(p.DelFlag));
        }

        [Fact]
        public void Delete_NonOwner_ReturnsFalseAndKeepsData()
        {
            var id = SeedEvent(Owner, isShared: true);

            Assert.False(_service.Delete(id, Other));

            using var verify = _db.CreateContext();
            Assert.False(verify.ScheduleEvent.Single().DelFlag);
        }

        // ─── 参加ステータス ──────────────────────────────────────────────────

        [Fact]
        public void UpdateParticipantStatus_Participant_UpdatesStatus()
        {
            var id = SeedEvent(Owner, isShared: true, participants: (Guest, ParticipantStatus.Invited));

            var result = _service.UpdateParticipantStatus(id, Guest, ParticipantStatus.Accepted);

            Assert.True(result);
            using var verify = _db.CreateContext();
            Assert.Equal(ParticipantStatus.Accepted, verify.ScheduleEventParticipant.Single().Status);
        }

        [Fact]
        public void UpdateParticipantStatus_NotParticipant_ReturnsFalse()
        {
            // 招待されていないユーザーは参加ステータスを登録できない（作成者自身も参加者ではない）
            var id = SeedEvent(Owner, isShared: true, participants: (Guest, ParticipantStatus.Invited));

            Assert.False(_service.UpdateParticipantStatus(id, Other, ParticipantStatus.Accepted));
            Assert.False(_service.UpdateParticipantStatus(id, Owner, ParticipantStatus.Accepted));
        }

        // ─── カレンダー期間取得 ──────────────────────────────────────────────

        private static readonly DateTime RangeStart = new(2026, 5, 1);
        private static readonly DateTime RangeEnd = new(2026, 6, 1);

        [Fact]
        public void GetEventsForRange_FiltersByVisibility()
        {
            var ownPrivate = SeedEvent(Owner, isShared: false, title: "自分の個人予定");
            var shared = SeedEvent(Other, isShared: true, title: "他人の共有予定");
            var invited = SeedEvent(Other, isShared: false, title: "招待された個人予定", participants: (Owner, ParticipantStatus.Invited));
            SeedEvent(Other, isShared: false, title: "他人の個人予定");
            SeedEvent(Owner, isShared: true, title: "削除済み", delFlag: true);

            var result = _service.GetEventsForRange(RangeStart, RangeEnd, Owner);

            Assert.Equal(
                new[] { ownPrivate, shared, invited }.Select(x => x.ToString()).OrderBy(x => x),
                result.Select(x => x.Id).OrderBy(x => x));
        }

        [Fact]
        public void GetEventsForRange_AssignsColorByOwnershipAndSharing()
        {
            var ownPrivate = SeedEvent(Owner, isShared: false);
            var ownShared = SeedEvent(Owner, isShared: true);
            var othersShared = SeedEvent(Other, isShared: true);

            var colors = _service.GetEventsForRange(RangeStart, RangeEnd, Owner).ToDictionary(x => x.Id, x => x.Color);

            Assert.Equal("#0d6efd", colors[ownPrivate.ToString()]);   // 個人: 青
            Assert.Equal("#198754", colors[ownShared.ToString()]);    // 共有・自分作成: 緑
            Assert.Equal("#fd7e14", colors[othersShared.ToString()]); // 招待（他人の共有）: 橙
        }

        [Fact]
        public void GetEventsForRange_NonRecurringOutsideRange_Excluded()
        {
            SeedEvent(Owner, isShared: false, start: new DateTime(2026, 4, 10, 9, 0, 0));
            SeedEvent(Owner, isShared: false, start: new DateTime(2026, 6, 10, 9, 0, 0));

            Assert.Empty(_service.GetEventsForRange(RangeStart, RangeEnd, Owner));
        }

        [Fact]
        public void GetEventsForRange_RecurringEvent_ExpandsOccurrencesKeepingDuration()
        {
            // 4/27 開始・毎週月曜・2時間の予定 → 5月中の月曜（4,11,18,25日）に展開される
            SeedEvent(Owner, isShared: false,
                start: new DateTime(2026, 4, 27, 10, 0, 0),
                duration: TimeSpan.FromHours(2),
                recurrence: RecurrenceType.Weekly,
                daysOfWeek: "1");

            var result = _service.GetEventsForRange(RangeStart, RangeEnd, Owner);

            Assert.Equal(
                new[] { "2026-05-04T10:00:00", "2026-05-11T10:00:00", "2026-05-18T10:00:00", "2026-05-25T10:00:00" },
                result.Select(x => x.Start).OrderBy(x => x));
            Assert.All(result, x => Assert.Equal(DateTime.Parse(x.Start).AddHours(2), DateTime.Parse(x.End)));
        }

        [Fact]
        public void GetEventsForRange_RecurrenceEndedBeforeRange_Excluded()
        {
            SeedEvent(Owner, isShared: false,
                start: new DateTime(2026, 3, 2, 10, 0, 0),
                recurrence: RecurrenceType.Daily,
                recurrenceEnd: new DateTime(2026, 4, 30));

            Assert.Empty(_service.GetEventsForRange(RangeStart, RangeEnd, Owner));
        }

        // ─── ヘルパー ──────────────────────────────────────────────────────────

        private void SeedUsers()
        {
            _context.Users.AddRange(
                new ApplicationUser { Id = Owner, UserName = "owner@sample.jp" },
                new ApplicationUser { Id = Guest, UserName = "guest@sample.jp" },
                new ApplicationUser { Id = Other, UserName = "other@sample.jp" });
            _context.SaveChanges();
        }

        private static ScheduleEventFormViewModel NewForm(string title) => new()
        {
            Title = title,
            StartDate = new DateTime(2026, 5, 10, 9, 0, 0),
            EndDate = new DateTime(2026, 5, 10, 10, 0, 0),
        };

        private long SeedEvent(
            string owner,
            bool isShared,
            string title = "予定",
            bool delFlag = false,
            DateTime? start = null,
            TimeSpan? duration = null,
            RecurrenceType recurrence = RecurrenceType.None,
            DateTime? recurrenceEnd = null,
            string? daysOfWeek = null,
            params (string userId, ParticipantStatus status)[] participants)
        {
            using var seed = _db.CreateContext();
            var startDate = start ?? new DateTime(2026, 5, 10, 9, 0, 0);
            var ev = new ScheduleEventEntity
            {
                Title = title,
                OwnerId = owner,
                IsShared = isShared,
                StartDate = startDate,
                EndDate = startDate + (duration ?? TimeSpan.FromHours(1)),
                RecurrenceType = recurrence,
                RecurrenceEndDate = recurrenceEnd,
                RecurrenceDaysOfWeek = daysOfWeek,
                DelFlag = delFlag,
            };
            ev.SetForCreate();
            seed.ScheduleEvent.Add(ev);
            seed.SaveChanges();

            foreach (var (userId, status) in participants)
            {
                var p = new ScheduleEventParticipantEntity { EventId = ev.Id, UserId = userId, Status = status };
                p.SetForCreate();
                seed.ScheduleEventParticipant.Add(p);
            }
            seed.SaveChanges();
            return ev.Id;
        }
    }
}
