# ChitoseBusMap（千歳市の交通ゲーム）

Unity 6.3 LTS（6000.3.28f1）。`Assets/Scenes/Title.unity` を開いて再生します。タイトル → ステージ選択 → 12か月 → 結果まで遊べます。前のデモは `Assets/Scenes/Depot.unity` です。

## フォルダーの決まり

新しいファイルは、作った人や機能名のフォルダーではなく、**種類ごと**に下の場所へ置いてください。移動や名前の変更は、必ずUnityのProjectウィンドウで行います（エクスプローラーで動かすと参照が切れます）。

| 場所 | 入れるもの |
| --- | --- |
| `Assets/Scenes/` | シーン（`Title`＝タイトル、`Game`＝ゲーム本体、`Depot`・`ChitoseMap`＝前のデモ） |
| `Assets/Scripts/Game/` | **ゲーム本体の計算とデータ**（1か月の計算は `MonthSimulator`、最後の評価は `Evaluation`）。画面は `CityGame` を通して値を変える |
| `Assets/Scripts/UI/` | ゲーム本体の画面の動き（タイトル、操作、結果、地図の移動） |
| `Assets/UI/` | 画面の配置（`.uxml`）と色・文字の大きさ（`Style.uss` 共通とタイトル、`Game.uss` ゲーム画面、`Frame.uss` 画面の比率と「？」） |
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

## ステージとできごと

どちらも `ChitoseCity.asset` の `Stages` と `Events` で変えます（効果の大きさは仮の値）。

| ステージ | 変えられるもの | おすすめ・予想 | 最初のお金 |
|---|---|---|---|
| 1 | バスの本数だけ（バス280円、タクシー640円、時給1,600円で固定） | 出る | 2億円 |
| 2 | すべて | 出る | 1億5,000万円 |
| 3 | すべて | 出ない | 1億円 |

できごとは、1月と2月・12月の大雪、3月の転勤、4月からの工場の稼働です。

## 画面の比率

どの端末でも16:9（3840×2160と同じ比率）で表示し、余った所は黒い帯にします。画面は 1600×900 の目盛りで作ります。早送りの長さと速さは、GameシーンのGameScreenの `Run Seconds` と `Run Speed` で変えます。

## 地図の上の動き

地図を走る乗り物と待つ人は、今の計画の予想を見せるための表示です。点数やお金の計算には影響しません（`TownTraffic`）。

**アイコンの入れ方**：画像を `Assets/Art/Icons/` に置き、`Assets/Data/TownIcons.asset` をInspectorで開いて、枠に入れます。コードは直しません。空の枠は、無地の丸や「4/5」の文字で表示します。

| 枠 | 枚数 |
| --- | --- |
| バス | 何枚でもよい（順番に使う） |
| 電車 | 各駅停車・快速エアポート・特急の3枚（今のCSVに特急は1本もない） |
| タクシー | 乗客なし・乗客ありの2枚 |
| 混みぐあい | 5枚。5人並んだ形で1枚にする。すいている順に入れる |

混みぐあいの5段階（`Congestion.cs`）

- **停留所**：待っている人4人ごとに1段階。1〜4人で1、17人以上で5。
- **バス**：乗車率。40%以下で1、60%以下で2、80%以下で3、100%以下で4、それより多いと5（仮の値）。
- **電車**：時刻のCSVの `passenger_pressure`（1〜5）。

待つ人は、乗る人とあきらめる人を停留所に割り振って計算します。駅と空港はほかの3倍、朝7〜9時と夕方17〜19時は平均の2倍です（仮の値）。バスが来ると乗り、満員だと残ります。

タクシーは、だれも利用しないとき、長都駅5台・千歳駅10台・南千歳駅10台・新千歳空港駅18台が待機し、残り7台が町中を走ります（`ChitoseCity.asset` の `Waiting Taxis`）。電車から降りた人を乗せると駅を出て、客を降ろすと駅へ戻ります。運転手が減ると、全部の場所から同じ割合で減ります。待機の台数は点数に影響しません。

バスは、中央バスの停留所を系統の順に結んだ道を走り、時刻表に載っている主要な停留所に止まります。停留所の位置は国土数値情報（2022年度）です。系統と順番は `Tools/build_town_paths.py` の上の方にあります。支笏湖は地図の外なので、空港の路線は新星で折り返します。電車は架空化したCSVの時刻どおりに動きます。道筋は次で作り直せます。

```
python Tools/build_town_paths.py <電車.csv>
```

停留所の位置を取り直すときは `python Tools/extract_bus_stops.py <P11-22_01_GML.zip>` です。

## 書き出しと決まったこと（2026-12-25）

- バスは買えません（12台で固定）。運転手の時給はプレイヤーが変えられます。
- 発表用の書き出しに、前のデモ（営業所、給油など）は入れません。ファイルは残します。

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

実在線路の独立グラフと、Game/ChitoseMap共通の鉄道表示を追加しました。データ構造・出典・更新手順・未収録情報は [Docs/README_Railway.md](Docs/README_Railway.md) を参照してください。線路のデータに運行やダイヤは入っていません。電車の動きは上の「地図の上の動き」で作っています。
