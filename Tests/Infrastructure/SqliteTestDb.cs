using Dev.CommonLibrary.Entity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Site.Common;

namespace Tests.Infrastructure
{
    /// <summary>
    /// テストごとに独立した SQLite インメモリ DB を提供する。
    /// </summary>
    /// <remarks>
    /// EF Core InMemory プロバイダではなく SQLite を使うのは、NotificationRepository が使う
    /// ExecuteUpdateAsync を InMemory プロバイダがサポートしないため。
    /// SQL Server に依存しないので CI（SQL Server なし）でもそのまま動く。
    /// </remarks>
    public sealed class SqliteTestDb : IDisposable
    {
        // ポイント: インメモリ DB は接続を閉じた時点で消えるため、テスト中は接続を開いたまま保持する
        private readonly SqliteConnection _connection;

        public SqliteTestDb()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();
            using var context = CreateContext();
            context.Database.EnsureCreated();
        }

        /// <summary>
        /// 同じ DB を参照する新しい DBContext を返す。
        /// 検証時は別インスタンスを使うと、変更追跡のキャッシュではなく DB の実際の値を確認できる。
        /// </summary>
        public DBContext CreateContext()
            => new(new DbContextOptionsBuilder<DBContext>().UseSqlite(_connection).Options);

        public void Dispose() => _connection.Dispose();
    }

    /// <summary>
    /// サービスのテストで使う UserManager モックの生成ヘルパー。
    /// </summary>
    public static class TestUserManager
    {
        // ポイント: UserManager は多数の依存を取るため、必須の Store のみ実体を渡し残りは null とする
        public static Mock<UserManager<ApplicationUser>> Create()
            => new(Mock.Of<IUserStore<ApplicationUser>>(), null!, null!, null!, null!, null!, null!, null!, null!);

        /// <summary>FindByIdAsync で指定ユーザーを返すよう設定する。</summary>
        public static Mock<UserManager<ApplicationUser>> WithUsers(
            this Mock<UserManager<ApplicationUser>> mock, params ApplicationUser[] users)
        {
            foreach (var user in users)
                mock.Setup(x => x.FindByIdAsync(user.Id)).ReturnsAsync(user);
            return mock;
        }
    }
}
