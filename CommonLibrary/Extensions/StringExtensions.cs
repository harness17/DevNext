using System.Web;

namespace Dev.CommonLibrary.Extensions;

/// <summary>文字列向けの拡張メソッド。</summary>
public static class StringExtensions
{
    public static string? HtmlEncode(this string? value) => value is null ? null : HttpUtility.HtmlEncode(value);

    public static string? HtmlDecode(this string? value) => value is null ? null : HttpUtility.HtmlDecode(value);

    /// <summary>改行（CRLF・CR・LF）を &lt;br /&gt; に変える。null なら空文字。</summary>
    public static string GetBrText(this string? value)
    {
        if (value is null)
        {
            return string.Empty;
        }
        // CRLF を先に LF へそろえてから置き換えると、CRLF が br 2 つにならない
        return value.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "<br />");
    }

    /// <summary>渡した文字列をすべて含むとき true。</summary>
    public static bool ContainsAll(this string source, params string[] values) => values.All(source.Contains);

    /// <summary>渡した文字列のどれかを含むとき true。</summary>
    public static bool ContainsAny(this string source, params string[] values) => values.Any(source.Contains);

    /// <summary>先頭から最大 length 文字。</summary>
    public static string Left(this string s, int length) => s.Length > length ? s[..length] : s;

    /// <summary>start 文字目から最大 length 文字。</summary>
    public static string Mid(this string s, int start, int length) => s.Substring(start, Math.Min(length, s.Length - start));

    /// <summary>末尾から最大 length 文字。</summary>
    public static string Right(this string s, int length) => s.Length > length ? s[^length..] : s;
}
