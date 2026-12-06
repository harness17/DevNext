using System.Text;
using FileSample.Data;
using FileSample.Repository;
using FileSample.Service;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Moq;
using Tests.Infrastructure;
using Xunit;

namespace Tests.Samples.File
{
    /// <summary>
    /// ファイルアップロードの入力検証・保存・ダウンロード・削除を検証する。
    /// 保存先はテストごとの一時フォルダにし、終了時に消す。
    /// </summary>
    public class FileManagementServiceTests : IDisposable
    {
        private readonly SqliteTestContext<FileSampleDbContext> _db = new(o => new FileSampleDbContext(o));
        private readonly FileSampleDbContext _context;
        private readonly FileManagementService _service;
        private readonly string _webRoot = Path.Combine(Path.GetTempPath(), "devnext-filesample-" + Guid.NewGuid().ToString("N"));
        private readonly IWebHostEnvironment _env;

        public FileManagementServiceTests()
        {
            _context = _db.CreateContext();
            _service = new FileManagementService(new FileEntityRepository(_context));
            _env = Mock.Of<IWebHostEnvironment>(x => x.WebRootPath == _webRoot);
        }

        public void Dispose()
        {
            _context.Dispose();
            _db.Dispose();
            if (Directory.Exists(_webRoot)) Directory.Delete(_webRoot, recursive: true);
        }

        private string UploadFolder => Path.Combine(_webRoot, "Uploads", "Files");

        // ─── アップロードの入力検証 ────────────────────────────────────────────

        [Fact]
        public void UploadFile_EmptyFile_ReturnsErrorWithoutSaving()
        {
            var error = _service.UploadFile(CreateFile("empty.txt", 0), null, _env);

            Assert.Equal("ファイルが空です。", error);
            AssertNothingSaved();
        }

        [Fact]
        public void UploadFile_OverMaxSize_ReturnsError()
        {
            // 上限 10MB ちょうどは許可、1 バイト超過で拒否
            var limit = 10L * 1024 * 1024;

            Assert.Null(_service.UploadFile(CreateFile("max.txt", limit), null, _env));
            Assert.Equal("ファイルサイズが上限（10MB）を超えています。", _service.UploadFile(CreateFile("over.txt", limit + 1), null, _env));
        }

        [Theory]
        [InlineData("malware.exe")]
        [InlineData("report.pdf.exe")] // 二重拡張子は最後の拡張子で判定する
        [InlineData("noextension")]
        public void UploadFile_DisallowedExtension_ReturnsError(string fileName)
        {
            var error = _service.UploadFile(CreateFile(fileName, 10), null, _env);

            Assert.StartsWith("許可されていない拡張子です。", error);
            AssertNothingSaved();
        }

        [Fact]
        public void UploadFile_PathTraversalName_ReturnsError()
        {
            // パストラバーサル対策: 拡張子が許可されていても「..」を含む名前は拒否する
            var error = _service.UploadFile(CreateFile("../../evil.txt", 10), null, _env);

            Assert.Equal("ファイル名に不正な文字が含まれています。", error);
            AssertNothingSaved();
        }

        // ─── 保存・ダウンロード・削除 ──────────────────────────────────────────

        [Fact]
        public void UploadFile_ValidFile_SavesWithGuidNameAndMetadata()
        {
            var error = _service.UploadFile(CreateFile("見積書.PDF", 5, "application/pdf"), "説明文", _env);

            Assert.Null(error);
            using var verify = _db.CreateContext();
            var saved = verify.FileEntity.Single();
            Assert.Equal("見積書.PDF", saved.OriginalFileName);
            Assert.Equal(5, saved.FileSize);
            Assert.Equal("application/pdf", saved.ContentType);
            Assert.Equal("説明文", saved.Description);
            // ポイント: 保存名は利用者の入力に依存しない GUID ＋拡張子にして、上書き・不正なパスを防ぐ
            Assert.Matches("^[0-9a-f]{32}\\.PDF$", saved.SavedFileName);
            Assert.True(System.IO.File.Exists(Path.Combine(UploadFolder, saved.SavedFileName)));
        }

        [Fact]
        public void GetForDownload_ExistingFile_ReturnsEntityAndPhysicalPath()
        {
            _service.UploadFile(CreateFile("a.txt", 3), null, _env);
            var id = SingleId();

            var result = _service.GetForDownload(id, _env);

            Assert.NotNull(result);
            Assert.Equal("a.txt", result!.Value.entity.OriginalFileName);
            Assert.Equal("abc", System.IO.File.ReadAllText(result.Value.filePath));
        }

        [Fact]
        public void GetForDownload_PhysicalFileMissing_ReturnsNull()
        {
            // DB にメタ情報があっても実ファイルが無ければダウンロード対象にしない（404 扱い）
            _service.UploadFile(CreateFile("a.txt", 3), null, _env);
            foreach (var f in Directory.GetFiles(UploadFolder)) System.IO.File.Delete(f);

            Assert.Null(_service.GetForDownload(SingleId(), _env));
        }

        [Fact]
        public void DeleteFile_DeletesPhysicalFileAndLogicallyDeletesRecord()
        {
            _service.UploadFile(CreateFile("a.txt", 3), null, _env);
            var id = SingleId();

            Assert.True(_service.DeleteFile(id, _env));

            Assert.Empty(Directory.GetFiles(UploadFolder));
            using var verify = _db.CreateContext();
            Assert.True(verify.FileEntity.Single().DelFlag);
            Assert.Null(_service.GetById(id));
            Assert.Null(_service.GetForDownload(id, _env));
        }

        [Fact]
        public void DeleteFile_AlreadyDeletedOrNotFound_ReturnsFalse()
        {
            _service.UploadFile(CreateFile("a.txt", 3), null, _env);
            var id = SingleId();
            _service.DeleteFile(id, _env);

            Assert.False(_service.DeleteFile(id, _env));
            Assert.False(_service.DeleteFile(9999, _env));
        }

        // ─── ヘルパー ──────────────────────────────────────────────────────────

        private static IFormFile CreateFile(string fileName, long length, string contentType = "text/plain")
        {
            // 小さいファイルは中身を検証できるよう "abc..." を入れ、大きいファイルはサイズ判定だけに使う
            var content = length <= 26
                ? Encoding.ASCII.GetBytes("abcdefghijklmnopqrstuvwxyz"[..(int)length])
                : new byte[length];
            return new FormFile(new MemoryStream(content), 0, length, "file", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = contentType,
            };
        }

        private long SingleId()
        {
            using var verify = _db.CreateContext();
            return verify.FileEntity.Single().Id;
        }

        private void AssertNothingSaved()
        {
            using var verify = _db.CreateContext();
            Assert.Empty(verify.FileEntity);
            Assert.False(Directory.Exists(UploadFolder) && Directory.GetFiles(UploadFolder).Length > 0);
        }
    }
}
