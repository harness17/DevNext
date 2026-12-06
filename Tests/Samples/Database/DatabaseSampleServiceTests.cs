using ClosedXML.Excel;
using DatabaseSample.Common;
using DatabaseSample.Data;
using DatabaseSample.Entity;
using DatabaseSample.Models;
using DatabaseSample.Service;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Moq;
using Tests.Infrastructure;
using Xunit;

namespace Tests.Samples.Database
{
    /// <summary>
    /// CRUD サンプル（新案件の土台）の親子データの登録・一括更新・論理削除と Excel 入出力を検証する。
    /// </summary>
    public class DatabaseSampleServiceTests : IDisposable
    {
        private readonly SqliteTestContext<DatabaseSampleDbContext> _db = new(o => new DatabaseSampleDbContext(o));
        private readonly DatabaseSampleDbContext _context;
        private readonly DatabaseSampleService _service;

        public DatabaseSampleServiceTests()
        {
            _context = _db.CreateContext();
            _service = new DatabaseSampleService(_context, Mock.Of<IHttpContextAccessor>());
        }

        public void Dispose()
        {
            _context.Dispose();
            _db.Dispose();
        }

        // ─── 登録・削除 ────────────────────────────────────────────────────────

        [Fact]
        public void InsSampleEntity_SavesValuesAndUserName()
        {
            _service.InsSampleEntity(new DatabaseSampleDetailViewModel
            {
                StringData = "文字列",
                IntData = 42,
                BoolData = true,
                EnumData = SampleEnum.select2,
                EnumData2 = SampleEnum2.select23,
            }, "member1@sample.jp");

            using var verify = _db.CreateContext();
            var saved = verify.SampleEntity.Single();
            Assert.Equal("文字列", saved.StringData);
            Assert.Equal(42, saved.IntData);
            Assert.True(saved.BoolData);
            Assert.Equal(SampleEnum.select2, saved.EnumData);
            Assert.Equal(SampleEnum2.select23, saved.EnumData2);
            Assert.Equal("member1@sample.jp", saved.ApplicationUserId);
            // ポイント: 履歴付きリポジトリなので、登録時に履歴が 1 行作られる
            Assert.Single(verify.SampleEntityHistory);
        }

        [Fact]
        public void DelSampleEntity_LogicallyDeletesParentAndChildren()
        {
            var parentId = SeedParent("親", ("子1", 1), ("子2", 2));

            _service.DelSampleEntity((int)parentId);

            using var verify = _db.CreateContext();
            Assert.True(verify.SampleEntity.Single().DelFlag);
            Assert.All(verify.SampleEntityChild, c => Assert.True(c.DelFlag));
            Assert.Null(_service.GetParentDetails(parentId));
        }

        [Fact]
        public void GetParentDetails_ReturnsActiveChildrenOnly()
        {
            var parentId = SeedParent("親", ("残る子", 1), ("消す子", 2));
            using (var ctx = _db.CreateContext())
            {
                ctx.SampleEntityChild.Single(c => c.StringData == "消す子").DelFlag = true;
                ctx.SaveChanges();
            }

            var details = _service.GetParentDetails(parentId);

            Assert.Equal("親", details!.Parent.StringData);
            Assert.Equal(new[] { "残る子" }, details.Children.Select(c => c.StringData));
        }

        // ─── 一括登録・一括更新 ────────────────────────────────────────────────

        [Fact]
        public void BulkInsert_SavesParentAndChildrenLinkedToNewParent()
        {
            _service.BulkInsert(new DatabaseSampleBulkEditViewModel
            {
                StringData = "新しい親",
                Children = { Child(null, "子A", 1), Child(null, "子B", 2) },
            }, "user");

            using var verify = _db.CreateContext();
            var parent = verify.SampleEntity.Single();
            Assert.Equal("user", parent.ApplicationUserId);
            // ポイント: 親の INSERT 後に確定した Id が子の外部キーに入っている
            Assert.All(verify.SampleEntityChild, c => Assert.Equal(parent.Id, c.SumpleEntityID));
            Assert.Equal(new[] { "子A", "子B" }, verify.SampleEntityChild.OrderBy(c => c.Id).Select(c => c.StringData));
        }

        [Fact]
        public void BulkUpdate_UpdatesKeptChildrenInsertsNewAndDeletesRemoved()
        {
            var parentId = SeedParent("旧親", ("更新する子", 1), ("消える子", 2));
            var keepId = ChildId("更新する子");

            var result = _service.BulkUpdate(new DatabaseSampleBulkEditViewModel
            {
                Id = parentId,
                StringData = "新親",
                Children = { Child(keepId, "更新後の子", 10), Child(null, "追加した子", 20) },
            });

            Assert.True(result);
            using var verify = _db.CreateContext();
            Assert.Equal("新親", verify.SampleEntity.Single().StringData);
            var active = verify.SampleEntityChild.Where(c => !c.DelFlag).OrderBy(c => c.Id).ToList();
            Assert.Equal(new[] { "更新後の子", "追加した子" }, active.Select(c => c.StringData));
            Assert.Equal(10, active[0].IntData);
            Assert.All(active, c => Assert.Equal(parentId, c.SumpleEntityID));
            // フォームから消えた子は物理削除ではなく論理削除される
            Assert.True(verify.SampleEntityChild.Single(c => c.StringData == "消える子").DelFlag);
        }

        [Fact]
        public void BulkUpdate_ChildIdOfAnotherParent_DoesNotModifyIt()
        {
            // 回帰防止: 送信された子 Id がこの親の子か確認しないと、改ざんした Id で別の親の子を書き換えられる
            var targetId = SeedParent("編集する親", ("自分の子", 1));
            SeedParent("別の親", ("別の親の子", 1));
            var otherChildId = ChildId("別の親の子");

            _service.BulkUpdate(new DatabaseSampleBulkEditViewModel
            {
                Id = targetId,
                StringData = "編集する親",
                Children = { Child(otherChildId, "改ざん", 999) },
            });

            using var verify = _db.CreateContext();
            var other = verify.SampleEntityChild.Single(c => c.Id == otherChildId);
            Assert.Equal("別の親の子", other.StringData);
            Assert.Equal(1, other.IntData);
            Assert.False(other.DelFlag);
        }

        [Fact]
        public void BulkUpdate_NonExistentChildId_IsIgnoredWithoutException()
        {
            // 回帰防止: 存在しない子 Id を送られても NullReferenceException で落ちない
            var parentId = SeedParent("親", ("子", 1));
            var childId = ChildId("子");

            _service.BulkUpdate(new DatabaseSampleBulkEditViewModel
            {
                Id = parentId,
                StringData = "親",
                Children = { Child(childId, "子（更新）", 2), Child(99999, "存在しない", 3) },
            });

            using var verify = _db.CreateContext();
            var active = verify.SampleEntityChild.Where(c => !c.DelFlag).ToList();
            Assert.Equal("子（更新）", Assert.Single(active).StringData);
        }

        [Fact]
        public void BulkUpdate_NonExistentParent_ReturnsFalseWithoutException()
        {
            // 回帰防止: 存在しない親 Id を送られても NullReferenceException で落ちず、子も登録しない
            var result = _service.BulkUpdate(new DatabaseSampleBulkEditViewModel
            {
                Id = 99999,
                StringData = "存在しない親",
                Children = { Child(null, "孤立する子", 1) },
            });

            Assert.False(result);
            using var verify = _db.CreateContext();
            Assert.Empty(verify.SampleEntity);
            Assert.Empty(verify.SampleEntityChild);
        }

        [Fact]
        public void BulkUpdate_DeletedParent_ReturnsFalseAndKeepsItDeleted()
        {
            // 回帰防止: SelectById は論理削除済みも返すため、確認しないと削除済みの親を書き換えて子を追加できてしまう
            var parentId = SeedParent("削除済みの親", ("子", 1));
            _service.DelSampleEntity((int)parentId);

            var result = _service.BulkUpdate(new DatabaseSampleBulkEditViewModel
            {
                Id = parentId,
                StringData = "改ざん",
                Children = { Child(null, "追加しようとした子", 1) },
            });

            Assert.False(result);
            using var verify = _db.CreateContext();
            var parent = verify.SampleEntity.Single();
            Assert.True(parent.DelFlag);
            Assert.Equal("削除済みの親", parent.StringData);
            Assert.DoesNotContain(verify.SampleEntityChild, c => c.StringData == "追加しようとした子");
        }

        [Fact]
        public void BulkUpdate_NullParentId_ReturnsFalse()
        {
            Assert.False(_service.BulkUpdate(new DatabaseSampleBulkEditViewModel { Id = null, StringData = "x" }));
        }

        // ─── Excel 入出力 ──────────────────────────────────────────────────────

        [Fact]
        public void ExportFile_WritesRowsInImportColumnLayout()
        {
            SeedParent("出力する行", intData: 7, boolData: true, enumData: SampleEnum.select3);

            using var stream = _service.ExportFile(new DatabaseSampleViewModel(), CreateEnv());
            using var workbook = new XLWorkbook(stream);
            var ws = workbook.Worksheets.First();

            // 列: ID / ユーザー / 文字列 / 数値 / 真偽値 / Enum1 / Enum2（取り込みは 3 列目から読む）
            Assert.Equal("出力する行", ws.Cell(2, 3).GetString());
            Assert.Equal(7, ws.Cell(2, 4).GetValue<int>());
            Assert.True(ws.Cell(2, 5).GetValue<bool>());
            Assert.Equal("select3", ws.Cell(2, 6).GetString());
        }

        [Fact]
        public void InsertFile_ImportsAllColumnsIncludingIntAndBool()
        {
            // 回帰防止: 数値・真偽値の列を読み取っても SampleEntity に代入しておらず、常に 0 / false になっていた
            var file = CreateImportFile(("取り込み1", "15", "TRUE", "select2", "select22"), ("取り込み2", "", "", "", ""));
            var model = new DatabaseSampleImportViewModel { ImportDataFile = file };

            _service.InsertFile(ref model);

            Assert.Empty(model.ImportErrList);
            using var verify = _db.CreateContext();
            var first = verify.SampleEntity.Single(x => x.StringData == "取り込み1");
            Assert.Equal(15, first.IntData);
            Assert.True(first.BoolData);
            Assert.Equal(SampleEnum.select2, first.EnumData);
            Assert.Equal(SampleEnum2.select22, first.EnumData2);
            // 空セルは既定値として取り込む
            var second = verify.SampleEntity.Single(x => x.StringData == "取り込み2");
            Assert.Equal(0, second.IntData);
            Assert.False(second.BoolData);
        }

        [Fact]
        public void ExportThenImport_RoundTripKeepsValues()
        {
            SeedParent("往復する行", intData: 123, boolData: true, enumData: SampleEnum.select2);
            using var exported = _service.ExportFile(new DatabaseSampleViewModel(), CreateEnv());
            var file = new FormFile(exported, 0, exported.Length, "file", "export.xlsx");
            var model = new DatabaseSampleImportViewModel { ImportDataFile = file };

            _service.InsertFile(ref model);

            using var verify = _db.CreateContext();
            var imported = verify.SampleEntity.OrderByDescending(x => x.Id).First();
            Assert.Equal("往復する行", imported.StringData);
            Assert.Equal(123, imported.IntData);
            Assert.True(imported.BoolData);
            Assert.Equal(SampleEnum.select2, imported.EnumData);
        }

        [Fact]
        public void InsertFile_HeaderOnly_InsertsNothing()
        {
            var file = CreateImportFile();
            var model = new DatabaseSampleImportViewModel { ImportDataFile = file };

            _service.InsertFile(ref model);

            using var verify = _db.CreateContext();
            Assert.Empty(verify.SampleEntity);
        }

        // ─── ヘルパー ──────────────────────────────────────────────────────────

        private static DatabaseSampleBulkChildViewModel Child(long? id, string text, int intData)
            => new() { Id = id, StringData = text, IntData = intData };

        private long SeedParent(string text, params (string text, int intData)[] children)
            => SeedParent(text, 0, false, SampleEnum.select1, children);

        private long SeedParent(string text, int intData, bool boolData, SampleEnum enumData, params (string text, int intData)[] children)
        {
            using var seed = _db.CreateContext();
            var parent = new SampleEntity { StringData = text, IntData = intData, BoolData = boolData, EnumData = enumData };
            parent.SetForCreate();
            seed.SampleEntity.Add(parent);
            seed.SaveChanges();
            foreach (var (childText, childInt) in children)
            {
                var child = new SampleEntityChild { SumpleEntityID = parent.Id, StringData = childText, IntData = childInt };
                child.SetForCreate();
                seed.SampleEntityChild.Add(child);
            }
            seed.SaveChanges();
            return parent.Id;
        }

        private long ChildId(string text)
        {
            using var ctx = _db.CreateContext();
            return ctx.SampleEntityChild.Single(c => c.StringData == text).Id;
        }

        private static IWebHostEnvironment CreateEnv()
            // テンプレートが無い場合は新規ブックに出力する経路を使う
            => Mock.Of<IWebHostEnvironment>(x => x.WebRootPath == Path.Combine(Path.GetTempPath(), "devnext-no-template-" + Guid.NewGuid().ToString("N")));

        private static IFormFile CreateImportFile(params (string text, string intData, string boolData, string enum1, string enum2)[] rows)
        {
            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("Sheet1");
            var header = new[] { "ID", "ユーザー", "文字列", "数値", "真偽値", "Enum1", "Enum2" };
            for (var c = 0; c < header.Length; c++) ws.Cell(1, c + 1).Value = header[c];
            for (var r = 0; r < rows.Length; r++)
            {
                var (text, intData, boolData, enum1, enum2) = rows[r];
                var values = new[] { "", "", text, intData, boolData, enum1, enum2 };
                for (var c = 0; c < values.Length; c++)
                    if (values[c] != "") ws.Cell(r + 2, c + 1).Value = values[c];
            }
            var stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;
            return new FormFile(stream, 0, stream.Length, "file", "import.xlsx");
        }
    }
}
