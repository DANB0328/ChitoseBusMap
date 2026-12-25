# ChitoseBusMap（千歳市の交通ゲーム）

Unity 6.3 LTS（6000.3.28f1）。`Assets/Scenes/Depot.unity` を開いて再生します。

## フォルダーの決まり

新しいファイルは、作った人や機能名のフォルダーではなく、**種類ごと**に下の場所へ置いてください。移動や名前の変更は、必ずUnityのProjectウィンドウで行います（エクスプローラーで動かすと参照が切れます）。

| 場所 | 入れるもの |
| --- | --- |
| `Assets/Scenes/` | シーン（`Depot`＝営業所、`ChitoseMap`＝市街地の地図） |
| `Assets/Scripts/Map/` | 地図、道路、路線の編集 |
| `Assets/Scripts/Depot/` | 営業所、会社データ、シーンの切り替え |
| `Assets/Scripts/Bus/` | バスの走行、運行画面、給油と駐車枠 |
| `Assets/Scripts/Shifts/` | 運転手とシフト |
| `Assets/Scripts/Testing/` | 自動テスト用の動作（ゲーム本体ではない） |
| `Assets/Editor/Builders/` | シーンや地図を生成するエディター用メニュー |
| `Assets/Editor/Tests/` | 自動検証 |
| `Assets/Prefabs/` | プレハブ |
| `Assets/Data/` | 設定データ（ScriptableObject） |
| `Assets/Resources/` | `Resources.Load` で読むものだけ（地図データ、フォント、DemoAssets） |
| `Assets/Art/Generated/` | スクリプトが自動生成したメッシュと色。手で編集しない |
| `Assets/Art/Shaders/` | シェーダー |
| `Docs/` | 説明書、制作指示書 |
| `Data/` | 地図の元データ（OpenStreetMap） |
| `Tools/` | 地図データを作るPython。`archive/` は使い終わったもの |
| `Tests/`、`Screenshots/` | 自動検証の結果と撮影画像（スクリプトが書き出す） |
| `Backups/` | 生成ツールの自動バックアップ。`UnityRecovery/` はUnityの復旧用シーン |

## 整理前の場所（2026-12-25に変更）

| 前 | 今 |
| --- | --- |
| `Assets/ChitoseMap/`、`ChitoseDepot/`、`ChitoseDemo/`、`ChitoseShifts/` | 上の表の場所へ種類ごとに分けた |
| 各フォルダーの `Generated/` | `Assets/Art/Generated/Map`、`Depot`、`Demo` |
| `Assets/_Recovery/` | `Backups/UnityRecovery/` |
| 直下の `README_*.md`、`Chitose_Map_Codex_Brief.md` | `Docs/` |

C#の名前空間（`ChitoseMap`、`ChitoseDepot`、`ChitoseDemo`、`ChitoseShifts`）は変えていません。
