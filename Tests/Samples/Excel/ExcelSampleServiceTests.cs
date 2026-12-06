using System.Text;
using ClosedXML.Excel;
using ExcelSample.Data;
using ExcelSample.Entity;
using ExcelSample.Repository;
using ExcelSample.Service;
using Tests.Infrastructure;
using Xunit;

namespace Tests.Samples.Excel
{
    /// <summary>
    /// Excel / CSV の取り込み（行ごとのバリデーション）と出力を検証する。
    /// </summary>
    public class ExcelSampleServiceTests : IDisposable
    {
        private readonly SqliteTestContext<ExcelSampleDbContext> _db = new(o => new ExcelSampleDbContext(o));
        private readonly ExcelSampleDbContext _context;
        private readonly ExcelSampleService _service;

        public ExcelSampleServiceTests()
        {
            _context = _db.CreateContext();
            _service = new ExcelSampleService(_context, new ExcelItemRepository(_context));
        }

        public void Dispose()
        {
            _context.Dispose();
            _db.Dispose();
        }

        // ─── Excel 取り込み ────────────────────────────────────────────────────

        [Fact]
        public void ImportExcel_ValidRows_InsertsAll()
        {
            using var file = CreateXlsx(
                new object?[] { "ノートPC", "PC", 120000, 5 },
                new object?[] { "マウス", "周辺機器", 2000, 0 });

            var (count, errors) = _service.ImportExcel(file, "user");

            Assert.Equal(2, count);
            Assert.Empty(errors);
            using var verify = _db.CreateContext();
            var mouse = verify.ExcelItemEntity.Single(x => x.Name == "マウス");
            Assert.Equal("周辺機器", mouse.Category);
            Assert.Equal(2000, mouse.Price);
            Assert.Equal(0, mouse.Quantity); // 在庫 0 は有効値（境界値）
        }

        [Fact]
        public void ImportExcel_InvalidRows_ReportsRowNumberAndInsertsOnlyValidRows()
        {
            using var file = CreateXlsx(
                new object?[] { "", "PC", 100, 1 },                      // 2行目: 商品名なし
                new object?[] { "正常な行", "PC", 100, 1 },                // 3行目
                new object?[] { "カテゴリなし", "", 100, 1 },              // 4行目
                new object?[] { "単価が負数", "PC", -1, 1 },               // 5行目
                new object?[] { "単価が文字", "PC", "abc", 1 },            // 6行目
                new object?[] { "在庫が負数", "PC", 100, -5 },             // 7行目
                new object?[] { "単価が小数", "PC", "1.5", 1 });           // 8行目

            var (count, errors) = _service.ImportExcel(file, "user");

            Assert.Equal(1, count);
            Assert.Equal(new[]
            {
                "2行目: 商品名は必須です。",
                "4行目: カテゴリは必須です。",
                "5行目: 単価に無効な値が入力されています（「-1」）。",
                "6行目: 単価に無効な値が入力されています（「abc」）。",
                "7行目: 在庫数に無効な値が入力されています（「-5」）。",
                "8行目: 単価に無効な値が入力されています（「1.5」）。",
            }, errors);
            using var verify = _db.CreateContext();
            Assert.Equal("正常な行", verify.ExcelItemEntity.Single().Name);
        }

        [Fact]
        public void ImportExcel_NameLength_100IsValidAnd101IsError()
        {
            using var file = CreateXlsx(
                new object?[] { new string('あ', 100), "PC", 1, 1 },
                new object?[] { new string('い', 101), "PC", 1, 1 });

            var (count, errors) = _service.ImportExcel(file, "user");

            Assert.Equal(1, count);
            Assert.Equal(new[] { "3行目: 商品名は100文字以内で入力してください。" }, errors);
        }

        [Fact]
        public void ImportExcel_EmptyRowInMiddle_IsSkippedWithoutError()
        {
            using var file = CreateXlsx(
                new object?[] { "1件目", "PC", 1, 1 },
                new object?[] { null, null, null, null },
                new object?[] { "3件目", "PC", 1, 1 });

            var (count, errors) = _service.ImportExcel(file, "user");

            Assert.Equal(2, count);
            Assert.Empty(errors);
        }

        [Fact]
        public void ImportExcel_HeaderOnly_InsertsNothing()
        {
            using var file = CreateXlsx();

            var (count, errors) = _service.ImportExcel(file, "user");

            Assert.Equal(0, count);
            Assert.Empty(errors);
        }

        // ─── CSV 取り込み ──────────────────────────────────────────────────────

        [Fact]
        public void ImportCsv_QuotedFields_ParsesCommaAndEscapedQuote()
        {
            using var file = CreateCsv(
                "商品名,カテゴリ,単価（円）,在庫数",
                "\"ケーブル, 2m\",\"周辺\"\"機器\"\"\",500,10");

            var (count, errors) = _service.ImportCsv(file, "user");

            Assert.Equal(1, count);
            Assert.Empty(errors);
            using var verify = _db.CreateContext();
            var saved = verify.ExcelItemEntity.Single();
            // ポイント: 引用符で囲まれたカンマは区切りではなく値の一部、"" は " 1 文字として扱う
            Assert.Equal("ケーブル, 2m", saved.Name);
            Assert.Equal("周辺\"機器\"", saved.Category);
        }

        [Fact]
        public void ImportCsv_WithBom_ReadsFirstColumnCorrectly()
        {
            // Excel で保存した BOM 付き UTF-8 でも、ヘッダーとデータの先頭列が文字化けしない
            using var file = CreateCsv(withBom: true,
                "商品名,カテゴリ,単価（円）,在庫数",
                "キーボード,周辺機器,3000,2");

            var (count, _) = _service.ImportCsv(file, "user");

            Assert.Equal(1, count);
            using var verify = _db.CreateContext();
            Assert.Equal("キーボード", verify.ExcelItemEntity.Single().Name);
        }

        [Fact]
        public void ImportCsv_InvalidRows_ReportsErrorsByRowAndSkipsEmptyLines()
        {
            using var file = CreateCsv(
                "商品名,カテゴリ,単価（円）,在庫数",
                "列不足",
                "",
                "正常,PC,100,1",
                "在庫が文字,PC,100,abc");

            var (count, errors) = _service.ImportCsv(file, "user");

            Assert.Equal(1, count);
            // 空行（3行目）はスキップされるが、行番号の数え方には含まれる
            Assert.Equal(2, errors.Count);
            Assert.StartsWith("2行目: 列数が不足しています", errors[0]);
            Assert.Equal("5行目: 在庫数に無効な値が入力されています（「abc」）。", errors[1]);
        }

        // 回帰防止: 分割処理が行末に空フィールドを無条件に足していたため、3 列の行が 4 列と数えられ
        //           列数チェックをすり抜けて「在庫数が無効」という別のエラーになっていた
        [Theory]
        [InlineData("列不足,PC,100", 3)]
        [InlineData("列不足,PC", 2)]
        [InlineData("列不足", 1)]
        [InlineData("\"列不足\",\"PC\",\"100\"", 3)] // 最後のフィールドが引用符付きでも同じ
        public void ImportCsv_FewerColumns_ReportsActualColumnCount(string line, int actualColumns)
        {
            using var file = CreateCsv("商品名,カテゴリ,単価（円）,在庫数", line);

            var (count, errors) = _service.ImportCsv(file, "user");

            Assert.Equal(0, count);
            Assert.Equal(new[] { $"2行目: 列数が不足しています（必要: 4列, 実際: {actualColumns}列）。" }, errors);
        }

        [Fact]
        public void ImportCsv_TrailingComma_TreatsLastFieldAsEmpty()
        {
            // 行末のカンマは「最後の列が空」を意味する。4 列目（在庫数）が空なので在庫数のエラーになる
            using var file = CreateCsv(
                "商品名,カテゴリ,単価（円）,在庫数",
                "末尾カンマ,PC,100,");

            var (count, errors) = _service.ImportCsv(file, "user");

            Assert.Equal(0, count);
            Assert.Equal(new[] { "2行目: 在庫数に無効な値が入力されています（「」）。" }, errors);
        }

        [Fact]
        public void ImportCsv_EmptyFile_ReturnsZeroWithoutError()
        {
            using var file = new MemoryStream();

            var (count, errors) = _service.ImportCsv(file, "user");

            Assert.Equal(0, count);
            Assert.Empty(errors);
        }

        // ─── 出力・削除 ────────────────────────────────────────────────────────

        [Fact]
        public void ExportCsv_WritesBomAndEscapesSpecialCharacters()
        {
            Seed("ケーブル, 2m", "周辺\"機器\"", 500, 10);

            using var stream = _service.ExportCsv();
            var bytes = stream.ToArray();

            // ポイント: Excel で開いたときに文字化けしないよう UTF-8 の BOM（EF BB BF）を先頭に付ける
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3));
            // 出力は StreamWriter.WriteLine のため改行が OS 依存（Windows は CRLF、CI の Linux は LF）。どちらでも分割できるようにする
            var lines = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3)
                .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal("ID,商品名,カテゴリ,単価（円）,在庫数,登録日時", lines[0]);
            Assert.StartsWith("1,\"ケーブル, 2m\",\"周辺\"\"機器\"\"\",500,10,", lines[1]);
        }

        [Fact]
        public void ExportExcel_WritesHeaderAndActiveRowsOnly()
        {
            Seed("有効な商品", "PC", 100, 1);
            Seed("削除済み", "PC", 100, 1, delFlag: true);

            using var stream = _service.ExportExcel();
            using var workbook = new XLWorkbook(stream);
            var ws = workbook.Worksheets.First();

            Assert.Equal("商品名", ws.Cell(1, 2).GetString());
            Assert.Equal("有効な商品", ws.Cell(2, 2).GetString());
            Assert.True(ws.Cell(3, 2).IsEmpty());
        }

        [Fact]
        public void DeleteItem_LogicallyDeletesAndRemovesFromList()
        {
            var id = Seed("削除対象", "PC", 100, 1);

            _service.DeleteItem(id, "user");

            using var verify = _db.CreateContext();
            Assert.True(verify.ExcelItemEntity.Single().DelFlag);
            Assert.Empty(_service.GetItemList(new ExcelSample.Models.ExcelSampleViewModel()).Rows);
        }

        [Fact]
        public void DeleteItem_NotFound_DoesNotThrow()
        {
            _service.DeleteItem(9999, "user");
        }

        // ─── ヘルパー ──────────────────────────────────────────────────────────

        private static MemoryStream CreateXlsx(params object?[][] rows)
        {
            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("Sheet1");
            var header = new[] { "商品名", "カテゴリ", "単価（円）", "在庫数" };
            for (var c = 0; c < header.Length; c++) ws.Cell(1, c + 1).Value = header[c];
            for (var r = 0; r < rows.Length; r++)
                for (var c = 0; c < rows[r].Length; c++)
                    if (rows[r][c] is { } v) ws.Cell(r + 2, c + 1).Value = XLCellValue.FromObject(v);
            var stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;
            return stream;
        }

        private static MemoryStream CreateCsv(params string[] lines) => CreateCsv(false, lines);

        private static MemoryStream CreateCsv(bool withBom, params string[] lines)
            => new(new UTF8Encoding(withBom).GetPreamble().Concat(Encoding.UTF8.GetBytes(string.Join("\r\n", lines))).ToArray());

        private long Seed(string name, string category, int price, int quantity, bool delFlag = false)
        {
            using var seed = _db.CreateContext();
            var entity = new ExcelItemEntity { Name = name, Category = category, Price = price, Quantity = quantity, DelFlag = delFlag };
            entity.SetForCreate();
            seed.ExcelItemEntity.Add(entity);
            seed.SaveChanges();
            return entity.Id;
        }
    }
}
