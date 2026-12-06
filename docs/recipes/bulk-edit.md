# レシピ: 一括編集（親子エンティティ）

`Samples/DatabaseSample` の `SampleEntity` + `SampleEntityChild` の実装を参考にしてください。

## エンティティ設計

```
SampleEntityBase (abstract) : SiteEntityBase
  ├── SampleEntity          // 本体テーブル
  └── SampleEntityHistory   // 履歴テーブル

SampleEntityChildBase (abstract) : SiteEntityBase
  ├── SampleEntityChild          // 子テーブル
  └── SampleEntityChildHistory   // 子履歴テーブル
```

## 画面フロー

1. 親エンティティの編集画面で子エンティティ一覧を表示
2. 子の追加・編集・削除を JavaScript で行い、フォーム送信で一括確定
3. Service 層でトランザクション内に親・子を保存

## ViewModel

```csharp
public class BulkEditViewModel
{
    public SampleEntity Parent { get; set; } = new();

    /// <summary>子エンティティ一覧（追加・編集・削除を含む）</summary>
    public List<SampleEntityChild> Children { get; set; } = new();

    /// <summary>削除対象の子エンティティIDリスト</summary>
    public List<long> DeleteChildIds { get; set; } = new();
}
```

## Service 層（トランザクション）

```csharp
public bool SaveBulkEdit(BulkEditViewModel model)
{
    // 親 Id も hidden 値で改ざんされうる。存在しない・論理削除済みの親は更新しない（Controller は 404 を返す）
    var parent = _parentRepository.SelectById(model.Parent.Id);
    if (parent == null || parent.DelFlag) return false;

    // 親エンティティを更新
    _parentRepository.Update(model.Parent);

    // 送信された子 Id は改ざんされうるため、この親の有効な子だけを操作対象にする
    var existing = _childRepository.GetChildrenByParentId(model.Parent.Id).ToDictionary(c => c.Id);

    // 削除対象の子を論理削除（この親の子でない Id は無視）
    foreach (var id in model.DeleteChildIds)
        if (existing.TryGetValue(id, out var target))
            _childRepository.LogicalDelete(target);

    // 子の追加・更新
    foreach (var child in model.Children)
    {
        if (child.Id == 0)
        {
            child.ParentId = model.Parent.Id;
            _childRepository.Insert(child);
        }
        else if (existing.TryGetValue(child.Id, out var entity))
        {
            // 既存の子は DB から取得したエンティティに値を写して更新する（他の親の子・存在しない Id は無視）
            entity.StringData = child.StringData;
            _childRepository.Update(entity);
        }
    }
    return true;
}
```

## View（動的行追加）

```html
<div id="childList">
    @foreach (var child in Model.Children)
    {
        <partial name="_ChildRow" model="child" />
    }
</div>

<button type="button" id="addChild">行を追加</button>
```

```javascript
// 行追加
$('#addChild').on('click', function () {
    $.get('/DatabaseSample/NewChildRow', function (html) {
        $('#childList').append(html);
    });
});

// 行削除
$(document).on('click', '.deleteChild', function () {
    const id = $(this).data('id');
    if (id > 0) {
        // 既存行は削除IDリストに追加
        $('<input>').attr({ type: 'hidden', name: 'DeleteChildIds', value: id })
            .appendTo('#mainForm');
    }
    $(this).closest('.child-row').remove();
});
```

## ポイント

- 既存子の削除は `DeleteChildIds` に ID を収集し、後から一括論理削除
- 新規追加行は `Id = 0` で識別
- **親 Id も改ざんされうる**。`SelectById` は論理削除済みも返し、存在しなければ null なので、親の存在と `DelFlag` を確認してから更新する
- **送信された子 Id をそのまま `SelectById` / `Update` に渡さない**。hidden の Id を書き換えると別の親の子を更新・削除でき、存在しない Id では null 参照で落ちる。必ず「この親の有効な子」の一覧と突き合わせてから操作する（`DatabaseSampleService.BulkUpdate` と回帰テスト `BulkUpdate_ChildIdOfAnotherParent_DoesNotModifyIt` を参照）
- パーシャルビューで行テンプレートを切り出すと管理しやすい
