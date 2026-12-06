# DevNext 共同開発ハンドオフ

最終更新: 2026-12-06
対象リポジトリ: `H:/ClaudeCode/DevNext`
status: active

このファイルは Codex と Claude Code の相互ハンドオフ log。書式・更新タイミングは `.claude/rules/handoff-protocol.md`、汎用ハーネスは `.claude/rules/cross-agent-harness.md`、プロジェクト固有 profile は `.claude/rules/project-collaboration-profile.md` を参照。

---

## 2026-12-06 16:30 追記（Samples のテスト追加・DatabaseSample の不具合修正 — Claude Code 作成）

- 対象: `feature/samples-tests`（develop から分岐。PR #6 のマージ待ちのため develop には未反映）
- 作成者: Claude Code
- 主題: 8 つの Sample のサービス層にテストを追加し、テスト中に見つけた DatabaseSample の不具合 2 件を修正
- 触ってよい範囲: `Tests/`、`Samples/DatabaseSample/Service/DatabaseSampleService.cs`、`docs/テスト設計書.*`、`docs/テストケース一覧.xlsx`、`docs/customization.md`、`docs/recipes/bulk-edit.md`、`.claude/rules/testing.md`
- 触ってはいけない範囲: ほかの Sample の本番コード（ExcelSample の CSV 不具合は未修正のまま）
- 変更内容:
  - 参照方式: `Tests.csproj` から各 Sample を `ProjectReference` し、テストは `Tests/Samples/<名前>/`。CI の Test ステップを変えずに走らせるため。Release 構成でもビルド衝突なしを確認済み
  - `Tests/Infrastructure/SqliteTestContext.cs`（任意の DbContext 向けの SQLite インメモリ）を追加
  - 不具合修正 1: DatabaseSample の Excel 取り込みで数値・真偽値をエンティティに代入しておらず、常に 0 / false だった
  - 不具合修正 2: DatabaseSample の一括更新で、送信された子 Id がその親の子か確認していなかった（別の親の子を書き換えられる・存在しない Id で NullReferenceException）。この親の有効な子だけを更新するよう変更。
  - 不具合修正 3（Evaluator レビューで検出）: 一括更新で親 Id の存在・論理削除を確認していなかった（存在しない親で NullReferenceException、削除済みの親を書き換えて子を追加できる）。`BulkUpdate` を `bool` に変え、Controller は false のとき 404 を返す。`docs/recipes/bulk-edit.md` のコード例も同じ穴があったので合わせて修正
  - Sample 削除手順（`customization.md`・`testing.md`）に「Tests の参照と `Tests/Samples/<名前>/` も消す」を追記。承認申請・スケジュール削除手順にも Tests 側の削除を追記
- セルフ verify: `dotnet build DevNext.slnx -c Release` 0 エラー（警告は既存の ASPDEPR003）/ `dotnet test` 合格 311・スキップ 1・失敗 0。テストメソッド 198 → 271（Samples 73）。CI（ubuntu）で CSV 出力テストが改行コード（LF）の違いで落ちたため、テストを CRLF・LF の両対応に修正済み
- 実動確認: DatabaseSample を起動し agent-browser で、一括登録 → 一括編集で子の更新と hidden の子 Id を別の親の子に改ざんして送信 → 自分の子は更新・消した子は論理削除・別の親の子は不変を DB で確認。xlsx 取り込みで数値 77・真偽値 true・Enum が入ることを確認。親 Id を存在しない値・削除済みの親に改ざんした送信が 404 になり DB が変わらないことも確認（DatabaseSampleDB に確認用データ「ブラウザ確認_*」が残っている）
- 未解決:
  - （修正済み・`feature/excel-csv-fix`）ExcelSample の CSV 取り込み `ParseCsvLine` が行末に空フィールドを 1 つ足して列数を 1 多く数えていた。行がカンマで終わるときだけ空フィールドを足すよう修正し、Skip していた再現テストを有効化・拡充（テスト 316 件すべて合格、スキップ 0）。ExcelSample の画面からの CSV 取り込みでも「実際: 3列」と表示されることを確認
  - ExcelSample は出力（ID 列あり）と取り込み（商品名から）の列順が違い、出力したファイルをそのまま取り込めない（画面に列順が明記されているため仕様として据え置き）
- 次アクション:
  - develop へ取り込み済み。master への PR とマージ

---

## 2026-12-06 13:50 追記（コアのテスト拡充・状態絞り込みの修正 — Claude Code 作成）

- 対象: `develop`（PR #4 の CommonLibrary 書き直しの上に rebase 済み）
- 作成者: Claude Code
- 主題: 承認ワークフロー・スケジュール・通知・承認申請リポジトリのテストを追加し、テスト中に見つけた申請一覧の状態絞り込みの不具合を修正
- 触ってよい範囲: `Tests/`、`docs/テスト設計書.*`、`docs/テストケース一覧.xlsx`、`.claude/rules/testing.md`
- 触ってはいけない範囲: 本番コード（下記の不具合修正 1 か所のみ変更）
- 変更内容:
  - 不具合修正: `ApprovalWorkflowService.BuildCondModel` が状態ドロップダウンの値（Enum 名 `"Pending"`）を `int.TryParse` で解釈して絞り込みを無視していたのを、名前（大文字小文字無視）と定義済みの数値を個別に判定する `ParseStatus` に変更。`Enum.TryParse` はカンマ区切りの名前を OR 結合して `"Draft,Pending"` が承認済みに化けるため使わない（Evaluator レビューで検出）。回帰テストを追加
  - `Tests/Infrastructure/SqliteTestDb.cs` を追加。サービス・リポジトリのテストは SQLite インメモリで実クエリを検証する（通知の既読化で使う `ExecuteUpdateAsync` が EF InMemory 非対応、DevNext の Repository は具象クラスでモック不可のため）。PR #4 の `RepositoryBaseTests` は EF InMemory のまま共存させている
  - PR #4 との統合: `ImportValidator` 削除に伴い `ImportValidatorTests` を破棄。LocalUtil・EntityBase・FileAttribute は PR #4 側の `Tests/Common/` のテストを土台に、そちらにないケース（MapPageModelTo・MultiLangStr・Research 分岐・二重拡張子など）だけを追記し、重複ファイルは削除
  - `EntityBase.HttpContextAccessor`（static）はテストから設定しない。並列実行の他テストに影響するため
- セルフ verify: `dotnet build DevNext.slnx` 0 エラー（警告は既存の ASPDEPR003 のみ）/ `dotnet test` 合格 235・失敗 0（net11.0）。テストメソッドは origin/develop の 95 → 198
- 実動確認: agent-browser で admin1 ログイン → 申請一覧で状態「申請中」1 件・「下書き」2 件・「承認済み」0 件・「全て」3 件、タイトル列の昇順・降順の切替、表示件数 20 件への切替（並び順を維持・コンソールエラーなし）、未入力の申請で必須エラー、改ざん値 `Draft,Pending` の送信で絞り込みなし（全件）を確認。未ログインで一覧を開くとログイン画面へ遷移。PR #4 の未確認項目のうち申請一覧の件数切替・並べ替えはこれで確認済み（ページングは 3 件しかなく未確認）。ローカル DB に確認用申請「状態フィルタ確認」を 1 件作成
- 未解決:
  - Samples はテストゼロのまま。各 Sample は独立 Web アプリのため参照方式を決めてから着手する
- 次アクション:
  - Samples のテスト参照方式（Sample ごとのテストプロジェクト等）を決める

---

## 2026-12-03 追記（CommonLibrary コアの書き直しと命名修正 — Claude Code 作成）

- 対象: branch `claude/vigilant-pascal-diyo9x`
- 作成者: Claude Code
- 主題: 初日に移した CommonLibrary コアを、公開 API を保ったまま設計だけを元に書き直した
- 触ってよい範囲: `CommonLibrary/`、`DevNext/Common/`、`BatchSample/`、各 Sample の `Common/`・一覧画面、`Tests/`、関連 docs
- 触ってはいけない範囲: Controller / View の認証まわり（AccountController・ManageController 等は未着手。書き直すかはユーザー判断待ち）
- 完成条件:
  - `IRepository` / `RepositoryBase` / `EntityBase` / `Logger` / `PagerClass` / `AccessLogAttribute` / `FileAttribute` / `BatchService` などの公開シグネチャを変えずに実装を差し替える
  - 既存テストがすべて通り、Repository・LocalUtil・FileAttribute・EntityBase のテストを追加する
- 変更内容:
  - CommonLibrary の Repository / Entity / Common / Attributes / Batch / Extensions を書き直し（`RepositoryBase` のコンストラクタは protected に変更）
  - `FileAttribute` は共通の抽象基底 `UploadFileValidationAttribute` を追加し、サイズ・拡張子の判定をサブクラスに分けた
  - 綴りの修正をリポジトリ全体に適用: `recoedNumber`→`recordNumber`、`InValidFileName`→`InvalidFileName`、`Resarch`→`Research`（JS 含む）、`SetRecoedNumberList`→`SetRecordNumberList`
  - `DevNext/Common/localutil.cs` を `LocalUtil.cs` に改名。各 Sample の LocalUtil は使っているメソッドだけに整理
  - 未使用の `DevNext/Common/Email.cs`・`ImportValidator.cs` を削除。`EnumDefine` から未使用の `ErrorType` などを削除し、DB設計書・詳細設計書の該当節も削除
  - MailSample の `Email` クラスを書き直し、`BatchSample/Program.cs` をトップレベルステートメントに変更
- セルフ verify: .NET 11 SDK を入手できない環境のため、net10.0 に読み替えた作業コピーで `dotnet build DevNext.slnx`（0 エラー）、`dotnet test Tests/Tests.csproj`（106 件すべて成功：既存 86 + 追加 20）
- 実動確認: 未実施（ブラウザでの一覧のページング・ソート・件数切替、MailSample の送信は Windows 環境で確認が必要）
- レビュー観点:
  - 一覧画面の件数切替（`ChangeRecordNum`）と `Research` への改名で JS とサーバの値が一致しているか
  - `RepositoryBase` の `isSaveChanges` 既定値（PhysicalDelete(id) のみ true）が変わっていないか
- 未解決:
  - net11.0 での build/test は未実施
  - Office 版ドキュメントは `/export-docs` で再生成が必要（DB設計書・詳細設計書・CommonLibrary利用ガイド）
- 次アクション:
  - Windows 環境で `dotnet build` / `dotnet test` と一覧画面の動作確認を行う

---

## 2026-05-17 10:55 追記（cross-agent-harness 初期導入 — Codex 作成）

- 対象: current worktree
- 作成者: Codex
- 主題: cross-agent harness の初期導入
- 変更ファイル:
  - `.claude/rules/cross-agent-harness.md`
  - `.claude/rules/project-collaboration-profile.md`
  - `.claude/rules/handoff-protocol.md`
  - `.claude/skills/codex-handoff/SKILL.md`
  - `.claude/skills/cross-review/SKILL.md`
  - `.agents/skills/implement-task/SKILL.md`
  - `CLAUDE_CODE_HANDOFF.md`
- レビュー担当: Claude Code
- 触ってよい範囲: ハーネス文書・ルール・スキルのみ
- 触ってはいけない範囲: アプリ本体、既存未コミット変更
- セルフ verify: ✅ `dotnet build DevNext.slnx` 成功（0 warnings / 0 errors）、✅ `dotnet test .\Tests\Tests.csproj` 成功（61 passed）
- 実動確認: N/A（ドキュメントのみ）
- レビュー観点:
  - project profile が対象プロジェクトの実態に合っているか
  - verify コマンドが正しいか
  - 重大指摘にすべきリスクが profile に入っているか

### 完成条件（スプリントコントラクト）

- Claude Code が Codex へ実装依頼を作れる。
- Codex が handoff から実装・verify・handoff 更新へ進める。
- 反対側エージェントがレビュー結果を同じ handoff に残せる。
- Merge 前にセルフ verify・相互レビュー・重大指摘なし・ユーザー指示の 4 条件を確認できる。

### 次アクション

- Claude Code が project profile と handoff の実運用性をレビューする。

---

## 2026-05-19 追記（Phycock ユーザ関連機能移植 — Codex 作成）

- 対象: `docs/plans/2026-05-19-phycock-user-features-migration.md`
- 作成者: Codex
- 主題: Phycock から DevNext へのユーザー関連機能移植
- 変更ファイル:
  - `DevNext/Controllers/AccountController.cs`
  - `DevNext/Controllers/UserManagementController.cs`
  - `DevNext/Models/UserManagementViewModels.cs`
  - `DevNext/Service/UserManagementService.cs`
  - `DevNext/Views/Shared/_LoginPartial.cshtml`
  - `DevNext/Views/UserManagement/Edit.cshtml`
  - `DevNext/Views/UserManagement/_IndexPartial.cshtml`
  - `DevNext/Views/UserManagement/ResetPassword.cshtml`
  - `Tests/UserManagement/UserManagementServiceTests.cs`
  - `docs/plans/2026-05-19-phycock-user-features-migration.md`
  - `CLAUDE_CODE_HANDOFF.md`
- 実装概要:
  - 管理者によるパスワード再設定画面、Service、Controller アクションを追加。
  - ユーザー削除を物理削除から無効化（9999-12-31 UTC LockoutEnd）へ変更。
  - 一覧に無効バッジを追加し、操作文言を「無効化」へ変更。
  - Login POST をメール検索 + `CheckPasswordSignInAsync` + 明示サインインに変更。
  - ログイン中ヘッダーを Admin/Member 切替のドロップダウンに変更し、未ログイン時の新規登録リンクは維持。
  - UserManagementService のリセット/無効化テストを追加。
- verify 結果:
  - `dotnet build DevNext.slnx`: 未完了。サンドボックスから `C:\Users\harne\AppData\Roaming\NuGet\NuGet.Config` を読めず失敗。
  - `APPDATA=H:\tmp\codex-appdata` 指定後の `dotnet build DevNext.slnx --artifacts-path H:\tmp\devnext-artifacts`: NuGet.org への SSL 認証で失敗（ネットワーク/資格情報制限）。
  - `dotnet build DevNext.slnx --no-restore`: 既存 `obj` 配下への一時ファイル書き込み権限で失敗。
  - `dotnet test .\Tests\Tests.csproj`: build/restore と同じ環境制限のため未完了。
- 実動確認結果:
  - 未実施。ビルド完了前のため開発サーバー起動は行っていない。
- 残リスク:
  - サンドボックス制限によりコンパイル検証と xUnit 実行が未完了。
  - UI は Razor 差分の静的確認のみで、ブラウザ操作確認は未完了。
- 次アクション:
  - 通常権限のローカル環境で `dotnet build DevNext.slnx` と `dotnet test .\Tests\Tests.csproj` を実行し、失敗があれば修正する。
