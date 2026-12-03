using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Dev.CommonLibrary.Attributes;

namespace Dev.CommonLibrary.Extensions;

/// <summary>enum の値に付けた属性（Display・SubValue）を読む拡張メソッド。</summary>
public static class EnumExtensions
{
    /// <summary>[Display(Name = ...)] の表示名。属性がなければ enum の名前そのもの。</summary>
    public static string? DisplayName(this Enum value)
    {
        var display = FieldOf(value)?.GetCustomAttribute<DisplayAttribute>(inherit: false);
        if (display is null)
        {
            return value.ToString();
        }
        // リソースファイルを使う場合は GetName() がカルチャに応じた文字列を返す
        return display.ResourceType is null ? display.Name : display.GetName();
    }

    /// <summary>[Display(Description = ...)] の説明文。なければ null。</summary>
    public static string? DisplayDescription(this Enum value)
        => FieldOf(value)?.GetCustomAttribute<DisplayAttribute>(inherit: false)?.Description;

    /// <summary>[SubValue("...")] の値を <typeparamref name="T"/> に変換して返す。なければ default。</summary>
    public static T? ToSubValue<T>(this Enum value)
    {
        var sub = FieldOf(value)?.GetCustomAttribute<SubValueAttribute>(inherit: false);
        return sub is null ? default : (T)Convert.ChangeType(sub.SubValue, typeof(T));
    }

    /// <summary>enum 値に対応するフィールド。フラグの組み合わせなど、定義にない値なら null。</summary>
    private static FieldInfo? FieldOf(Enum value) => value.GetType().GetField(value.ToString());
}
