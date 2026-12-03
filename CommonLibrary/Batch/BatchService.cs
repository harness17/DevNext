using Dev.CommonLibrary.Common;

namespace Dev.CommonLibrary.Batch;

/// <summary>
/// バッチを実行する入口。名前付き Mutex で同じバッチの二重起動を防ぐ。
/// タスクスケジューラーなどから前回の処理が終わらないうちに次が起動しても、後から来た方は何もせずに終わる。
/// </summary>
public class BatchService
{
    private readonly Logger _logger = Logger.GetLogger();

    /// <param name="batch">実行する処理。</param>
    /// <param name="mutexName">二重起動の判定に使う名前。バッチごとに変える。</param>
    public void Run(IBatch batch, string mutexName)
    {
        using var mutex = new Mutex(initiallyOwned: true, mutexName, out var acquired);
        if (!acquired)
        {
            _logger.Info(new LogModel($"{mutexName} は実行中のため、今回の起動では何もしません。"));
            return;
        }

        try
        {
            batch.Exec();
        }
        catch (Exception ex)
        {
            batch.ExceptionHandler(ex);
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }
}
