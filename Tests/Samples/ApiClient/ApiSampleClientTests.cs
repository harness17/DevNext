using System.Net;
using System.Text;
using ApiClientSample.Models;
using ApiClientSample.Services;
using Xunit;

namespace Tests.Samples.ApiClient
{
    /// <summary>
    /// 外部 API クライアントの応答の解釈（成功・認証失敗・通信エラー）と、送信するリクエストを検証する。
    /// 実サーバーへは接続せず、偽の HttpMessageHandler で応答を差し替える。
    /// </summary>
    public class ApiSampleClientTests
    {
        // ─── ログイン ──────────────────────────────────────────────────────────

        [Fact]
        public async Task LoginAsync_Success_ReturnsTokenAndRoles()
        {
            var handler = new FakeHandler(HttpStatusCode.OK, "{\"token\":\"jwt-token\",\"roles\":[\"Admin\",\"Member\"]}");

            var result = await CreateClient(handler).LoginAsync("admin1@sample.jp", "Admin1!");

            Assert.NotNull(result);
            Assert.Equal("jwt-token", result!.Token);
            Assert.Equal(new[] { "Admin", "Member" }, result.Roles);
            Assert.True(result.IsAdmin);
            // 送信内容: POST /api/auth/login に JSON でメールアドレスとパスワードを送る
            Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
            Assert.Equal("/api/auth/login", handler.LastRequest.RequestUri!.AbsolutePath);
            Assert.Contains("\"email\":\"admin1@sample.jp\"", handler.LastBody);
        }

        [Fact]
        public async Task LoginAsync_WithoutRoles_ReturnsEmptyRoles()
        {
            var handler = new FakeHandler(HttpStatusCode.OK, "{\"token\":\"jwt-token\"}");

            var result = await CreateClient(handler).LoginAsync("member1@sample.jp", "Member1!");

            Assert.Empty(result!.Roles);
            Assert.False(result.IsAdmin);
        }

        [Fact]
        public async Task LoginAsync_Unauthorized_ReturnsNull()
        {
            var handler = new FakeHandler(HttpStatusCode.Unauthorized, "");

            Assert.Null(await CreateClient(handler).LoginAsync("x@example.com", "wrong"));
        }

        [Fact]
        public async Task LoginAsync_ResponseWithoutToken_ReturnsNull()
        {
            var handler = new FakeHandler(HttpStatusCode.OK, "{\"roles\":[\"Admin\"]}");

            Assert.Null(await CreateClient(handler).LoginAsync("x@example.com", "pw"));
        }

        [Fact]
        public async Task LoginAsync_ServerUnreachable_ReturnsNullInsteadOfThrowing()
        {
            // 通信エラー（API サーバー停止など）は例外を画面に出さず、ログイン失敗として扱う
            var handler = new FakeHandler(new HttpRequestException("接続できません"));

            Assert.Null(await CreateClient(handler).LoginAsync("x@example.com", "pw"));
        }

        // ─── 商品 CRUD ─────────────────────────────────────────────────────────

        [Fact]
        public async Task GetItemsAsync_SendsBearerTokenAndParsesCaseInsensitiveJson()
        {
            var handler = new FakeHandler(HttpStatusCode.OK, "[{\"Id\":1,\"name\":\"ノートPC\",\"PRICE\":1200.5,\"stock\":3}]");

            var items = await CreateClient(handler).GetItemsAsync("jwt-token");

            var item = Assert.Single(items!);
            Assert.Equal(1, item.Id);
            Assert.Equal("ノートPC", item.Name);
            Assert.Equal(1200.5m, item.Price);
            // ポイント: API 呼び出しには Authorization: Bearer <token> を付ける
            Assert.Equal("Bearer", handler.LastRequest!.Headers.Authorization!.Scheme);
            Assert.Equal("jwt-token", handler.LastRequest.Headers.Authorization.Parameter);
        }

        [Fact]
        public async Task GetItemAsync_NotFound_ReturnsNull()
        {
            var handler = new FakeHandler(HttpStatusCode.NotFound, "");

            Assert.Null(await CreateClient(handler).GetItemAsync(9999, "jwt-token"));
            Assert.Equal("/api/items/9999", handler.LastRequest!.RequestUri!.AbsolutePath);
        }

        [Fact]
        public async Task CreateItemAsync_Forbidden_ReturnsNull()
        {
            // Member が Admin 専用の登録 API を呼ぶと 403 になり、クライアントは null を返す
            var handler = new FakeHandler(HttpStatusCode.Forbidden, "");

            var result = await CreateClient(handler).CreateItemAsync(new ItemFormViewModel { Name = "x", Price = 1, Stock = 1 }, "member-token");

            Assert.Null(result);
            Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
            Assert.Contains("\"Name\":\"x\"", handler.LastBody);
        }

        [Fact]
        public async Task UpdateItemAsync_Success_SendsPutAndReturnsUpdatedItem()
        {
            var handler = new FakeHandler(HttpStatusCode.OK, "{\"id\":5,\"name\":\"新名\",\"price\":10,\"stock\":2}");

            var result = await CreateClient(handler).UpdateItemAsync(5, new ItemFormViewModel { Name = "新名", Price = 10, Stock = 2 }, "jwt-token");

            Assert.Equal("新名", result!.Name);
            Assert.Equal(HttpMethod.Put, handler.LastRequest!.Method);
            Assert.Equal("/api/items/5", handler.LastRequest.RequestUri!.AbsolutePath);
        }

        [Theory]
        [InlineData(HttpStatusCode.NoContent, true)]
        [InlineData(HttpStatusCode.NotFound, false)]
        [InlineData(HttpStatusCode.Forbidden, false)]
        public async Task DeleteItemAsync_ReturnsWhetherStatusIsSuccess(HttpStatusCode status, bool expected)
        {
            var handler = new FakeHandler(status, "");

            Assert.Equal(expected, await CreateClient(handler).DeleteItemAsync(1, "jwt-token"));
            Assert.Equal(HttpMethod.Delete, handler.LastRequest!.Method);
        }

        [Fact]
        public async Task GetItemsAsync_ServerUnreachable_ReturnsNull()
        {
            var handler = new FakeHandler(new HttpRequestException("接続できません"));

            Assert.Null(await CreateClient(handler).GetItemsAsync("jwt-token"));
        }

        // ─── ヘルパー ──────────────────────────────────────────────────────────

        // ポイント: クライアントは相対 URL で呼ぶため BaseAddress が必須（無いと InvalidOperationException になり、
        //           本来確かめたい HttpRequestException の経路を通らない）
        private static ApiSampleClient CreateClient(FakeHandler handler)
            => new(new HttpClient(handler) { BaseAddress = new Uri("http://api.test") });

        /// <summary>固定の応答を返し、最後に受け取ったリクエストを記録する偽ハンドラー。</summary>
        private sealed class FakeHandler : HttpMessageHandler
        {
            private readonly HttpStatusCode _status;
            private readonly string _body = "";
            private readonly Exception? _exception;

            public FakeHandler(HttpStatusCode status, string body) { _status = status; _body = body; }
            public FakeHandler(Exception exception) { _exception = exception; }

            public HttpRequestMessage? LastRequest { get; private set; }
            public string LastBody { get; private set; } = "";

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                LastRequest = request;
                // リクエスト本文は送信後に破棄されるため、ここで読み取って保持する
                LastBody = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
                if (_exception != null) throw _exception;
                return new HttpResponseMessage(_status) { Content = new StringContent(_body, Encoding.UTF8, "application/json") };
            }
        }
    }
}
