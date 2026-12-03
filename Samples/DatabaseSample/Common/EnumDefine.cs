using System.ComponentModel.DataAnnotations;

namespace DatabaseSample.Common;

/// <summary>一覧を再表示したきっかけ。ビューの JavaScript が名前（"Research" など）で送ってくる。</summary>
public enum PageRead
{
    /// <summary>検索ボタン</summary>
    Research,
    /// <summary>ページ移動</summary>
    Paging,
    /// <summary>列見出しでの並べ替え</summary>
    Sorting,
    /// <summary>表示件数の変更</summary>
    ChangeRecordNum,
}

/// <summary>ドロップダウン・ラジオボタン・チェックボックスの見本に使う選択肢。DB に数値で保存する。</summary>
public enum SampleEnum
{
    [Display(Name = "選択肢1")]
    select1 = 0,
    [Display(Name = "選択肢2")]
    select2 = 2,
    [Display(Name = "選択肢3")]
    select3 = 3,
}

/// <summary>2 つ目の選択肢の見本（複数の enum を並べる画面の確認用）。</summary>
public enum SampleEnum2
{
    [Display(Name = "選択肢21")]
    select21 = 0,
    [Display(Name = "選択肢22")]
    select22 = 2,
    [Display(Name = "選択肢23")]
    select23 = 3,
}
