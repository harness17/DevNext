using AutoMapper;
using Dev.CommonLibrary.Common;
using Dev.CommonLibrary.Repository;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Logging.Abstractions;
using WizardSample.Models;

namespace WizardSample.Common;

/// <summary>WizardSample で使う画面まわりの小さな共通処理。</summary>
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
}
