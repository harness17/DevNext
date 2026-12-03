namespace Dev.CommonLibrary.Common;

/// <summary>入力チェックで使う正規表現。</summary>
public static class ConstRegExpr
{
    /// <summary>メールアドレス（HTML の input type=email とほぼ同じ判定）。</summary>
    public const string MailAddress = @"^[a-zA-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-zA-Z0-9-]+(?:\.[a-zA-Z0-9-]+)*$";

    /// <summary>ハイフンなしの電話番号（0 始まり 10〜11 桁）。</summary>
    public const string PhoneNumber = @"^0\d{9,10}$";

    /// <summary>郵便番号（ハイフンはあってもなくてもよい）。</summary>
    public const string PostalCode = @"^\d{3}-?\d{4}$";

    /// <summary>Windows で予約されているファイル名（CON・NUL・COM1 など）。</summary>
    public const string InvalidFileName = @"(CON|PRN|AUX|CLOCK\$|NUL|COM[1-9]|LPT[1-9])(\.|$)";
}
