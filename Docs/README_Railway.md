# 鉄道ネットワーク基盤（2026-12-25）

今回の追加は実際の線路・駅の地理データと物理接続グラフです。列車、ダイヤ、停車パターン、信号、運行許可判定は実装していません。

## データ
- `Assets/Resources/RailNetwork.json`：Unity共通データ。道路のRoadGraph.jsonとは独立。
- `Data/Source/chitose.osm.json`：既存のOpenStreetMap原本を変更せず再利用。元取得日は2026-12-24 13:03:31 UTC、OSMスナップショット13:00:06 UTC。
- `Data/Railway/provenance.json`：取得元・範囲・原本SHA256・生成日時。
- `Data/Railway/graph-verification.json`、`topology-verification.json`：接続検証。
- ライセンスはODbL 1.0、© OpenStreetMap contributors。[OSM著作権](https://www.openstreetmap.org/copyright)。派生DBもODbLで提供します。

範囲：南42.745、西141.605、北42.925、東141.855。行政界ではなく既存ゲームマップの矩形です。

千歳線・空港支線・石勝線を収録。範囲内の室蘭本線も含め、駅は長都・千歳・南千歳・新千歳空港・追分・安平・早来の7か所。後者3駅は千歳市内の駅という意味ではありません。側線・渡り線・ヤードもOSMのserviceタグを保持します。各路線の存在の参照：[JR北海道営業エリア](https://www.jrhokkaido.co.jp/corporate/company/com_02.html)。個々の側線の現在の利用可否は独立に確認できていません。

## 構造
205 way、1,036ノード、1,064区間、11境界接続点。線路wayには元の座標列、OSM way ID、name/usage/service、layer/bridge/tunnel/gauge/electrified/oneway/accessと全タグ、出典を保持。千歳線の空港支線は元タグusage=branchで区別します。路線の物理的な名称と列車系統は分離し、operatingPatternsは未設定です。

区間は元OSMノード間の形状を保ちます。投影はMapView.Projectと同じ（XY、100m/Unity単位）。共有するOSMノードIDだけで接続し、平面上の交差や座標の近さだけでは接続しません。境界で切った点には元way、区間番号、補間率、範囲外のノードIDを保持。境界は実際の終端駅ではありません。グラフは物理接続を表す無向の基盤で、将来の運行経路には進行方向・分岐器・信号・走行許可等の別判定が必要です。

駅は元のstationノードの緯度経度を保存。trackCandidatesは150m以内の線路への幾何的な投影候補です。7駅の最近傍距離は約1.6〜8.3m。confirmedStopPositionsとplatformsは空で、確認済みの停車位置ではありません。transferも駅マーカーを基準とした将来の検索設定で、実際の改札・出入口・バス乗り継ぎ徒歩経路は未設定です。候補をそのまま実際の番線・停車位置として扱わないでください。

接続成分は1029・5・2ノード。7駅はすべて最大成分に属します。2つの小成分は原本のway/926403140、926403142、926403143、および1444471597。未接続データを推測でつながず残しています。

## 表示とデザイン変更
Gameと旧ChitoseMapの読み込み時、MapView（無効化されている場合も含む）にRailMapOverlayを付与。Railway - physical OSM networkの子オブジェクトで表示します。シーンは変更していません。旧装飾線路メッシュは実行中だけ非表示にし、新データによる表示へ置換します。鉄道ON/OFFは既存MapView.showRailに従います。道路・バス経路には触れません。

線路はパステル紫、地下は淡い紫、駅は四角の専用マーカーと駅名です。線路の幅・色・駅色・ラベルはRailMapOverlayのフィールド。実行中のInspectorで確認・調整できます。永続的な初期値は同ファイルで変更、または将来Prefab/設定アセットへ分離してください。地図のカメラで座標投影し、駅表示はcamera.pixelRectでクリップします。専用ルートで分離しており、既存のUnity Layer設定は上書きしません。

## 更新
1. まずプロジェクトをバックアップ。
2. 既存の地図取得手順で原本とprovenanceを更新。今回の元クエリはrail/light_railとstationが対象です。
3. `python Tools/build_rail_network.py`
4. `python Tools/test_rail_network.py`
5. Unityの `ChitoseMap.Editor.RailTests.Run` を実行。Gameシーンを開いて再生し表示を確認。

既存の道路グラフや経営設定を再生成する必要はありません。

## 不足・未確認
追加Overpass取得はDNS名前解決失敗で使用できませんでした。試したクエリはData/Railway/query.overpassql。元の取得範囲ではホーム、stop_position、route=train/railwayのrelation、廃線・休止線・建設線が十分に得られていません。未収録は「存在しない」ことを意味しません。営業状態はOSMにrailとあることを保持するのみで、全区間を現役の旅客線と断定しません。追加取得できた際は、原本を保存し、ジェネレーターに統合する必要があります（現版は既存原本のみを読みます）。

将来の列車実装には、実際のホームとstop_positionの照合、分岐器・進行方向・速度・運行権限、列車種別と停車駅、ダイヤ、駅出入口と徒歩経路が必要です。

## 今回の検証結果
- Python：矩形範囲への切り出し、全区間の参照、元ノードID、全7駅の同一成分接続を検証。Data/Railwayの2つの検証JSONを参照。
- Unity 6000.3.28f1：鉄道3,198 assertions、既存の経営データ75項目、月次計算156項目、道路経路26項目に成功。
- 旧デモPlay Mode：41項目に成功。PCからの路線保存・運転手割当て・バス出庫・道路走行・Mマップ・帰庫・運転手交代・別路線運行を実行。結果はTests/rail-bus-play-verification.txt。
- GameシーンPlay Mode：実データの鉄道表示と3つのカメラ位置・ズームを撮影、目視確認。Screenshots/rail-game-0.png（対象4駅の全体）、rail-game-1.png（南千歳の分岐）、rail-game-2.png（新千歳空港駅）。駅名の重複表示を解消した最終版です。
- Tests/rail-install-verification.json：既存844ファイルの一致、道路グラフ・全既存シーン・Packages・ProjectSettingsの不変を確認。既存変更はMapPanel.csの旧駅ピンの非表示処理、README.md、LICENSE_CREDITS.txtのみ。
- 元OSMの信号扱所2件は今回の走行用線路・駅グラフには含めず、原本に保持しています。信号制御や施設操作を実装するときに取り込む対象です。
- 元プロジェクトのバックアップ：ChitoseBusMap-before-Railway-20261225-121540.zip（プロジェクトと同じ親フォルダー）。

今回未確認：全12か月を手作業で遊ぶこと、実機マウスのドラッグ／ホイールによる全操作、Windows配布ビルド、他PC、現地調査によるホーム・駅入口・側線の確認。Editor起動時にUnity Search内部のArgumentOutOfRangeExceptionが記録されました。ゲーム側のテストは完了していますが、Console完全無エラーとは報告しません。

## 追加・変更一覧
追加：Assets/Resources/RailNetwork.json、Assets/Scripts/Map/RailNetwork.cs・RailMapOverlay.cs、Assets/Editor/Tests/RailTests.cs、Assets/Scripts/Testing/RailCaptureProbe.cs（と各meta）、Data/Railway/、Tools/build_rail_network.py・test_rail_network.py、Docs/README_Railway.md、Tests/rail-*、Screenshots/rail-game-*。
変更：Assets/Scripts/UI/MapPanel.cs、README.md、LICENSE_CREDITS.txt。
列車・運行パターン・既存バスの計算や経営ルールは変更していません。
