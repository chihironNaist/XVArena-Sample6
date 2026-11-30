# 48マスのプレイエリアへの調整 / 2026-11-17

## 結果

Sample6の標準盤面を横6×縦8＝48マス、幅6m×奥行8mに変更しました。
1マス1m、結晶6個、90秒、踏みつけ後1秒で破壊・5秒後に復元を維持しています。
18×22＝396マスへの拡大案を取り下げ、2人用の試遊設定としてマス数を絞りました。
変更前の実ファイルは8×8＝64マスで、396マスへの変更はまだ適用されていませんでした。
この広さの遊びやすさは実地試遊で調整します。

提示された有効床面18m×22mの中央へ配置する想定です。Unity内の盤面中心は原点のままです。
床面実寸への位置合わせ、6台の投影分割・補正は未実施です。

## 確認結果

Unity 6000.3.11f1 / C:\MRTest\Sample6、16:09〜16:11（日本時間）に確認しました。

| 項目 | 結果 |
| --- | --- |
| インポート・コンパイル | Editorで再読み込み・Play開始成功。今回のEditor.log区間にC#コンパイルエラーなし |
| 盤面表示 | 横6列×縦8行、結晶6個、HUDの「6 x 8 CELLS / 6 x 8 m」を確認 |
| Core Checks | PASS：89 assertions。元の105との差16件は、盤面全マスのシード再現性検査が64→48回になったため |
| Play Checks | 移動・得点・破壊待ち・赤色描画設定・リセットがPASS |
| 破壊待ち | 1.001367秒。CPU上の状態変更時刻であり、実投影の発光時刻ではない |
| マウス | 結晶を左クリックし、P1がC0_R0→C2_R2へ移動して1点取得 |
| P1キー | DでC2_R2→C3_R2へ移動。Space入力による踏みつけ要求も確認 |
| P2キー | 下矢印でC5_R7→C5_R6、結晶取得で1点。右Ctrlで踏みつけ、約1秒後の破壊と残留減点を確認 |
| Rキー | 両者0点・初期位置・残り90秒へリセット |
| 保持対象 | 設備・DLL・Packages・ProjectSettings・既存.metaの計391ファイルについて変更前後のSHA-256一致 |
| git | git diff --check成功。既存の変更・未追跡ファイルを保持。コミット・pushなし |

最終状態はPlay停止、StarHarvestシーンを開いた状態です。
今回のキー確認は代表入力であり、全キー同時押しや2人の実プレイヤーによる試遊は行っていません。

自動検査の詳細：[PLAY_RESULT.md](PLAY_RESULT.md)。
保存画像：[得点](01_movement_score.png) / [破壊](02_break.png) / [48マスの全景](03_reset.png)。
実操作の記録：[manual_events.csv](manual_events.csv)。
ログ抜粋：[editor_validation_excerpt.txt](editor_validation_excerpt.txt)。
保持確認：[preservation_check.json](preservation_check.json)。

## 変更ファイル

- Assets/XVArena/Prefabs/StarHarvestRoot.prefab：columnsを8→6。
- Assets/XVArena/Scripts/ArenaPrototype.cs：初期columnsを6へ変更し、HUDに現在のマス数・寸法を表示。
- Assets/XVArena/Scripts/ArenaSimulation.cs：標準ルールのColumnsを6へ統一。
- Assets/XVArena/Editor/ArenaCoreChecks.cs：8×8固定の検査を実際の盤面サイズ・開始位置に追従させる。
- README/SPECIFICATION.md：48マスの仕様、18m×22mの床面内での配置想定と実投影調整を記載。
- README/OPERATIONS.md：1人・2人のPC操作、画面拡大、盤面設定の変更方法を追加。
- README/INDEX.md：今回の検証報告へのリンクを追加。
- README/Reports/2026-11-17_161003_096_play/：今回の報告・画像・検証証跡を追加。

Prefabの.meta・GUIDと単体シーンの参照を保持し、シーンの内容は変更していません。
Sample6_Templateは変更・移動・削除していません。

## 未検証・残事項

- CLIはバージョン1.0.0、statusでSample6・port 7800・Unity 6000.3.11f1を検出するもunreachable。今回もUnity画面から検証しました。
- 既存OpenXRのXR_ERROR_RUNTIME_FAILUREは残っています。今回のゲーム検査中には追加エラーを検出していません。
- MREAL/Haptics/VICON実機、床面への実投影、別PC・別プロジェクトでの動作は未検証です。設備側のコードや設定は変更していません。

![48マスの盤面](03_reset.png)
