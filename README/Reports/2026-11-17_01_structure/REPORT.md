# Sample6 構成整理 / 2026-11-17

> 追記（同日15時台）: Sample6起動後にUnity画面から検証を再開し、実Play・マウス/キーボード操作が通りました。
> 最新結果は [Play検証報告](../2026-11-17_152118_984_play/REPORT.md) を参照してください。
> 以下は整理直後の記録です。CLIによる検証は実行環境の通信制限により未完了です。

## 結果

ファイル整理、移植用Prefab、単体シーン、文書の整理を完了。
Unity CLIによるエディタ起動は利用規約ダイアログで停止したため、Unity内コンパイル・Play検証は未完了。
確認できたC#コンパイルは、Unity付属コンパイラで実ライブラリを参照したオフライン検査です。

## 作業開始時

- 作業フォルダ: `C:\MRTest\Sample6`。gitブランチ: `main`。
- git追跡ファイルに変更はなく、`.vsconfig`、`Assets/XVArena.meta`、`Assets/XVArena/`、
  `UpgradeLog.htm`、元のゲームZIPが未追跡だった。削除・破棄せず保持。
- `unity status --json`: `STATUS_NO_INSTANCES`。到達できる接続先なし。
- `unity command --port 7800 ...`: `EDITOR_NOT_RUNNING`。
- 画面のウィンドウ一覧にもUnityエディタはなかった。
- 元ファイルのハッシュを `before_inventory.json` に保存。
  移動・変更対象の元データを `before_changed_assets.zip` に退避。

## 変更

| 項目 | 内容 |
| --- | --- |
| ゲーム | `Assets/XVArena/Runtime` を `.meta` ごと `Scripts` に移動 |
| 配置Prefab | `Prefabs/StarHarvestRoot.prefab` を追加。旧単体シーンの設定を引き継ぎ |
| 単体シーン | `Scenes/StarHarvest.unity` のGUIDを保ち、上のPrefabを参照する構成へ変更 |
| 設備シーン | `Assets/Scenes/Main.unity` を `Assets/XVArenaIntegration/Scenes/Main.unity` に移動 |
| 既存設備関連 | 旧MyWorkを `Integration/LegacySandbox`、頭部追従を `Integration/Scripts`、DLL修正ツールを `Integration/Editor` に移動 |
| メニュー | 投影用RenderTexture作成をIntegrationへ分離。ゲーム側にPrefab配置・ゲームだけのPackage出力を用意 |
| アセンブリ | `XVArena.Runtime` と `XVArena.Editor` を追加。ゲーム側から設備側を参照しない |
| Play検査 | `XV Arena > Run Play Checks` を追加。Play開始後に手動/CLIから起動する。今回は未実行 |
| 文書 | 最新仕様・操作・移植・引き継ぎをREADME直下へ。旧文書は前回Reportsへ.metaとともに退避 |

設備用RenderTextureを作る処理は移動しただけで、プロジェクタへの送出やVICON処理は追加していない。
既存MainにゲームPrefabを自動追加していない。単体ゲームと設備環境を独立して確認できる構成とした。
URPへの描画依存はゲームに残る。移植先はUnity 6 + URP + 旧Input/Bothが条件。

全ファイルの移動・編集・追加は [CHANGED_FILES.md](CHANGED_FILES.md) を参照。

## 検証結果

| 検査 | 結果 |
| --- | --- |
| 既存ロジック・CSVチェック | PASS、105 assertions。移動・得点・早すぎない破壊・復元・リセット等 |
| ゲームRuntimeを単独コンパイル | PASS |
| ゲームEditorをRuntime参照だけでコンパイル | PASS。設備側クラスは参照に渡していない |
| IntegrationのEditor/頭部追跡をコンパイル | PASS |
| 既存.meta | 移動先/旧文書退避先で全ファイルの元バイト列を維持 |
| ゲームScene/PrefabのGUID参照 | すべてAssets/XVArena内で解決 |
| 古いコード・アセット内パス | 移動前パスの残存なし。履歴文書は元の記述を保持 |
| 既存設備シーン・LegacySandbox・DLL修正ツール | 移動前後の内容ハッシュ一致 |
| SDK、DLL本体、HapticPlugin.cs、Packages、ProjectSettings | 内容ハッシュ一致 |
| その他既存ファイル | 意図したゲーム側3ファイル以外は移動後も内容一致 |
| git diff --check | PASS |
| Sample6_Template | 操作対象外。変更・移動・削除していない |

ログ: [core_checks.txt](core_checks.txt)、[offline_compilation.txt](offline_compilation.txt)、
[structure_validation.json](structure_validation.json)、[git_before.txt](git_before.txt)、[git_after.txt](git_after.txt)。

## Unity CLIで止まった箇所

実行コマンド:

```powershell
unity open C:\MRTest\Sample6 --editor-path "C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe" --until-ready --timeout 30 --json
```

CLIが報告した内容:

- projectPath: `C:\MRTest\Sample6`
- editorVersion: `6000.3.11f1`
- launchedPid: `7044`
- outcome: `dialog`
- title: `Unity Editor Software Terms`
- error: `OPEN_BLOCKED_BY_DIALOG_SOFTWARE_TERMS`
- 「未サインインのためアカウントなしで起動」の警告もあり。

利用規約への同意を自動実行していない。
その後もCLI statusは接続先なし、ユーザー画面のウィンドウ一覧にUnityは表示されなかった。
通常のUnity Hubから本人がSample6を開き、規約/ライセンス画面があれば内容を確認して対応する必要がある。

## 未検証

- Unityエディタによる新しいasmdef・Prefab・シーンの実インポート。
- シェーダーのGPUコンパイルとGameビュー表示。
- Play中の移動・得点・1秒後の破壊・リセット。オフラインロジック検査とは区別する。
- 新規Play検査メニューのエディタ内実行、実マウス/キーボード入力。
- 実機MREAL/OpenXR、ハプティクス、プロジェクタ、別PCへのインポート。
- VICON・両足判定・時刻同期は今回の対象外。

今回は実ゲーム画面を撮影できていないため、画像ファイルは作成していない。
Play検査を実行すると新しい `README/Reports/<日時>_play/` に結果と生成できた画像を保存する。
画像が生成されなかった場合も結果ファイルに明記する。

## 再開手順

1. Unity HubからSample6を6000.3.11f1で開き、規約等に本人が対応。
2. `unity status` でSample6がreadyになることを確認。
3. `XV Arena > Open Prototype Scene` で単体シーンを開いてPlay。
4. `XV Arena > Run Play Checks` を実行し、新規ReportsのPASS/FAILを確認。
   CLIからの呼出し方法は `README/OPERATIONS.md` に記載。
5. マウス・キーボードの操作も確認し、結果を新規Reportsへ追記。

今回コミット・pushは行っていない。
