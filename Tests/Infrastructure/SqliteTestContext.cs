using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Tests.Infrastructure
{
    /// <summary>
    /// 任意の DbContext 向けに、テストごとに独立した SQLite インメモリ DB を提供する。
    /// </summary>
    /// <remarks>
    /// 各 Sample は専用の DbContext（本番は SQL Server）を持つため、型ごとに SqliteTestDb を作らず汎用化した。
    /// SQLite を使う理由は <see cref="SqliteTestDb"/> と同じ（実クエリの検証・CI に SQL Server がない）。
    /// </remarks>
    public sealed class SqliteTestContext<TContext> : IDisposable where TContext : DbContext
    {
        // ポイント: インメモリ DB は接続を閉じた時点で消えるため、テスト中は接続を開いたまま保持する
        private readonly SqliteConnection _connection;
        private readonly Func<DbContextOptions<TContext>, TContext> _factory;

        /// <param name="factory">オプションから DbContext を生成する関数（例: <c>o =&gt; new XxxDbContext(o)</c>）</param>
        public SqliteTestContext(Func<DbContextOptions<TContext>, TContext> factory)
        {
            _factory = factory;
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();
            using var context = CreateContext();
            context.Database.EnsureCreated();
        }

        /// <summary>
        /// 同じ DB を参照する新しい DbContext を返す。
        /// 検証時は別インスタンスを使うと、変更追跡のキャッシュではなく DB の実際の値を確認できる。
        /// </summary>
        public TContext CreateContext()
            => _factory(new DbContextOptionsBuilder<TContext>().UseSqlite(_connection).Options);

        public void Dispose() => _connection.Dispose();
    }
}
