# Sample6 実Play・入力検証 / 2026-11-17

ゲーム本体の整理後、Unity 6000.3.11f1で単体シーンの表示と動作を確認した。
検証は15:20～15:25頃（日本時間）。終了後はPlayを停止し、StarHarvestシーンを開いた状態にした。

## 結果

| 項目 | 結果・根拠 |
| --- | --- |
| 作業先 | Windows / `C:\MRTest\Sample6` |
| CLIバージョン | `unity --version`: `1.0.0` |
| Unityの実インポート・C# | 作成したアセンブリ・Prefab・シーンをEditorで読み込み、メニュー実行・Play開始に成功。現セッションのEditor.logにC#コンパイルエラーなし |
| 描画 | 盤面、プレイヤー、結晶、HUD、赤い破壊タイルをGame画面で確認。保存した3画像も確認済み |
| Core Checks | Editor内でPASS、105 assertions（タイミング、得点、経路、ライフサイクル、CSV） |
| Play Checks | PASS。公開APIからの移動、得点、1秒待ち、赤色設定、リセットを実Update上で検証 |
| 破壊の待ち時間 | 自動検査で **1.000376秒**。ゲーム内の単調時計による状態変化の時間であり、投影光の実測ではない |
| マウス移動・得点 | 左クリックでP1がC0_R0からC2_R2へ移動し、結晶取得で0→1点。画面とCSVで確認 |
| マウス踏みつけ | 右クリックを`mouse_right`として受付。CSV上の要求→破壊は **1.000313秒**。残留ペナルティで1→0点、5秒後に床復帰 |
| キーボード | DでP1がC0_R0→C1_R0。Spaceの要求→破壊は **1.001381秒**。画面とCSVで確認 |
| Rリセット | 終了表示から再開し、移動後も初期位置・90秒へ戻ることを画面で確認。CSVも新ラウンドに切替 |
| 保持対象 | Packages、ProjectSettings、3DSystems、MREAL SDK、XR/XRIの334ファイルが整理開始時のSHA-256と一致 |
| git | `git diff --check`成功。コミット・pushは未実施。元の未追跡ファイルを保持 |

自動検査の原本: [PLAY_RESULT.md](PLAY_RESULT.md)。実入力は自動検査終了後に別途実施した。
取得画像は [得点](01_movement_score.png)、[赤色・破壊](02_break.png)、[リセット](03_reset.png)。

## CLIの制限と残っているエラー

Unity CLIはSample6をport 7800の接続候補として検出したが、この作業環境からの接続は
ソケットアクセス禁止（OS error 10013）で失敗した。
`unity command --project-path C:\MRTest\Sample6 --port 7800 --limit 1 --timeout 5 --json`
でも同じ制限を確認したため、Unity画面でメニューとPlayを操作した。
**CLIからのコンパイル・Play確認は未達であり、CLI接続成功とは扱わない。**

Play開始時のEditor.logには既存OpenXRの `XR_ERROR_RUNTIME_FAILURE`、
`xrCreateInstance failed`、`Failed to initialize subsystem OpenXR Display` がある。
単体ゲームは継続して動作したが、XR実機は未確認。MREAL/OpenXR設定を変更していない。
Unity Connectの403等も記録されており、プロジェクト全体がエラーゼロという結果ではない。
自動Play検査の開始後～終了までは検査が監視するError/Exception/Assertは検出されなかった。

## 証拠と変更ファイル

- [manual_events.csv](manual_events.csv): マウス・キーボード・リセットの実行ログから位置サンプルを除いたイベント抽出。各行のsession_idでラウンドを区別する。
- [editor_validation_excerpt.txt](editor_validation_excerpt.txt): Editor.logからCore/Play結果とOpenXR関連エラーを抜粋。
- [preservation_check.json](preservation_check.json): 保持対象334ファイルの最終ハッシュ照合。
- [git_after_play.txt](git_after_play.txt): 検証後のgit状態。
- 整理で移動・編集・追加したアセット一覧: [CHANGED_FILES.md](../2026-11-17_01_structure/CHANGED_FILES.md)。
- 今回の検証段階ではゲームのC#・Prefab・シーンは追加変更せず、当フォルダの結果・画像・証拠を追加。
  `README/INDEX.md`、`README/OPERATIONS.md`と前回の構成整理報告に最新結果へのリンクを追記。

git未登録の移動先があるため、現時点のstatusでは旧パスがD、新パスが??と表示される。
元アセットと.metaは移動先に存在し、削除だけの変更ではない。

## 未検証・対象外

- Unity CLI経由のコンパイル・Play操作（接続制限）。
- MREAL/OpenXR、Haptics実機、VICON、床面投影、複数PCでの動作。
- 別プロジェクト/別Unity版への実インポートとビルド実行。移植手順と内部GUID参照は確認済み。
- P2の全キー、表示切替キー等の全組合せの実入力検査。
- 実際の両足入力、VICON時刻同期、光の遅延実測。新規VICON機能は追加していない。

`C:\MRTest\Sample6_Template`は一切変更・移動・削除していない。
次回はUnityの `XV Arena > Open Prototype Scene` からPlayで再開できる。
