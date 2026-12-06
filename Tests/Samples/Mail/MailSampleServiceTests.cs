using System.Net;
using System.Net.Sockets;
using MailSample.Data;
using MailSample.Entity;
using MailSample.Models;
using MailSample.Service;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Moq;
using Tests.Infrastructure;
using Xunit;

namespace Tests.Samples.Mail
{
    /// <summary>
    /// メール送信失敗時のログ保存と、送信ログ一覧の検索を検証する。
    /// </summary>
    /// <remarks>
    /// CI には SMTP サーバーが無いため送信成功の経路は扱わない（smtp4dev を使った手動確認の範囲）。
    /// </remarks>
    public class MailSampleServiceTests : IDisposable
    {
        private readonly SqliteTestContext<MailSampleDbContext> _db = new(o => new MailSampleDbContext(o));
        private readonly MailSampleDbContext _context;

        public MailSampleServiceTests()
        {
            _context = _db.CreateContext();
        }

        public void Dispose()
        {
            _context.Dispose();
            _db.Dispose();
        }

        // ─── 送信失敗 ──────────────────────────────────────────────────────────

        [Fact]
        public void SendContactMail_SmtpUnreachable_ReturnsFalseAndSavesFailureLog()
        {
            var service = new MailSampleService(CreateUnreachableSmtpConfig(), CreateEnv(), _context);

            var result = service.SendContactMail(new MailSampleViewModel
            {
                Name = "山田",
                Email = "yamada@example.com",
                Subject = "見積依頼",
                Body = "本文です",
            });

            Assert.False(result);
            using var verify = _db.CreateContext();
            var log = verify.MailLog.Single();
            // ポイント: 送信に失敗しても例外を画面に出さず、失敗としてログに残す
            Assert.False(log.IsSuccess);
            Assert.False(string.IsNullOrEmpty(log.ErrorMessage));
            Assert.Equal("山田", log.SenderName);
            Assert.Equal("yamada@example.com", log.SenderEmail);
            Assert.Equal("見積依頼", log.Subject);
            Assert.Equal("本文です", log.Body);
        }

        // ─── 送信ログ一覧 ──────────────────────────────────────────────────────

        [Fact]
        public void GetMailLogList_FiltersBySenderAndResult()
        {
            SeedLog("山田", "yamada@example.com", isSuccess: true, new DateTime(2026, 5, 1, 10, 0, 0));
            SeedLog("山田", "yamada@example.com", isSuccess: false, new DateTime(2026, 5, 2, 10, 0, 0));
            SeedLog("佐藤", "sato@example.com", isSuccess: false, new DateTime(2026, 5, 3, 10, 0, 0));

            var model = new MailLogViewModel();
            model.Cond.SenderName = "山田";
            model.Cond.IsSuccess = false;
            model = new MailLogService(_context).GetMailLogList(model);

            var row = Assert.Single(model.RowData.Rows);
            Assert.Equal(new DateTime(2026, 5, 2, 10, 0, 0), row.CreateDate);
        }

        [Fact]
        public void GetMailLogList_SentToIncludesWholeEndDate()
        {
            SeedLog("a", "a@example.com", true, new DateTime(2026, 5, 1, 0, 0, 0));
            SeedLog("b", "b@example.com", true, new DateTime(2026, 5, 2, 23, 59, 59));
            SeedLog("c", "c@example.com", true, new DateTime(2026, 5, 3, 0, 0, 0));

            var model = new MailLogViewModel();
            model.Cond.SentFrom = new DateTime(2026, 5, 1);
            model.Cond.SentTo = new DateTime(2026, 5, 2);
            model = new MailLogService(_context).GetMailLogList(model);

            // ポイント: 終了日は当日 23:59:59 まで含み、翌日 0 時は含まない（境界値）
            Assert.Equal(new[] { "a", "b" }, model.RowData.Rows.Select(r => r.SenderName).OrderBy(x => x));
        }

        // ─── ヘルパー ──────────────────────────────────────────────────────────

        private static IConfiguration CreateUnreachableSmtpConfig()
        {
            // 空きポートを一度確保して閉じ、誰も待ち受けていないポートへ接続させて即座に失敗させる
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();

            return new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Smtp:Host"] = "127.0.0.1",
                ["Smtp:Port"] = port.ToString(),
                ["Smtp:Timeout"] = "3000",
                ["Mail:From"] = "noreply@example.com",
            }).Build();
        }

        private static IWebHostEnvironment CreateEnv()
            // テンプレートが無い場合の既定文面を使う経路にする
            => Mock.Of<IWebHostEnvironment>(x => x.WebRootPath == Path.Combine(Path.GetTempPath(), "devnext-no-template-" + Guid.NewGuid().ToString("N")));

        private void SeedLog(string name, string email, bool isSuccess, DateTime createDate)
        {
            using var seed = _db.CreateContext();
            var log = new MailLogEntity { SenderName = name, SenderEmail = email, Subject = "件名", Body = "本文", IsSuccess = isSuccess };
            log.SetForCreate();
            log.CreateDate = createDate;
            seed.MailLog.Add(log);
            seed.SaveChanges();
        }
    }
}
