using Tests.Infrastructure;
using WizardSample.Common;
using WizardSample.Data;
using WizardSample.Models;
using WizardSample.Service;
using Xunit;

namespace Tests.Samples.Wizard
{
    /// <summary>
    /// マルチステップ登録フォームの保存と一覧検索を検証する。
    /// </summary>
    public class WizardSampleServiceTests : IDisposable
    {
        private readonly SqliteTestContext<WizardSampleDbContext> _db = new(o => new WizardSampleDbContext(o));
        private readonly WizardSampleDbContext _context;
        private readonly WizardSampleService _service;

        public WizardSampleServiceTests()
        {
            _context = _db.CreateContext();
            _service = new WizardSampleService(_context);
        }

        public void Dispose()
        {
            _context.Dispose();
            _db.Dispose();
        }

        [Fact]
        public void SaveWizardData_SavesInputsFromAllSteps()
        {
            _service.SaveWizardData(NewSession("山田", WizardCategory.Request, new DateTime(2026, 7, 1)));

            using var verify = _db.CreateContext();
            var saved = verify.WizardEntities.Single();
            // ポイント: ステップ 1（連絡先）とステップ 2（内容）の入力がすべて 1 レコードに保存される
            Assert.Equal("山田", saved.Name);
            Assert.Equal("yamada@example.com", saved.Email);
            Assert.Equal("090-0000-0000", saved.Phone);
            Assert.Equal("件名", saved.Subject);
            Assert.Equal("本文", saved.Content);
            Assert.Equal(WizardCategory.Request, saved.Category);
            Assert.Equal(new DateTime(2026, 7, 1), saved.DesiredDate);
            Assert.False(saved.DelFlag);
        }

        [Fact]
        public void SaveWizardData_OptionalFieldsEmpty_SavesNulls()
        {
            var session = NewSession("佐藤", WizardCategory.Inquiry, desiredDate: null);
            session.Phone = null;

            _service.SaveWizardData(session);

            using var verify = _db.CreateContext();
            var saved = verify.WizardEntities.Single();
            Assert.Null(saved.Phone);
            Assert.Null(saved.DesiredDate);
        }

        [Fact]
        public void GetWizardEntityList_FiltersByNameAndCategory()
        {
            _service.SaveWizardData(NewSession("山田太郎", WizardCategory.Request, null));
            _service.SaveWizardData(NewSession("山田花子", WizardCategory.Inquiry, null));
            _service.SaveWizardData(NewSession("佐藤", WizardCategory.Request, null));

            var model = new WizardSampleListViewModel();
            model.Cond.Name = "山田";
            model.Cond.Category = WizardCategory.Request;
            model = _service.GetWizardEntityList(model);

            var row = Assert.Single(model.RowData.rows);
            Assert.Equal("山田太郎", row.Name);
        }

        private static WizardSessionModel NewSession(string name, WizardCategory category, DateTime? desiredDate) => new()
        {
            Name = name,
            Email = "yamada@example.com",
            Phone = "090-0000-0000",
            Subject = "件名",
            Content = "本文",
            Category = category,
            DesiredDate = desiredDate,
        };
    }
}
