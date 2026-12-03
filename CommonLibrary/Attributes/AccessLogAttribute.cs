using System.Runtime.CompilerServices;
using System.Text.Json;
using Dev.CommonLibrary.Common;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Dev.CommonLibrary.Attributes;

/// <summary>
/// アクションが呼ばれるたびに、誰がどの画面を開いたかを 1 行の JSON でログに残すフィルター。
/// 内容を変えたいときは <see cref="CreateLogModel"/> をオーバーライドする。
/// </summary>
public class AccessLogAttribute : Attribute, IActionFilter
{
    private readonly Logger _logger = Logger.GetLogger();

    public void OnActionExecuting(ActionExecutingContext context) => _logger.Info(CreateLogModel(context));

    public void OnActionExecuted(ActionExecutedContext context)
    {
        // 実行後には何も残さない
    }

    public virtual ILogModel CreateLogModel(ActionExecutingContext context,
        [CallerFilePath] string sourceFilePath = "",
        [CallerMemberName] string method = "")
        => new AccessLogModel(context, sourceFilePath, method);
}

/// <summary>コントローラーに付ける表示名（アクセスログ用）。</summary>
[AttributeUsage(AttributeTargets.Class)]
public class ControllerAttribute : Attribute
{
    public string Name { get; set; } = "";
}

/// <summary>アクションに付ける表示名と、アクセスログに残すかどうか。</summary>
[AttributeUsage(AttributeTargets.Method)]
public class ActionAttribute : Attribute
{
    public string Name { get; set; } = "";

    /// <summary>false にするとアクセスログを出さない（ポーリング用の API など）。</summary>
    public bool ShowLog { get; set; } = true;
}

/// <summary>アクセスログ 1 件。リクエストの情報を JSON にまとめて本文にする。</summary>
public class AccessLogModel : LogModel, ILogModel
{
    private readonly ActionExecutingContext _context;

    public AccessLogModel(ActionExecutingContext context, string sourceFilePath = "", string method = "")
        : base(sourceFilePath, method)
    {
        _context = context;
    }

    public override string? Message
    {
        get
        {
            var metadata = _context.ActionDescriptor.EndpointMetadata;
            var action = metadata.OfType<ActionAttribute>().FirstOrDefault();
            if (action is { ShowLog: false })
            {
                return null;
            }

            var controller = metadata.OfType<ControllerAttribute>().FirstOrDefault();
            var http = _context.HttpContext;
            var route = _context.RouteData.Values;

            Msg = JsonSerializer.Serialize(new
            {
                Name = http.User?.Identity?.Name,
                Controller = route["controller"]?.ToString(),
                ControllerName = controller?.Name,
                Action = route["action"]?.ToString(),
                ActionName = action?.Name,
                IPAddress = http.Connection.RemoteIpAddress?.ToString(),
                UserAgent = http.Request.Headers.UserAgent.ToString(),
                Method = http.Request.Method,
            });
            return base.Message;
        }
    }
}
