using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dev.CommonLibrary.Extensions;

/// <summary>任意のオブジェクト向けの拡張メソッド。</summary>
public static class ObjectExtensions
{
    /// <summary>同じ型の新しいインスタンスへプロパティを写したコピーを返す（AutoMapper の同型マップ）。</summary>
    public static T? Clone<T>(this T source) where T : class
        => new MapperConfiguration(cfg => cfg.CreateMap<T, T>(), NullLoggerFactory.Instance)
            .CreateMapper()
            .Map<T, T>(source);

    /// <summary>文字列にする。null なら null。書式を渡すと日付や数値をその書式で整える。</summary>
    public static string? ToStringOrDefault(this object? value, string? format = null) => value switch
    {
        null => null,
        IFormattable formattable when format is not null => formattable.ToString(format, null),
        _ => value.ToString(),
    };

    /// <summary>文字列にする。null なら空文字。</summary>
    public static string ToStringOrEmpty(this object? value, string? format = null)
        => value.ToStringOrDefault(format) ?? string.Empty;
}
