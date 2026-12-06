using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Moq;
using PdfSample.Common;
using PdfSample.Data;
using PdfSample.Entity;
using PdfSample.Models;
using PdfSample.Repository;
using PdfSample.Service;
using Tests.Infrastructure;
using Xunit;

// ポイント: 名前空間を Tests.Samples.PdfSample にすると、ブロック内で PdfSample が
//           テスト側の名前空間に解決され Sample の型を参照できなくなるため、Sample 名と同じ区切りを避ける
namespace Tests.Samples.Pdf
{
    /// <summary>
    /// 請求書の所有者チェック（IDOR 対策）と明細行の登録・入れ替え・論理削除を検証する。
    /// </summary>
    public class PdfSampleServiceTests : IDisposable
    {
        private const string Owner = "owner-user";
        private const string Other = "other-user";

        private readonly SqliteTestContext<PdfSampleDbContext> _db = new(o => new PdfSampleDbContext(o));
        private readonly List<PdfSampleDbContext> _contexts = new();

        public void Dispose()
        {
            foreach (var c in _contexts) c.Dispose();
            _db.Dispose();
        }

        // ─── 所有者チェック ────────────────────────────────────────────────────

        [Fact]
        public void GetInvoiceDetail_Owner_ReturnsDetailWithActiveItemsOnly()
        {
            var id = SeedInvoice(Owner, ("作業費", 2, 1000m), ("交通費", 1, 500m));
            DeleteFirstItem(id);

            var detail = CreateService(Owner).GetInvoiceDetail(id);

            Assert.NotNull(detail);
            // ポイント: 論理削除済みの明細は表示しない
            var item = Assert.Single(detail!.Items);
            Assert.Equal("交通費", item.Description);
        }

        [Fact]
        public void GetInvoiceDetail_OtherUser_ReturnsNull()
        {
            // IDOR 対策: 他人の請求書 ID を指定しても詳細を返さない
            var id = SeedInvoice(Owner, ("作業費", 1, 1000m));

            Assert.Null(CreateService(Other).GetInvoiceDetail(id));
        }

        [Fact]
        public void GetInvoiceDetail_Admin_CanAccessOthersInvoice()
        {
            var id = SeedInvoice(Owner, ("作業費", 1, 1000m));

            Assert.NotNull(CreateService("admin-user", isAdmin: true).GetInvoiceDetail(id));
        }

        [Fact]
        public void GetInvoiceDetail_NotLoggedIn_ReturnsNull()
        {
            var id = SeedInvoice(Owner, ("作業費", 1, 1000m));

            Assert.Null(CreateService(userId: null).GetInvoiceDetail(id));
        }

        [Fact]
        public void GetInvoiceList_Member_ReturnsOnlyOwnInvoices()
        {
            SeedInvoice(Owner, ("a", 1, 1m));
            SeedInvoice(Other, ("b", 1, 1m));

            var model = CreateService(Owner).GetInvoiceList(new InvoiceViewModel());

            var row = Assert.Single(model.RowData.Rows);
            Assert.Equal(Owner, row.CreateApplicationUserId);
        }

        [Fact]
        public void GetInvoiceList_Admin_ReturnsAllInvoices()
        {
            SeedInvoice(Owner, ("a", 1, 1m));
            SeedInvoice(Other, ("b", 1, 1m));

            var model = CreateService("admin-user", isAdmin: true).GetInvoiceList(new InvoiceViewModel());

            Assert.Equal(2, model.RowData.Rows.Count);
        }

        [Fact]
        public void UpdateInvoice_OtherUser_DoesNotChange()
        {
            // IDOR 対策: 他人の請求書は更新されず、明細も入れ替わらない
            var id = SeedInvoice(Owner, ("作業費", 1, 1000m));

            CreateService(Other).UpdateInvoice(NewDetail("改ざん", id, ("改ざん明細", 9, 9m)));

            using var verify = _db.CreateContext();
            Assert.Equal("取引先", verify.InvoiceEntity.Single().ClientName);
            var item = Assert.Single(verify.InvoiceItemEntity);
            Assert.False(item.DelFlag);
            Assert.Equal("作業費", item.Description);
        }

        [Fact]
        public void DeleteInvoice_OtherUser_DoesNotDelete()
        {
            var id = SeedInvoice(Owner, ("作業費", 1, 1000m));

            CreateService(Other).DeleteInvoice(id);

            using var verify = _db.CreateContext();
            Assert.False(verify.InvoiceEntity.Single().DelFlag);
            Assert.False(verify.InvoiceItemEntity.Single().DelFlag);
        }

        // ─── 登録・更新・削除 ──────────────────────────────────────────────────

        [Fact]
        public void InsertInvoice_SkipsBlankItemRowsAndTrimsDescription()
        {
            var model = NewDetail("新規取引先", null, ("  作業費  ", 2, 1500m), ("", 1, 1m), ("   ", 1, 1m));

            CreateService(Owner).InsertInvoice(model, Owner);

            using var verify = _db.CreateContext();
            var invoice = verify.InvoiceEntity.Single();
            Assert.Equal("新規取引先", invoice.ClientName);
            // ポイント: 説明が空・空白だけの明細行は画面の入力欄の残りとみなして登録しない
            var item = Assert.Single(verify.InvoiceItemEntity);
            Assert.Equal("作業費", item.Description);
            Assert.Equal(invoice.Id, item.InvoiceId);
            Assert.Equal(1500m, item.UnitPrice);
        }

        [Fact]
        public void UpdateInvoice_Owner_ReplacesItemsAndLogicallyDeletesOldOnes()
        {
            var id = SeedInvoice(Owner, ("旧明細1", 1, 100m), ("旧明細2", 1, 200m));

            CreateService(Owner).UpdateInvoice(NewDetail("更新後", id, ("新明細", 3, 300m), (" ", 1, 1m)));

            using var verify = _db.CreateContext();
            Assert.Equal("更新後", verify.InvoiceEntity.Single().ClientName);
            var active = verify.InvoiceItemEntity.Where(x => !x.DelFlag).ToList();
            var newItem = Assert.Single(active);
            Assert.Equal("新明細", newItem.Description);
            Assert.Equal(3, newItem.Quantity);
            // 旧明細は物理削除ではなく論理削除で残る
            Assert.Equal(2, verify.InvoiceItemEntity.Count(x => x.DelFlag));
        }

        [Fact]
        public void UpdateInvoice_NotFound_DoesNothing()
        {
            CreateService(Owner).UpdateInvoice(NewDetail("x", 9999, ("a", 1, 1m)));

            using var verify = _db.CreateContext();
            Assert.Empty(verify.InvoiceEntity);
        }

        [Fact]
        public void DeleteInvoice_Owner_LogicallyDeletesInvoiceAndItems()
        {
            var id = SeedInvoice(Owner, ("a", 1, 1m), ("b", 1, 1m));

            CreateService(Owner).DeleteInvoice(id);

            using var verify = _db.CreateContext();
            Assert.True(verify.InvoiceEntity.Single().DelFlag);
            Assert.All(verify.InvoiceItemEntity, x => Assert.True(x.DelFlag));
            Assert.Null(CreateService(Owner).GetInvoiceDetail(id));
        }

        // ─── ヘルパー ──────────────────────────────────────────────────────────

        private PdfSampleService CreateService(string? userId, bool isAdmin = false)
        {
            var claims = new List<Claim>();
            if (userId != null) claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));
            if (isAdmin) claims.Add(new Claim(ClaimTypes.Role, "Admin"));
            var httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, userId == null ? null : "Test")),
            };
            // ポイント: static の EntityBase.HttpContextAccessor ではなく、サービスに注入する accessor だけを差し替える
            var accessor = Mock.Of<IHttpContextAccessor>(x => x.HttpContext == httpContext);

            var context = _db.CreateContext();
            _contexts.Add(context);
            return new PdfSampleService(context, new InvoiceRepository(context), new InvoiceItemRepository(context), accessor);
        }

        private long SeedInvoice(string owner, params (string description, int quantity, decimal unitPrice)[] items)
        {
            using var seed = _db.CreateContext();
            var invoice = new InvoiceEntity
            {
                InvoiceNumber = $"INV-{Guid.NewGuid():N}"[..20],
                ClientName = "取引先",
                IssueDate = new DateTime(2026, 5, 1),
                DueDate = new DateTime(2026, 5, 31),
                Status = InvoiceStatus.Draft,
                // 所有者判定のロジックそのものを検証するため、作成者 ID は明示して投入する
                CreateApplicationUserId = owner,
                UpdateApplicationUserId = owner,
                Items = items.Select(i => new InvoiceItemEntity
                {
                    Description = i.description,
                    Quantity = i.quantity,
                    UnitPrice = i.unitPrice,
                }).ToList(),
            };
            seed.InvoiceEntity.Add(invoice);
            seed.SaveChanges();
            return invoice.Id;
        }

        private void DeleteFirstItem(long invoiceId)
        {
            using var ctx = _db.CreateContext();
            var first = ctx.InvoiceItemEntity.Where(x => x.InvoiceId == invoiceId).OrderBy(x => x.Id).First();
            first.DelFlag = true;
            ctx.SaveChanges();
        }

        private static InvoiceDetailViewModel NewDetail(string clientName, long? id, params (string description, int quantity, decimal unitPrice)[] items)
            => new()
            {
                Id = id,
                InvoiceNumber = "INV-UPDATED",
                ClientName = clientName,
                IssueDate = new DateTime(2026, 6, 1),
                DueDate = new DateTime(2026, 6, 30),
                Status = InvoiceStatus.Issued,
                Items = items.Select(i => new InvoiceItemViewModel
                {
                    Description = i.description,
                    Quantity = i.quantity,
                    UnitPrice = i.unitPrice,
                }).ToList(),
            };
    }
}
