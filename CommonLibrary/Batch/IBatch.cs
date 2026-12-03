namespace Dev.CommonLibrary.Batch;

/// <summary><see cref="BatchService"/> から呼ばれるバッチ処理の本体。</summary>
public interface IBatch
{
    /// <summary>処理の本体。</summary>
    void Exec();

    /// <summary><see cref="Exec"/> が例外を投げたときに呼ばれる。ログ出力や通知はここで行う。</summary>
    void ExceptionHandler(Exception ex);
}
