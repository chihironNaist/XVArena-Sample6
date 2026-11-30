# Sample6でStar Harvestを試す

Unity 6000.3.11f1 / URP の Sample6 に追加した、マウス・キーボード操作の床面ゲームです。
元ファイル: XVArena_StarHarvest_Unity_v0_1.zip

## 起動

1. UnityでPlayを停止し、現在のシーンに未保存の編集があれば保存します。
2. Projectウィンドウから `Assets/XVArena/Scenes/StarHarvest.unity` を開きます。
   メニュー `XV Arena > Open Prototype Scene` でも開けます。
3. Playを押し、Gameビューをクリックして操作します。

Play前は床やカメラが表示されません。Play開始時に自動生成されます。
既存シーンへ戻るときはPlayを停止し、`Assets/Scenes/Main.unity` を開いてください。
`Main`、MREAL、ハプティクス、Packages、ProjectSettingsは変更していません。

## 操作

| 操作 | 動作 |
| --- | --- |
| 左クリック | 選択中のプレイヤーが指定マスへ移動し、結晶を取得 |
| 右クリック | 選択中のプレイヤーの現在地を踏む。1秒後に赤く光って消え、破壊から5秒後に復元 |
| 1 / 2 / Tab | マウス操作のプレイヤーを切替 |
| WASD / Space | P1の移動 / 踏みつぶし |
| 矢印 / 右Ctrl | P2の移動 / 踏みつぶし |
| R | ラウンドを再開始 |
| F | 床面表示へ切替・戻す |
| H | HUD表示の切替 |
| G | マス番号の表示切替 |

8×8マス、90秒の対戦です。結晶1つで1点。崩れるマスに残っていると1点減点されます。

## Sample6への適合

- URP用の描画パスを追加しました。
- 自動生成する床面カメラは非XR描画に設定しました。既存のMREALカメラは変更しません。
- Sample6の入力設定はBothのため、設定変更なしで旧Input APIを使用します。
- ビルド対象シーンの一覧は変更していません。

## 確認・出力

- `XV Arena > Run Core Checks`: ゲームロジックとCSVの既存チェックを実行。
- `XV Arena > Open Logs Folder`: 実行時CSVの保存場所を表示。
- `XV Arena > Create Floor RenderTexture`: 床面映像の出力先を作成・割当。

このシーンは単独でゲームを試すものです。MREAL、VICON、XVアリーナの実機投影への接続は未実装です。
VICON時刻の列は空欄です。CSV内の赤色表示時刻はCPU側の設定時刻で、実際の投影光の時刻ではありません。

## 今回の確認結果（2026-11-16）

- Unity付属のC#コンパイラとMonoで既存のロジック・CSVチェックを実行: 105項目成功。
- Unity 6000.3.11f1とSample6のURPライブラリを参照した追加C#ソースのコンパイル: エラー・警告なし。
- 元のMainシーン、Packages、ProjectSettingsの31ファイルは内容ハッシュで変更なしを確認。
- Unityエディタ内でのインポート、シェーダーのGPUコンパイル、Play表示・入力は未確認。
  操作用の実行環境からUnityのローカル通信に接続できないため、上の起動手順で確認してください。
