# XVアリーナ / Sample6

このフォルダが現在の仕様・操作・移植・引き継ぎの入口です。

| 文書 | 内容 |
| --- | --- |
| [SPECIFICATION.md](SPECIFICATION.md) | ゲームの現在仕様と計測ログの意味 |
| [OPERATIONS.md](OPERATIONS.md) | 起動、操作、設定、確認手順 |
| [PORTING.md](PORTING.md) | 別プロジェクトへの移植方法・必要パッケージ |
| [HANDOVER.md](HANDOVER.md) | 配置、依存関係、保守時の注意 |
| [Reports/2026-11-17_01_structure/REPORT.md](Reports/2026-11-17_01_structure/REPORT.md) | 今回の整理・変更一覧・検証結果 |
| [Reports/2026-11-17_152118_984_play/REPORT.md](Reports/2026-11-17_152118_984_play/REPORT.md) | 構成整理直後のUnity実行検証・実入力・画像 |
| [Reports/2026-11-17_161003_096_play/REPORT.md](Reports/2026-11-17_161003_096_play/REPORT.md) | 48マス・6m×8mへの調整、PC操作、検証・画像 |
| [Reports/2026-11-17_164048_944_play/REPORT.md](Reports/2026-11-17_164048_944_play/REPORT.md) | 十字攻撃・中心保持・半減・回数回復の追加時の記録（揺れる旧表示） |
| [Reports/2026-11-17_170249_011_play/REPORT.md](Reports/2026-11-17_170249_011_play/REPORT.md) | ゆっくりしたオレンジの明滅、赤い危険領域、通常マスの視認性改善 |
| [Reports/2026-11-30_cracks/REPORT.md](Reports/2026-11-30_cracks/REPORT.md) | 最新：段階的に広がる亀裂と4つの破片。Play表示は要確認 |

新しい作業の変更報告・検証ログ・画像は `README/Reports/<日付_作業名>/` に保存します。
`Reports/2026-11-16_import/` は前回の記録です。古い配置の説明を含むため、現在の手順には上記文書を使ってください。

## 起動先

- ゲーム単体: `Assets/XVArena/Scenes/StarHarvest.unity`
- 移植用Prefab: `Assets/XVArena/Prefabs/StarHarvestRoot.prefab`
- 既存MREAL環境: `Assets/XVArenaIntegration/Scenes/Main.unity`

`C:\MRTest\Sample6_Template` は別の保管用プロジェクトです。今回の操作対象ではありません。
