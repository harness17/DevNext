using Dev.CommonLibrary.Batch;
using Dev.CommonLibrary.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Site.Common;

// バッチの書き方の見本。
// 1. 設定とログを準備する
// 2. IBatch を実装したクラスに処理を書く
// 3. BatchService.Run に渡す（同じ名前のバッチが動いている間は二重に起動しない）

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
Logger.GetLogger().SetLogger(loggerFactory.CreateLogger("BatchSample"));

var options = new DbContextOptionsBuilder<DBContext>()
    .UseSqlServer(config.GetConnectionString("SiteConnection"))
    .Options;
using var db = new DBContext(options);

var batchName = config["AppSettings:AppName"] ?? "BatchSample";
new BatchService().Run(new CountApprovalRequestsBatch(db, batchName), batchName);

/// <summary>見本の処理：承認申請テーブルの件数をログに出す。実際のバッチではここを書き換える。</summary>
internal sealed class CountApprovalRequestsBatch(DBContext db, string batchName) : IBatch
{
    private readonly Logger _logger = Logger.GetLogger();

    public void Exec()
    {
        _logger.Info(new LogModel($"{batchName} 開始"));
        var count = db.ApprovalRequest.Count();
        _logger.Info(new LogModel($"{batchName} 終了（承認申請 {count} 件）"));
    }

    public void ExceptionHandler(Exception ex)
    {
        // ex.ToString() には内部例外も含まれる
        _logger.Error(new LogModel($"{batchName} で例外が発生しました。"), ex);
    }
}
