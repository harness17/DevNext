namespace Dev.CommonLibrary.Attributes;

/// <summary>
/// enum の各値に、表示名とは別の値（コードや外部システム側の ID など）を持たせる属性。
/// 取り出しは <c>EnumExtensions.ToSubValue&lt;T&gt;()</c>。
/// </summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
public class SubValueAttribute(string subValue) : Attribute
{
    public string SubValue { get; } = subValue;
}
