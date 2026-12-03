namespace Dev.CommonLibrary.Common;

/// <summary>
/// 一覧画面のページングとソートの状態。
/// プロパティ名はフォームやクエリ文字列の項目名にそのまま使うため、小文字始まりにしている。
/// </summary>
public class CommonListPagerModel
{
    public CommonListPagerModel(int page = 1, string sort = "", string sortdir = "ASC", int recordNumber = 10)
    {
        this.page = page;
        this.sort = sort;
        this.sortdir = sortdir;
        this.recordNumber = recordNumber;
    }

    /// <summary>表示中のページ（1 始まり）。</summary>
    public int page { get; set; }

    /// <summary>ソートする列名。空なら既定の並び。</summary>
    public string sort { get; set; }

    /// <summary>"ASC" または "DESC"。</summary>
    public string sortdir { get; set; }

    /// <summary>1 ページの件数。0 なら全件。</summary>
    public int recordNumber { get; set; }

    /// <summary>ページャーのリンク文言。</summary>
    public PagerTextModel PagerTextModel { get; set; } = new();
}

/// <summary>「全 N 件中 a〜b 件を表示」のような一覧の要約。</summary>
public class CommonListSummaryModel
{
    public CommonListSummaryModel(int currentPage, int totalRecords, int firstRecord, int endRecord, string summary)
    {
        CurrentPage = currentPage;
        TotalRecords = totalRecords;
        FirstRecord = firstRecord;
        EndRecord = endRecord;
        Summary = summary;
    }

    public int CurrentPage { get; set; }
    public int TotalRecords { get; set; }
    public int FirstRecord { get; set; }
    public int EndRecord { get; set; }
    public string Summary { get; set; }
}

/// <summary>ページャーの「最初・前へ・次へ・最後」に出す文言。画面ごとに差し替えられる。</summary>
public class PagerTextModel
{
    public string firstText { get; set; } = "最初";
    public string previousText { get; set; } = "前へ";
    public string nextText { get; set; } = "次へ";
    public string lastText { get; set; } = "最後";
}
