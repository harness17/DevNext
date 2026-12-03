using AutoMapper;
using Dev.CommonLibrary.Common;
using Dev.CommonLibrary.Repository;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Logging.Abstractions;
using Site.Models;
using System.Globalization;

namespace Site.Common;

/// <summary>DevNext 本体で使う画面まわりの小さな共通処理。</summary>
public static class LocalUtil
{
    /// <summary>一覧の「表示件数」ドロップダウンの選択肢（10・20・30 件）。</summary>
    public static IEnumerable<SelectListItem> SetRecordNumberList()
        => new[] { 10, 20, 30 }.Select(n => new SelectListItem($"{n}件", n.ToString())).ToArray();

    /// <summary>ページングの Skip/Take をクエリに足す。1 ページの件数が 0 なら全件のまま。</summary>
    public static void SetTakeSkip<TModel, TCondModel>(ref IQueryable<TModel> query, TCondModel cond)
        where TCondModel : IRepositoryCondModel
    {
        var size = cond.Pager.recordNumber;
        if (size == 0)
        {
            return;
        }
        query = query.Skip((cond.Pager.page - 1) * size).Take(size);
    }

    /// <summary>今のカルチャが英語なら英語、それ以外は日本語の文字列を返す。</summary>
    public static string MultiLangStr(IMultipleLanguagesString? s)
    {
        if (s is null)
        {
            return "";
        }
        var isEnglish = string.Equals(CultureInfo.CurrentCulture.Parent.IetfLanguageTag, nameof(LanguageMin.en), StringComparison.OrdinalIgnoreCase);
        return (isEnglish ? s.En : s.Ja) ?? "";
    }

    public static string GetCreateAlertMessage(string title) => GetAlertMessage("{1}を登録しました。", title);
    public static string GetUpdateAlertMessage(string title) => GetAlertMessage("{1}を更新しました。", title);
    public static string GetDeleteAlertMessage(string title) => GetAlertMessage("{1}を削除しました。", title);
    public static string GetErrorAlertMessage(string title) => GetAlertMessage("{1}の処理に失敗しました。", title);

    /// <summary>画面に出す完了・失敗メッセージ。テンプレートの {0} と {1} のどちらにも title が入る。</summary>
    public static string GetAlertMessage(string template, string title) => string.Format(template, title, title);

    /// <summary>セッションに残したページング状態を、画面ごとの検索モデルに写す。保存がなければ初期状態のまま返す。</summary>
    public static T MapPageModelTo<T>(SearchModelBase? pageModel) where T : ISearchModelBase, new()
    {
        var target = new T();
        if (pageModel is null)
        {
            return target;
        }
        return new MapperConfiguration(cfg => cfg.CreateMap<SearchModelBase, T>(), NullLoggerFactory.Instance)
            .CreateMapper()
            .Map(pageModel, target);
    }

    /// <summary>
    /// 一覧の再表示のきっかけ（ページ移動・件数変更・再検索・並べ替え）に合わせて、検索条件のページャーを更新する。
    /// 初回（ページャーがまだない）は画面の値でページャーを作る。
    /// </summary>
    public static void SetPager(SearchCondModelBase? cond, ISearchModelBase baseModel)
    {
        cond ??= new SearchCondModelBase();
        if (cond.Pager is null)
        {
            cond.Pager = new CommonListPagerModel(baseModel.Page, baseModel.Sort, baseModel.SortDir, baseModel.RecordNum);
            return;
        }

        var pager = cond.Pager;
        switch (baseModel.PageRead)
        {
            case PageRead.ChangeRecordNum:
                // 件数を変えたら 1 ページ目に戻す
                pager.page = 1;
                pager.recordNumber = baseModel.RecordNum;
                return;
            case PageRead.Paging:
                pager.page = baseModel.Page;
                break;
            case PageRead.Sorting:
                pager.sort = baseModel.Sort;
                pager.sortdir = baseModel.SortDir;
                break;
            case PageRead.Research:
                break;
            default:
                return;
        }
        // 件数を変えた操作以外は、保存してある件数を画面に戻す
        baseModel.RecordNum = pager.recordNumber;
    }
}
