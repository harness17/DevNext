# DevNext 共同開発ハンドオフ

最終更新: 2026-12-03
対象リポジトリ: `H:/ClaudeCode/DevNext`
status: active

このファイルは Codex と Claude Code の相互ハンドオフ log。書式・更新タイミングは `.claude/rules/handoff-protocol.md`、汎用ハーネスは `.claude/rules/cross-agent-harness.md`、プロジェクト固有 profile は `.claude/rules/project-collaboration-profile.md` を参照。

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
