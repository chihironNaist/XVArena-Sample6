# 引き継ぎ・保守

## 現在の配置

| パス | 責務 |
| --- | --- |
| `Assets/XVArena/Scenes` | マウス・キーボードで起動する単体シーン |
| `Assets/XVArena/Prefabs` | 配置用のStarHarvestRoot.prefab |
| `Assets/XVArena/Scripts` | ゲームロジック、入力、描画、CSV。独立したXVArena.Runtimeアセンブリ |
| `Assets/XVArena/Resources` | ゲーム用シェーダー |
| `Assets/XVArena/Editor` | ゲームだけのメニュー、ロジック検査、エクスポート |
| `Assets/XVArenaIntegration/Scenes` | 既存MREALのMainシーン |
| `Assets/XVArenaIntegration/Scripts` | 頭部追跡追従、ViconInputManager（外部追跡先4つの読み取りと接地高の較正） |
| `Assets/XVArenaIntegration/Editor` | 設備用メニュー、投影出力作成、既存DLL修正ツール |
| `Assets/XVArenaIntegration/Projection` | 設備用RenderTextureの保存先 |
| `Assets/XVArenaIntegration/LegacySandbox` | 旧MyWork。既存MainのPrefab・音声/TCP・評価処理・フォントを維持 |
| `Assets/3DSystems`、`Assets/MREAL XR Plugin for Unity`、`Assets/XR`、`Assets/XRI` | SDKと既存設定。元の場所で維持 |
| `Assets/Scenes/SampleScene.unity` | 元からある汎用シーン。今回のゲームでは使わない |
| `README/Reports` | 作業ごとの変更報告、検証ログ、画像、退避資料 |

ゲームのEditorアセンブリはゲームRuntimeだけを参照します。
ゲームからIntegrationやAssembly-CSharpを参照させないでください。
RuntimeのURP参照は描画のための依存で、設備SDKへの依存ではありません。

## タイトル・開始判定・歩行表示

`ArenaEntrance` が各プレイヤーの待機時間とカウントダウンを管理します。待機中は `ArenaSimulation` のプレビューで足の位置だけを更新し、開始時に Reset してゲームの時刻と CSV をそろえます。タイトルとプレイは同じシーン内で切り替えます。

`ArenaFloorArt` がタイトル文字、流れ星、開始位置、カウントダウン、歩行時のリングを一つの動的メッシュに描画します。床カメラで撮るため `Resources/XVArenaLight.shader` が必要です。歩行判定は `WalkEmitter` が靴ごとに行います。設備連携や外部フォントへの依存はありません。

## デバッグ画面の保守

`ArenaPrototype` が F3 と描画の可否を管理し、`ArenaDebugOverlay` が Game ビュー上に診断パネルを描きます。ジャンプ判定は `FootTracker`、攻撃可否は `ArenaSimulation` の記録を参照します。描画時に足の入力や攻撃の判定を再実行しません。

`ArenaDebugOverlay.Edit` はマウスイベントでも呼び、描画は Repaint に限定します。`JumpTuning` は両足判定と Inspector が共有する `JumpSettings` の値を直接更新します。実際に設定が変わったときだけ、両方の `FootTracker.SettingsChanged()` で接地マスを保持したままジャンプ判定を解除します。

保存は `Application.persistentDataPath/StarHarvest/jump-settings-v1.json` の1件。Play 開始時だけ自動読込します。R や C のたびにファイルを読み直すと未保存の調整が失われるため、ラウンド開始処理と分離しています。設定の単位は画面が cm・ms、ファイルが m・秒です。

設備側の `ViconInputManager` は通常の読み取り時に各靴の有効性と更新からの経過時間を保存します。表示は `ArenaFootSource.GetReading` を介してその値を参照します。描画側で `Transform.hasChanged` を消費すると追跡が途切れるため、読み取りは設備側に集約します。インデックスは P1 左・右、P2 左・右の順です。

## 今回維持したもの

- 既存の `.meta` とGUID。RuntimeフォルダのGUIDもScriptsへ引き継ぎ。
- 旧Mainシーン、旧MyWork、頭部追跡処理、DLL修正ツールのファイル内容。
- DLL本体とHapticPlugin.csの修正内容。
- Packages、ProjectSettings、MREAL/OpenXRの設定。
- 作業開始時に存在した未追跡ファイル。git reset/clean、コミット、pushはしていない。
- Sample6_Templateは操作対象にしていない。

## 現在のゲーム動作

踏みつけ直後に隣接4マスに赤いひびが広がり、中心を残して1秒後に割れて消えます。
通常の青系マスと太い境界線を維持。割れた後はマス表示を残さず、5秒後に復元します。
11/30に亀裂の成長と、破壊時に4つの破片がマス内で縮んで消える演出を追加しました。
最大2回分・10秒ごとに1回復、危険なマスでは所持結晶半減（端数切り捨て）・2秒間無敵です。
現行ルールは [SPECIFICATION.md](SPECIFICATION.md)、検証は
[亀裂演出の報告](Reports/2026-11-30_cracks/REPORT.md) を参照してください。
以前の報告にある自マス破壊・1点減点・同時使用1回の説明は旧仕様です。
2026-12-14に両足ジャンプの判定を追加。PC・模擬足・VICONの選択は [操作方法](OPERATIONS.md)、確認範囲は [足入力の報告](Reports/2026-12-14_feet/REPORT.md) を参照。
外部でコードを編集した後、Unityに反映されない場合は `Assets > Refresh` を実行し、コンパイル完了を待ちます。

## 次回作業

1. gitの差分とUnityの接続先を確認。
2. ゲーム変更はXVArena、設備変更はXVArenaIntegrationへ追加。
3. アセット移動は.metaとセットで行い、文字列パスも更新。
4. 単体シーンのコンパイル・Playを確認し、できれば設備用シーンも確認。
5. 現行文書を更新し、各回の結果をReportsに追加。未実施の検査は未検証と記録。

元に戻す必要がある場合は `Reports/2026-11-17_01_structure/before_changed_assets.zip` と
同フォルダの変更一覧を参照してください。変更後の作業を失わないよう、一括上書きせず差分を確認します。
