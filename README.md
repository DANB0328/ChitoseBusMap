# ChitoseBusMap（千歳市の交通ゲーム）

Unity 6.3 LTS（6000.3.28f1）。`Assets/Scenes/Title.unity` を開いて再生します。タイトル → ステージ選択 → 12か月 → 結果まで遊べます。前のデモは `Assets/Scenes/Depot.unity` です。

## フォルダーの決まり

新しいファイルは、作った人や機能名のフォルダーではなく、**種類ごと**に下の場所へ置いてください。移動や名前の変更は、必ずUnityのProjectウィンドウで行います（エクスプローラーで動かすと参照が切れます）。

| 場所 | 入れるもの |
| --- | --- |
| `Assets/Scenes/` | シーン（`Title`＝タイトル、`Game`＝ゲーム本体、`Depot`・`ChitoseMap`＝前のデモ） |
| `Assets/Scripts/Game/` | **ゲーム本体の計算とデータ**（1か月の計算は `MonthSimulator`、最後の評価は `Evaluation`）。画面は `CityGame` を通して値を変える |
| `Assets/Scripts/UI/` | ゲーム本体の画面の動き（タイトル、操作、結果、地図の移動） |
| `Assets/UI/` | 画面の配置（`.uxml`）と色・文字の大きさ（`Style.uss`） |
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
| `Data/` | 地図の元データ（OpenStreetMap）と、時刻データの集計（`Timetable/`） |
| `Tools/` | 地図データを作るPython。`archive/` は使い終わったもの |
| `Tests/`、`Screenshots/` | 自動検証の結果と撮影画像（スクリプトが書き出す） |
| `Backups/` | 生成ツールの自動バックアップ。`UnityRecovery/` はUnityの復旧用シーン |

## 数値の調整

本数、運賃、台数、施設の位置などは `Assets/Data/ChitoseCity.asset` をInspectorで開いて変えます。コードは直しません。「仮の値」と書いてある項目は、まだ根拠のない数字です。変えたら、メニューの「Chitose Game → データの自動検証」と「1か月の計算の自動検証」を実行してください。利用者の選び方、満足度、お金の係数は、同じファイルの `Simulation` にあります。

最初の本数、1周の時間、電車の本数は、時刻データの集計 `Data/Timetable/summary.json` と同じにしています。時刻データが変わったら次を実行し、出た数字を `ChitoseCity.asset` に写します（ずれているとテストが知らせます）。

```
python Tools/summarize_timetable.py <電車.csv> <バス.xlsx>
```

- 平日の6〜21時台だけを数えます。桜木線・みどり台線と空港行きの表に重なって載っている便は1回だけ数えます。
- 市外へ出る千歳線（福住行き）は使いません。
- バスは元PDFと未照合、電車はゲーム用に架空化したダイヤです。発表では「実際の時刻」と書かないでください。

公平性は「一番不便なエリアの満足度」で計算します（2026-12-25に決定）。変えるときは `MonthSimulator.cs` の `Scores` を直します。

## ライセンス

`LICENSE_CREDITS.txt` がHPに載せる文書です。素材やパッケージを足したら、ここにも書き足してください。

## 整理前の場所（2026-12-25に変更）

| 前 | 今 |
| --- | --- |
| `Assets/ChitoseMap/`、`ChitoseDepot/`、`ChitoseDemo/`、`ChitoseShifts/` | 上の表の場所へ種類ごとに分けた |
| 各フォルダーの `Generated/` | `Assets/Art/Generated/Map`、`Depot`、`Demo` |
| `Assets/_Recovery/` | `Backups/UnityRecovery/` |
| 直下の `README_*.md`、`Chitose_Map_Codex_Brief.md` | `Docs/` |

C#の名前空間（`ChitoseMap`、`ChitoseDepot`、`ChitoseDemo`、`ChitoseShifts`）は変えていません。

## 鉄道路線・駅データ

実在線路の独立グラフと、Game/ChitoseMap共通の鉄道表示を追加しました。データ構造・出典・更新手順・未収録情報は [Docs/README_Railway.md](Docs/README_Railway.md) を参照してください。列車の運行・ダイヤは今回の実装に含みません。
