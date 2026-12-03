namespace Dev.CommonLibrary.Extensions;

/// <summary>シーケンス向けの小さな拡張メソッド。</summary>
public static class IEnumerableExtension
{
    /// <summary>null か、要素が 1 つもないとき true。</summary>
    public static bool IsNullOrEmpty<T>(this IEnumerable<T>? source) => source is null || !source.Any();
}
