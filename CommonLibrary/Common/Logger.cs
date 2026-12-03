using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;

namespace Dev.CommonLibrary.Common;

/// <summary>
/// アプリ全体で 1 つだけ持つログ出力の窓口。
/// 起動時に <see cref="SetLogger"/> で ILogger を渡すまでは、何も出力しない。
/// </summary>
public class Logger
{
    private static readonly Logger Shared = new();
    private ILogger? _inner;

    private Logger()
    {
    }

    public static Logger GetLogger() => Shared;

    /// <summary>実際の出力先を設定する（Program.cs やバッチの起動時に呼ぶ）。</summary>
    public void SetLogger(ILogger logger) => _inner = logger;

    public void Debug(ILogModel model) => Write(LogLevel.Debug, model, null);
    public void Info(ILogModel model) => Write(LogLevel.Information, model, null);
    public void Warn(ILogModel model) => Write(LogLevel.Warning, model, null);
    public void Warn(ILogModel model, Exception ex) => Write(LogLevel.Warning, model, ex);
    public void Error(ILogModel model) => Write(LogLevel.Error, model, null);

    /// <summary>例外は残したいので、メッセージが空でも出力する。</summary>
    public void Error(ILogModel model, Exception ex)
        => _inner?.Log(LogLevel.Error, ex, model.Message ?? string.Empty);

    /// <summary>メッセージが null のもの（ログ対象外の指定）は出さない。</summary>
    private void Write(LogLevel level, ILogModel model, Exception? ex)
    {
        var message = model.Message;
        if (message is null || _inner is null)
        {
            return;
        }
        _inner.Log(level, ex, message);
    }
}

/// <summary>ログ 1 件分の内容。Message が null のときは出力しない。</summary>
public interface ILogModel
{
    string? Message { get; }
}

/// <summary>
/// 「ファイル名 TAB メソッド名 TAB 本文」の形で 1 行にまとめるログ。
/// ファイル名とメソッド名は呼び出し元からコンパイラが埋める。
/// </summary>
public class LogModel : ILogModel
{
    protected string FileName { get; }
    protected string Method { get; }
    protected string? Msg { get; set; }

    public LogModel(string msg, [CallerFilePath] string sourceFilePath = "", [CallerMemberName] string method = "")
        : this(sourceFilePath, method)
    {
        Msg = msg;
    }

    protected LogModel([CallerFilePath] string sourceFilePath = "", [CallerMemberName] string method = "")
    {
        FileName = Path.GetFileName(sourceFilePath);
        Method = method;
    }

    public virtual string? Message => $"{FileName}\t{Method}\t{Msg}";
}
