# ShellInterop.JumpList 利用ガイド（日本語）

対応する英語文書: [../JUMPLIST-PACKAGE-README.md](../JUMPLIST-PACKAGE-README.md)（パッケージ用 README）と、ルートの [README.md](../../README.md)。
この文書は同じ内容を日本語で読めるようにしたもので、新しい仕様や保証を加えるものではありません。食い違いがあれば、英語版・ソース・README の Verification status を確認してください。
基本的な使い方（Avalonia のサンプル、終了処理）は [../USAGE-AVALONIA.md](../USAGE-AVALONIA.md) にあります。

`ShellInterop.JumpList` は Windows 専用（`net10.0-windows`）のジャンプリスト公開ライブラリで、`ShellInterop.Core` に依存します。分割版（0.2.0-preview.1）は 2026-11-15 に NuGet.org で公開済みです。0.2.0-preview.2 も公開済みです（`ShellInterop.Core` の最小バージョン `0.2.0-preview.2` に依存）。0.2.0-preview.3 も公開済みです（2026-12-01 JST、Core の最小バージョン `0.2.0-preview.2` への依存は維持）。0.2.0-preview.4 も公開済みです（2026-12-02 JST、Core の最小バージョン `0.2.0-preview.2` への依存は維持）。0.2.0-preview.5 も公開済みです（2026-12-03 JST、Core の最小バージョン `0.2.0-preview.2` への依存は維持。件数制限の定数の削除を含む破壊的変更あり）。古い Core 0.1.0-preview.1 は NuGet.org では公開しておらず、置き換えて使ってはいけません。名前空間は `ShellInterop.Core.JumpLists` のままですが、バイナリ互換は保証しません。

## 1. できること・できないこと

- 実装済み: Tasks、区切り線、1 つ以上のカスタムカテゴリ（削除済み宛先の追跡付き）、適用・削除の結果、公開側の安全な終了。
- 未実装: Recent / Frequent、UI、設定画面、アプリ固有の IPC、更新サービス、インストーラー、タスクバーのピン管理。

## 2. 区切り線を含む Tasks

従来の `new JumpListDefinition(appId, tasks)` はそのまま使えます。タスクと区切り線を混ぜるには `FromEntries` を使います。

```csharp
var definition = JumpListDefinition.FromEntries(appId,
[
    JumpListEntry.ForTask(firstTask),
    JumpListEntry.Separator(),
    JumpListEntry.ForTask(secondTask),
]);
await publisher.ApplyAsync(definition);
```

- `Entries` が順序付きの正式な入力で、`Tasks` はタスクだけを取り出した見え方です。入力はコピーされます。
- このファクトリを使った場合、エラーの `TaskIndex` はエントリ位置（0 始まり）を指します。従来のタスクだけの呼び出しでは、これまでのインデックスのままです。
- `RequestedTaskCount` には区切り線は含まれません。公開済みの `0.2.0-preview.4` は Tasks が 100 件を超えると拒否しますが、公開済みの `0.2.0-preview.5` ではライブラリ独自の件数制限はありません（下記「破壊的変更」）。
- Tasks が空の場合は従来どおりの動作です。区切り線だけの入力は Shell にそのまま渡されます。
- ライブラリは先頭・末尾・連続する区切り線を正規化しません。Windows が先頭・末尾を無視し、連続する区切り線の一方を抑止します。
- `BeginList` の最小スロット数は、区切り線とヘッダーの合計が 4 件までなら数に含まれません。それを超えると、表示される宛先に影響することがあります。ライブラリはその数に合わせた切り詰めをしません。
- 実 Shell: `TasksFallback` のブロック内の区切り線は、このライブラリで期待どおり表示されました（SHELL-JL-07、Windows 11）。このライブラリの公開 API を呼ぶスタンドアロンのテストアプリでも、区切り線の表示を確認しました（SHELL-JL-02）。それ以外の配置は未検証です。

## 3. カスタムカテゴリと削除済み宛先の追跡

**実 Shell での状態。** 以下の動作はフェイクテストで確認しています。実 Shell では、単一カテゴリ（SHELL-JL-05）、複数カテゴリ・削除済み宛先の追跡・プライバシー設定による `E_ACCESSDENIED` のフォールバック（SHELL-JL-07、条件付き PASS）を確認しました。SHELL-JL-08（条件付き PASS）では、Explorer 再起動後の削除済み宛先と、トランザクション中にプライバシー設定を切り替えて起こした後続カテゴリの `E_ACCESSDENIED` を確認しました。未検証: 後続カテゴリで自然に起きる `E_ACCESSDENIED`、空 Tasks によるクリア、OS 再起動、他の Windows ビルド。フェイクテストの結果は実 Shell の結果ではありません。

登録の成功は、Shell がすべての宛先を表示することを意味しません。Shell は表示件数を制限し、`JumpListItems_Maximum` レジストリ値がその件数を変えます。重要な宛先は最初のカテゴリに置いてください。観測された動作とその限界は、[README.ja.md](../../README.ja.md) の「JumpList の既知の表示制限」を参照してください。

`CommitList` は、Tasks だけの Apply でも Shell の削除済み宛先リストを破棄します。ユーザーの「このリストから削除」が黙って失われないよう、`JumpListDefinition.FromEntries(appId, entries, category, tracking)` を使います。

- `JumpRemovedDestinationTracking`（オプトイン。カテゴリとは独立）: `ExcludedDestinationKeys` と `MatchOnly`（認識はするが表示しない識別情報。非表示のグループや過去に登録した項目など）。追跡を有効にすると、カテゴリの有無にかかわらず Apply のたびに削除済みリストを読みます。
- `JumpCategoryDefinition`: `Name`、`Destinations`（`JumpDestinationDefinition`: 安定した `Key` とリンク）、任意の `TasksFallback`。**追跡のないカテゴリは検証エラー（`Tracking.Required`）です。** 一度でもカテゴリを使ったら、以降の Tasks だけの Apply でも追跡（空のカテゴリまたは `MatchOnly`）を渡し続けないと、削除が気づかれずに消費されます。
- 照合に使うのは Arguments（Ordinal）とパス（OrdinalIgnoreCase）だけで、表示名や順序は使いません。Arguments と Key は、宛先と `MatchOnly` の間で一意でなければなりません。Arguments が一致してパスが違うリンクは `Ambiguous`（Apply を止める）ですが、定義が `PathPolicy = AllowArgumentsOnly` を指定した場合は例外です。これは、Arguments がアプリ固有の安定した識別子であると呼び出し側が保証する指定です。ライブラリは引数の形式を固定していません。
- `RemovedDestinations` の分類: `Matched`、`Foreign` / `ForeignItem`（報告するが止めない）、`Unreadable` / `Ambiguous`（止める）。何にも一致しない読み取り可能なリンクは `Foreign` になるので、保護したい過去の項目は `MatchOnly` に登録します。

流れ（「検出 → 中断 → 呼び出し側が保存 → 再適用」）:

1. `Matched` の削除があり、それが `ExcludedDestinationKeys` にない場合、ライブラリは `AbortList` を呼んで `RemovedDestinationsPending` を返します。**何もコミットされません**（`ShellState = Unchanged`、`Succeeded = false`、`Error = null`）。Pending は成功ではありません。
2. **キーの保存は呼び出し側の責任です**（ライブラリは何も保存しません）。`AlreadyExcluded == false` の `Matched` のキーをすべて保存し、そのあとでだけ `ExcludedDestinationKeys` に追加します。保存していないキーを渡してはいけません。
3. 保存したら **もう一度 Apply** します。除外した宛先は二度と追加されません。
4. `RemovedDestinationUnidentifiable`: 要素が読めない・曖昧だった（または一覧を読めなかった）場合。中断し、何もコミットせず、削除済みリストは保持されます。

`AppendCategory` では、`E_ACCESSDENIED`（プライバシー設定やポリシー）だけが許容されます。`TasksFallback` がなければそのカテゴリは省略され（`CategorySkipped`）、あれば呼び出し側が明示した静的なエントリが Tasks に追加されます（`TasksFallback`）。宛先を自動で変換することはなく、キー付きのフォールバック項目（`JumpListEntry.ForKeyedTask`）は除外中なら落とされ、通常のタスクや他のフォールバックと同じコマンド（パスと引数）の項目もライブラリ側では拒否されず（Windows Shell の全バージョンでの重複表示は保証しません。宛先の重複やキー、削除履歴に関する別の検証は維持されます）、ブロック内の区切り線は整理・統合されます（通常のタスクの後に区切り線が 1 つ入ります）。フォールバックに履歴由来の項目を入れないでください。Windows のプライバシー設定を変更することはありません。それ以外の HRESULT の失敗は中断します（`CategoryAppendFailed`）。Apply のたびに `AppendCategory` をやり直します。

結果のフィールド: `EffectiveDisplayMode`（成功時のみ設定。`TasksOnly`、`CategoryAndTasks`、`CategoryEmpty`、`TasksFallback`、`CategorySkipped`）、`FallbackReason`、`RemovedDestinations`。これらは COM の結果を表すもので、Explorer が何を表示しているかではありません。

### 完全代替 Tasks 列と実効 Tasks 列（0.2.0-preview.3 で追加・公開済み。0.2.0-preview.2 には含まれません）

`JumpListDefinition.PrivacyFallbackEntries` / `WithPrivacyFallbackEntries(entries)` は、`AppendCategory` が `E_ACCESSDENIED` になったときだけ使う、Tasks 全体の順序付き完全代替列です。`JumpListApplyResult.CommittedTasks` はライブラリが Commit した Tasks を返します。いずれも追加のみで、既存シグネチャ・enum 値・未指定時の動作は変わりません。

- `null`（既定）= 未指定: 従来のフォールバック（通常 `Entries` → 各カテゴリの `TasksFallback`）。
- 非空 = 指定済み: この列だけを発行します。通常 `Entries` とカテゴリの `TasksFallback` は追加されません。カテゴリの `TasksFallback` との併用は検証エラー（`FullFallback.CategoryFallbackConflict`）です。
- 空 = 明示的な空: Tasks を作らず `CommitList` は実行し、Tasks を空にします（`CategorySkipped`）。未指定扱いにはならず、通常項目も復活しません。
- 通常発行（拒否なし）では一切使われず、COM 呼び出しも変わりません。
- 最初のカテゴリ拒否: 現行セッションをそのまま使います（`AbortList`・再 `BeginList`・Retry planner 呼び出しなし）。後続カテゴリ拒否: `AbortList` 成功を確認してから再 `BeginList`、削除履歴を再取得・再照合し、planner を `PrivacyFallbackRetry` で呼びます。カテゴリは再発行せず、中間 Commit もしません。
- 再計画: その session で採用された定義が決めます。Retry planner が `PrivacyFallbackEntries` なしの定義を返した場合は従来動作（初回計画の列は使い回しません）。`ApplyAsync` では定義自身の値を使います。
- 除外・区切り線: 除外済み Key のキー付き項目（完全代替列にだけ存在する Key も）を除き、先頭・末尾・連続の区切り線を取り除きます。順序は維持し、自動区切り線・見出しは追加しません（`AutoSeparateTasksFallback` は適用外）。
- `CommittedTasks`: `Status == Success`（`CommitList` 成功）のときだけ非 null。計画・除外・正規化・代替後に `AddUserTasks` へ渡した列（区切り線を含む）。非 null で空 = Tasks なしで Commit 成功。`null` = 確定不能（失敗・結果不明・保留・キャンセル）。変更されないスナップショットです。ライブラリが Commit した内容であり、Explorer の実表示の証明ではありません（`VisuallyConfirmed` は常に `false`）。Commit 失敗・結果不明後に再発行や追加 Commit は行いません。

**実 Shell での観測（Windows 11、このソースの開発版。nupkg そのものではなく、pack したパッケージでの実 Shell 確認は未実施）:**

- 実 Shell で確認済み: 2 カテゴリ＋Tasks の通常発行、最初の `AppendCategory` での実 `E_ACCESSDENIED` と同一セッションでの完全代替、通常・代替とも末尾の共通コマンド、削除済み項目の除外と区切り線の正規化、通常発行への復帰（代表項目の起動）、従来フォールバック（`PrivacyFallbackEntries == null`）。これらの実行では `CommittedTasks` と Explorer の表示が一致しましたが、観測であり保証ではありません。
- **実 Shell 未検証:** 後続カテゴリの拒否（`AbortList`・再 `BeginList`・`PrivacyFallbackRetry` の経路）。Fake テストのみで確認しています。
- **空の代替列:** `AddUserTasks` を呼ばずに `CommitList` が成功し、`CommittedTasks` は非 null で `Count == 0`。アプリ定義の Tasks は Explorer から消え、OS 標準項目は残りました。`Display` は `CategorySkipped` で、現行実装（`E_ACCESSDENIED` 後にカテゴリを省略）と整合します。観測された動作であり、将来の値を固定するものではありません。
- **削除追跡:** プライバシー制限中、この環境では `ReadRemoved` は 0 件でした。削除済み項目が代替列から除外されたのは、アプリが制限**前**に取得して永続化した除外キーによるものです。制限中に OS が削除履歴を返すとは仮定せず、既存の削除追跡・保存の契約を維持してください。`BeginListSlots = 10` で区切り線を含む 12 エントリが表示されましたが、観測であり Tasks の一般的な表示上限ではありません。

**互換性の注意:** 公開済み `0.2.0-preview.2` と比べ、既存の公開シグネチャの削除・変更はありません。ただし `JumpListApplyResult` は `record`（コンパイラ生成メンバー）のため、`CommittedTasks` も値等価性・`GetHashCode`・`ToString` の対象に加わります（他のコレクションと同様、リスト要素は参照で比較されます）。API の追加互換性と、既存の結果型の振る舞いが完全に不変であることは別です。

### 確定済み Tasks を通常 Entries として再発行する（0.2.0-preview.4 で追加・公開済み。0.2.0-preview.3 には含まれません）

**`0.2.0-preview.4` 以降のパッケージに含まれます（2026-12-02 JST に NuGet.org で公開済み）。`0.2.0-preview.3` には含まれません。** `JumpListDefinition.ApplyTaskEntryExclusion`（既定 `false`）と `WithTaskEntryExclusion(bool)` は追加のみの変更です。

- **既定 `false`** は `0.2.0-preview.3` と同じ動作です。通常 `Entries` は指定どおりに発行され、Key は保持（`CommittedTasks` にも含む）されますが除外には使われず、区切り線も変更しません。
- **`true`** は、実際に発行対象となった通常 Entries に、完全代替列と同じ 2 処理を適用します。`ForKeyedTask` の Key が `ExcludedDestinationKeys` にある項目を除き、先頭・末尾・連続の区切り線を取り除きます。Key なしの項目は除外されず、順序と起動属性は維持されます。除外 Key が空（または tracking なし）なら区切り線の正規化だけです。入力検証は緩和しません。
- **適用範囲:** Tasks のみの発行、カテゴリ正常発行時の通常 Tasks、従来のカテゴリ別 `TasksFallback` の通常 Tasks 部分。選択された `PrivacyFallbackEntries` は、このフラグに関係なく従来どおり（常に除外・正規化）で、通常 Entries は混ざりません。planner が返す定義が、その session のフラグを決めます（`Initial` と `PrivacyFallbackRetry` は独立）。
- **Key はアプリ側が持つ論理識別子**で、Shell には保存されません。このオプションは通常 Tasks の削除追跡を**追加しません**。Windows が Tasks の削除を返すとは限らず、削除一覧の照合は従来どおりカテゴリ宛先と `MatchOnly` だけです（`RemovedDestinationsPending` の契約も同じで、保存してから再 Apply、Pending 中は Commit しません）。`ExcludedDestinationKeys` の永続管理は利用側の責務です。
- **全除外:** `AddUserTasks` なしで Commit し、`CommittedTasks` は非 null の空列になります。
- `CommittedTasks` はライブラリが Commit した列で、Explorer の実表示は保証しません（`VisuallyConfirmed` は常に `false`）。
- **検証範囲:** Release の自動テスト 286 件が成功しています。ソースの開発ビルド（nupkg ではありません）で、実 Shell 上の次を確認しました: 完全代替列、保存と再起動後の復旧、保存済み除外 Key と区切り線の正規化、全除外時の空列 Commit、フラグ `false` での従来動作の維持、実 Windows の削除情報による `MatchOnly` / `RemovedDestinationsPending`。後続カテゴリの拒否と Retry（G07）は実 Shell では未検証（Fake テストのみ）、`AddUserTasks` の入力は件数のみ独立に実測し、nupkg を使った実 Shell 検証は行っていません。通常 Tasks の削除を Windows が返すとは保証しません。

最小の流れ（C# の例は英語版 `docs/JUMPLIST-PACKAGE-README.md` を参照）: ① 完全代替の発行に成功 → ② `CommittedTasks` を取得 → ③ アプリが保存・読み戻し → ④ `ForTask` / `ForKeyedTask` / `Separator` でカテゴリなしの通常 Entries を再構築 → ⑤ `WithTaskEntryExclusion(true)` → ⑥ 保存済み除外 Key と必要な `MatchOnly` を tracking に設定 → ⑦ `ApplyAsync` または `ApplyPlannedAsync` → ⑧ Pending なら Matched の Key を永続化して再 Apply → ⑨ 成功時の `CommittedTasks` を取得。

`JumpListEntry` は API の入力モデルで、永続化用の形式ではありません。アプリのデータは別に保存し、ファクトリで再構築してください。

### 破壊的変更: 件数制限の撤廃（0.2.0-preview.5 で実施・公開済み。0.2.0-preview.4 には含まれません）

`0.2.0-preview.5` は 2026-12-03 JST に NuGet.org で公開済みで、GitHub Prerelease は `jumplist/v0.2.0-preview.5` です。

破壊的変更: 旧件数制限の定数 `ShellInterop.Core.JumpLists.JumpListValidator.MaxTasks`、`MaxDestinations`、`MaxMatchOnly`（いずれも `public const int`）を、ライブラリ独自の件数制限とともに削除しました。代替の定数・オプションはありません。これらの定数を参照しているコードは、ソースの修正と、ライブラリ独自の件数制限を前提にした旧来の想定の見直しが必要です。`const` だったため、`0.2.0-preview.4` に対してコンパイルしたコードには旧値が埋め込まれている可能性があり、再コンパイルが必要です。

項目を受け付けるか、何を表示するかは引き続き Windows Shell の責務です。この変更は無制限の登録・表示を保証せず、Shell が受け付ける最大件数は調査していません。`BeginListSlots` は登録上限ではありません。検証コード `Tasks.TooMany`、`Category.TooMany`、`Tracking.TooManyMatchOnly` は返らなくなりました。文字列長などその他の入力検証は従来どおりです。何を表示するかの計画・項目の選択は利用側の責務です。フェイク Shell による自動テストのみで、公式 nupkg を含め実 Shell では確認していません（設計判断 SHELL-DD-001）。

## 0.2.0-preview.2 での変更（公開済み）

公開済みの 0.2.0-preview.1 との差分:

- **BeginList スロット対応の計画。** `ApplyPlannedAsync` と `JumpListPlanner` / `JumpListPlanContext`（`BeginListSlots`、`Phase`: `Initial` / `PrivacyFallbackRetry`）。planner が例外を投げた、null や使えない定義を返した場合は何もコミットせず `JumpListApplyStatus.PlanFailed`（失敗フェーズ `JumpListFailurePhase.PlanGeneration`）になります。
- **フォールバック用の自動セパレーターの制御。** `JumpListDefinition.AutoSeparateTasksFallback`（既定 `true`）と `WithAutoSeparateTasksFallback(bool)`。`false` にすると、固定 Tasks と `TasksFallback` ブロックの間、およびフォールバックブロック間にライブラリが自動で入れる区切り線をなくします。`Entries` やフォールバックリストに呼び出し側が明示した区切り線は、常に維持されます。
- **フォールバックタスクの同一コマンド重複拒否の撤去。** 通常の Task や別のフォールバックタスクとパス・引数が同じ `TasksFallback` タスクは、0.2.0-preview.1 では検証エラー（`Fallback.Invalid`）でしたが、許容されます。検証を通ることと、Explorer で同一コマンドがどう表示されるかは別で、実際の表示は保証されません。
- **リリースビルドのパス正規化。** DLL の CodeView の PDB パスにローカル絶対パスが含まれなくなります（リポジトリの `scripts/Pack-Release.ps1`）。

注意事項:

- `BeginListSlots` は Shell が `BeginList` で返す値で、Explorer の実際の表示件数を保証しません。
- planner は COM セッションが開いている間、専用 STA 上で同期実行されます。軽く保ち、同じ publisher を呼ばないでください。
- 再度 BeginList が呼ばれた場合（プライバシー設定によるフォールバック再試行）、planner も再度呼ばれ、新しいセッションの情報で再計画します。
- `AutoSeparateTasksFallback` の既定値は `true` です。`false` でも明示した区切り線は維持されます。

### 互換性（0.2.0-preview.1 から 0.2.0-preview.2）

プレビュー版であり、完全な後方互換性は保証しません。

- `ApplyAsync` は維持され、利用契約も変わりません。
- 公開済みの `JumpListApplyStatus` の整数値は明示的に固定され、変更されません。`PlanFailed` は新しい値（14）で末尾に追加されます。`JumpListFailurePhase.PlanGeneration` も既存メンバーの後に追加されます。
- `IJumpListPublisher` に `ApplyPlannedAsync` が追加されました。外部の実装やテスト用モックは再実装が必要で、0.2.0-preview.1 向けにコンパイルしてこのインターフェースを実装しているバイナリは再ビルドが必要です。互換用のインターフェースや既定実装は提供しません。
- 以前は拒否されていたフォールバックの同一コマンドが許容されます。

## 4. アイコン指定（SetIconLocation）

ライブラリは各タスクのアイコンを `IShellLink::SetIconLocation`（`IconResourcePath` / `IconResourceIndex`）で設定します。成功 HRESULT は「API が指定を受け付けた」ことだけを意味し、リソースの実在、インデックスの正しさ、意図したアイコンの表示は保証しません（検証では、存在しないパスや空文字でも `SetIconLocation` が `S_OK` を返しました）。失敗 HRESULT が返った場合、現行実装は当該リンクの生成を中断します。`ApplyAsync` は通常 `TaskCreationFailed`、`FailurePhase = CreateTask`、HRESULT を返し、`AbortList` で更新を中止します。ライブラリは、アイコン未指定での発行、リンクの作り直し、代替アイコンの自動選択をしません。失敗した COM オブジェクトを使い続けて安全だという根拠は確認しておらず、これは現行版の設計上の制約です。アイコンリソースの選択、取得失敗時の代替、適用結果の確認は呼び出し側の責任です。既定（`RequireExistingFiles = true`）では、空または存在しない `IconResourcePath` は COM 呼び出しの前に拒否されます。詳細は [README.ja.md](../../README.ja.md) の「アイコン指定（SetIconLocation）の保証範囲と責任」を参照してください。

## 5. 利用者側の責任（まとめ）

- AUMID を最初のウィンドウ生成前に設定する。実際のジャンプリストに書き込むため、いつ・どの AUMID に対して書くかを管理する。開発用には別の AUMID を使う。
- 削除済み宛先のキーを保存してから、除外リストに加えて再適用する。
- アプリ終了前に `ShutdownAsync` の完了（`Completed == true`）を待つ。
- `Succeeded` と画面表示を同一視しない。表示件数の制限を考慮して、重要な宛先を先頭のカテゴリに置く。
- 適切なアイコンリソースを選び、取得できない場合の代替と、失敗結果への対応を決める。`SetIconLocation` の成功を、アイコンが表示される保証とみなさない（4 章）。
