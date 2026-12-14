# 別プロジェクトへの移植

## 移植先の条件

- 確認に用いる基準: Unity **6000.3.11f1**、URP **17.3.0**。
- URPの設定済みプロジェクトを使う。現行コードはURPライブラリを参照する。
- Active Input Handlingは **Both** または **Input Manager (Old)**。
- Unity標準のIMGUI・Input Legacy・Physics等のモジュールを使う。
- MREAL、VICON、OpenXR、ハプティクスのパッケージはゲーム本体には不要。
- 他バージョン・Built-in・HDRPでの動作は保証していない。シェーダーには旧Built-inパスも残るが、C#はURP依存。

## 推奨: Unity Packageで渡す

1. `XV Arena > Export Game Package` を実行し、`.unitypackage` を保存。
2. 移植先の `Assets > Import Package > Custom Package` からインポート。
3. `Assets/XVArena/Scenes/StarHarvest.unity` を開いてPlay確認。
4. 既存のシーンへ載せる場合は `StarHarvestRoot.prefab` をHierarchyへドラッグ。

出力対象は `Assets/XVArena` のみです。設備側やベンダー資産を依存関係から自動同梱しません。
移植時にはこのREADME一式も共有してください。

## フォルダで渡す場合

`Assets/XVArena/` と `Assets/XVArena.meta` をコピーします。
フォルダ内の `.meta` を省略しないでください。`Scripts`、`Editor` のasmdefも必要です。
同じGUIDを持つ旧版を別フォルダに重ねて置かず、既存版の更新として扱ってください。

## 設備接続が必要な場合

`Assets/XVArenaIntegration` は移植先の設備に合わせて別途扱います。
既存のMainは、Sample6のSDK・XR設定・ハプティクス・LegacySandboxに依存するため、
IntegrationだけをコピーしてMREAL環境を再現することはできません。

ゲームPrefabには設備用カメラ・SDK・VICON設定を直接追加せず、
設備用シーンやIntegration内のアダプタからゲームの公開APIへ接続してください。
PCの `SetDestination(playerIndex, cell)` と `RequestStomp(playerIndex, source)` は足モードでは無効です。
ゲーム単体でSimulated Feetも動作します。実機は `ArenaFootSource` を実装する `ViconInputManager` と、外部のDataStream受信側が必要です。
接地・ジャンプは共通ロジックで判定します。機器の時計同期・表示遅延の実測は含みません。[操作手順](OPERATIONS.md) を参照。

## PCを変えるとき

- ゲームだけならDLLの修正やMREAL設定は不要。
- 設備込みのSample6を移す場合、`HapticPlugin.cs` のWindows Editor用DLL絶対パスは
  `C:\MRTest\Sample6\Assets\3DSystems\HapticsDirect\HapticPlugin\HapticsDirect.dll` のまま保持している。
  プロジェクトの配置先を変える場合は、そのPCでこのパスとSDK環境を確認する。
- `Library`、`Temp`、`Logs`、`UserSettings` は移植対象にしない。
