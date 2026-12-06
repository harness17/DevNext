using ApiSample.Data;
using ApiSample.Models;
using ApiSample.Repository;
using ApiSample.Service;
using Tests.Infrastructure;
using Xunit;

namespace Tests.Samples.Api
{
    /// <summary>
    /// REST API サンプルの商品 CRUD（存在しない ID の扱いを含む）を検証する。
    /// </summary>
    public class ApiItemServiceTests : IDisposable
    {
        private readonly SqliteTestContext<ApiSampleDbContext> _db = new(o => new ApiSampleDbContext(o));
        private readonly ApiSampleDbContext _context;
        private readonly ApiItemService _service;

        public ApiItemServiceTests()
        {
            _context = _db.CreateContext();
            _service = new ApiItemService(new ApiItemRepository(_context));
        }

        public void Dispose()
        {
            _context.Dispose();
            _db.Dispose();
        }

        [Fact]
        public async Task CreateAsync_SavesItemAndReturnsResponseWithId()
        {
            var created = await _service.CreateAsync(NewRequest("ノートPC", 120000m, 5));

            Assert.True(created.Id > 0);
            Assert.Equal("ノートPC", created.Name);
            Assert.Equal(120000m, created.Price);
            Assert.NotEqual(default, created.CreateDate);

            using var verify = _db.CreateContext();
            Assert.Equal("ノートPC", verify.ApiItems.Single().Name);
        }

        [Fact]
        public async Task GetAllAsync_ReturnsItemsInIdOrder()
        {
            await _service.CreateAsync(NewRequest("1件目", 100m, 1));
            await _service.CreateAsync(NewRequest("2件目", 200m, 2));

            var items = await _service.GetAllAsync();

            Assert.Equal(new[] { "1件目", "2件目" }, items.Select(x => x.Name));
        }

        [Fact]
        public async Task GetByIdAsync_NotFound_ReturnsNull()
        {
            Assert.Null(await _service.GetByIdAsync(9999));
        }

        [Fact]
        public async Task UpdateAsync_ExistingItem_UpdatesAllFields()
        {
            var created = await _service.CreateAsync(NewRequest("旧名", 100m, 1));

            var updated = await _service.UpdateAsync(created.Id, NewRequest("新名", 250m, 9, "説明"));

            Assert.NotNull(updated);
            Assert.Equal("新名", updated!.Name);
            using var verify = _db.CreateContext();
            var saved = verify.ApiItems.Single();
            Assert.Equal("新名", saved.Name);
            Assert.Equal(250m, saved.Price);
            Assert.Equal(9, saved.Stock);
            Assert.Equal("説明", saved.Description);
        }

        [Fact]
        public async Task UpdateAsync_NotFound_ReturnsNullWithoutCreating()
        {
            // PUT で存在しない ID を指定しても新規作成はしない（Controller は 404 を返す前提）
            var result = await _service.UpdateAsync(9999, NewRequest("x", 1m, 1));

            Assert.Null(result);
            using var verify = _db.CreateContext();
            Assert.Empty(verify.ApiItems);
        }

        [Fact]
        public async Task DeleteAsync_ExistingItem_RemovesAndReturnsTrue()
        {
            var created = await _service.CreateAsync(NewRequest("削除対象", 1m, 1));

            Assert.True(await _service.DeleteAsync(created.Id));

            using var verify = _db.CreateContext();
            Assert.Empty(verify.ApiItems);
        }

        [Fact]
        public async Task DeleteAsync_NotFound_ReturnsFalse()
        {
            Assert.False(await _service.DeleteAsync(9999));
        }

        private static ApiItemRequest NewRequest(string name, decimal price, int stock, string? description = null)
            => new() { Name = name, Price = price, Stock = stock, Description = description };
    }
}
