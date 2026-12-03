namespace FileSample.Common;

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
