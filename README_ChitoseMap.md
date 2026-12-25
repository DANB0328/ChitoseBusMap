# 千歳市2Dゲームマップ Ver.0.1

**中間発表用の統合デモ Ver.0.1が完成しました。** 自作路線のバス走行・M簡易マップ・建築・給油・Windows版は [README_Demo_Ver0.1.md](README_Demo_Ver0.1.md) を参照してください。

**最新：2D営業所と市街地を統合したVer.0.3を追加しました。** 開くシーン・歩行・PC操作・データ共有・検証結果は [README_Depot.md](README_Depot.md) を参照してください。

**更新：道路に沿うバス路線エディター Ver.0.2を追加しました。** 現在の操作・変更ファイル・保存・テスト結果は [README_BusRoutes.md](README_BusRoutes.md) を参照してください。以下は最初のマップ制作時点の記録です。地形データは維持し、路線機能を別システムとして追加しています。

「チーム相談用」の最新方針と `Chitose_Map_Codex_Brief.md` を確認して制作した、**マップ閲覧だけ**のUnityプロジェクトです。既存の `AmongUsRecreation` と `ChitoseBus` から独立しています。バス経営・車両・バス停・路線編集・NPC・イベント・通信は実装していません。

## 最初に開くところ

プロジェクトフォルダー：

`C:\Users\UNIyu\Documents\ChatGPT\ゲームプログラミング及び演習\ChitoseBusMap`

1. Unity Hubで「追加」→「ディスク上のプロジェクトを追加」を選び、この **ChitoseBusMapフォルダー**を指定します。`Assets` や `.unity` ファイルを選ぶ操作ではありません。
2. Unity **6.3 LTS / 6000.3.28f1** で開きます。
3. Projectウィンドウで `Assets/ChitoseMap/Scenes/ChitoseMap.unity` をダブルクリックします。
4. 再生前からSceneビューに地図が表示されます。2DをON、GizmosをONにすると地名も確認できます。地図が見えない場合はHierarchyの `Generated Map` を選びFキーで表示範囲を合わせます。
5. 再生してGameビューを開くと、地名・操作ボタン・縮尺・著作権表示付きの地図を操作できます。16:10程度のGameビューがおすすめです。

## 操作

| 操作 | 内容 |
| --- | --- |
| 左マウスをドラッグ | 地図を移動。地図範囲を越える移動は制限 |
| ホイール | マウス位置を中心に拡大・縮小。倍率に上限・下限あり |
| ＋ / − | 画面中央を中心に拡大・縮小 |
| 全景 / Home | 全体表示へ戻る |
| 千歳市街 / 空港・Rapidus / キウス | 各地域へ移動 |
| 建物 / 鉄道 / 緑地 | 各レイヤーの表示切り替え |
| 右下のOSMクレジット | OSMの出典・ライセンスページを開く |

建物ONでも全景では小さい建物を省略します。拡大すると細街路・建物が現れます。小さい建物はカメラorthographicSizeが38未満、大きい建物と細街路は65未満で表示。主要道路・鉄道・主要地名は遠景でも表示します。

## 地域・データ・表現

- 範囲：北緯42.745〜42.925、東経141.605〜141.855。約20km四方。千歳市街、長都、南千歳、新千歳空港、美々、東部農村・キウス方面。四角い表示範囲のため周辺自治体の一部も含みます。千歳市の行政界や市域全体の再現ではありません。
- 元データ：OpenStreetMapの公開ベクトルデータ。Overpass API `https://overpass-api.de/api/interpreter` から取得。公開地図タイル・他社ゲームの画像は使用していません。
- 取得日時：2026-12-24 13:03:31 UTC（日本時間22:03:31）。OSMデータ時刻：同日13:00:06 UTC。詳細は `Data/Source/provenance.json`。
- 取得要素53,434件。範囲内で描画用に利用したレコード53,399件。建物42,589件、道路7,692件、鉄道194件など。1本の道路が複数のOSM wayに分かれるため「件数＝道路の本数」ではありません。複数種別を持つ要素はレイヤー間で重複計上されます。
- 投影：ローカル正距円筒近似。原点 北緯42.835・東経141.73、地球半径6,378,137m。`X=(lon−141.73)×π/180×R×cos(42.835°)/100`、`Y=(lat−42.835)×π/180×R/100`。Unityの1単位＝100m、Xが東・Yが北。南北と東西を同じメートル縮尺にして縦横比を維持しています。小範囲用の近似で、測量用途には使いません。
- 道路は実際の中心線に丸みのある幅を付け、建物は実際の輪郭を簡略化。道路幅・川の中心線から作った幅・色は読みやすさを優先した表現で、実測幅ではありません。
- 森林・農地・公園・川・湖・空港・滑走路もOSM形状から生成。面の穴と凹形状はShapelyの制約付き三角形分割で処理。
- 配色・地名マーカー・UIはこのプロジェクト用の独自実装。桃鉄のマスやゲーム画面をコピーしていません。

### 主要地点の根拠

| 表示 | 元のOSM要素 | 緯度・経度 |
| --- | --- | --- |
| 千歳駅 | node/8084742769 | 42.8282573, 141.6518556 |
| 南千歳駅 | node/7109472826 | 42.8085307, 141.6749514 |
| 長都駅 | node/7662417736 | 42.8523649, 141.6227162 |
| 新千歳空港駅 | node/8084423482 | 42.7878079, 141.6808693 |
| 新千歳空港 | way/57007929 | 42.7867870, 141.6829598（面内代表点） |
| Rapidus IIM-1 | way/1314075425 | 42.7866449, 141.7069727（敷地の面内代表点） |
| キウス周堤墓群 | way/1566511811 | 42.8849884, 141.7160463（面内代表点） |

Rapidusは空港ターミナルより東です。公式住所「北海道千歳市美々758-62」と美々地区の立地を[Rapidus公式IIMページ](https://www.rapidus.inc/en/iim/)で確認し、表示座標・敷地形状にはOSMを使いました。敷地には取得時点でconstructionのタグが残っています。ゲーム側で工事状態の進行や将来施設を創作してはいません。空港マーカーは空港施設のOSM面の代表点で、滑走路全体の幾何学的中心ではありません。

## ファイル構成・今回追加したもの

すべて新規プロジェクト `ChitoseBusMap` 内です。既存ゲームのC#・Scene・Prefab・Packages・ProjectSettingsは編集していません。

| ファイル / フォルダー | 内容 |
| --- | --- |
| `Assets/ChitoseMap/Scenes/ChitoseMap.unity` | 保存済み地図シーン |
| `Assets/ChitoseMap/Scripts/MapView.cs` | パン・ズーム・LOD・地名・地図UI・Scene用Gizmos |
| `Assets/ChitoseMap/Editor/MapBuilder.cs` | 地図生成メニュー・保存・バックアップ・自動検証 |
| `Assets/ChitoseMap/Editor/MapCapture.cs` | Unity Playモードでの撮影開始ツール |
| `Assets/ChitoseMap/Scripts/MapCaptureProbe.cs` | Editor専用の撮影検証。通常プレイ時は使わず、ビルド対象外 |
| `Assets/ChitoseMap/MapFlat.shader` | パステル色のフラット描画 |
| `Assets/ChitoseMap/Generated/` | 19レイヤーのMeshとMaterial。多数の建物も個別GameObject化せず統合 |
| `Assets/ChitoseMap/Resources/MapGeometry.json` | Unity用の投影済み座標・三角形・地名データ |
| `Assets/ChitoseMap/Resources/NotoSansCJKjp-Regular.otf` | 再配布可能な日本語フォント。隣のFONT_LICENSE.txtを維持 |
| `Data/Source/` | 元OSM JSON、取得クエリ、取得日時・範囲。原データを保持 |
| `Data/chitose.projected.geojson` | レイヤー・OSM ID・タグ付き投影後の地物。**座標はUnityローカル単位。WGS84の標準GeoJSONとしてGISへ直接渡さないこと** |
| `Data/landmark_candidates.json` | 元データの地名候補。表示には主要7地点を選択 |
| `Data/build_report.json` | 件数・メッシュ規模・投影方法 |
| `Tools/fetch_osm.py` | OSM取得。再取得すると元データが更新される |
| `Tools/build_map.py` | OSMから描画用データを再生成 |
| `Tools/verify_data.py` | 元OSM ID、範囲、三角形、穴付き面、旧プロジェクト照合の自動検証 |
| `Tools/requirements.txt` | Pythonの制作ツール依存関係 |
| `Tests/` | データ検証・Unity検証・Playモード検証の結果 |
| `Screenshots/` | Unity Gameビューで実際に描画して撮影した画像4枚 |
| `Packages/`, `ProjectSettings/` | この独立プロジェクト用の設定。既存プロジェクトから上書きコピーしていません |

地図の描画は19個のMeshRenderer、約39.7万三角形です。全景では一部レイヤーを非表示にします。地図は保存されたMeshを使うため、再生するたびに二重生成しません。

撮影画像：[全景](Screenshots/01-full-map.png) / [千歳市街](Screenshots/02-city.png) / [空港〜Rapidus](Screenshots/03-airport-rapidus.png) / [キウス](Screenshots/04-kiusu.png)。Unity Gameビューの1600×1000pxです。

## 保存・更新方法

通常の確認だけならPythonやデータ再取得は不要です。

1. 位置調整など自分で置くオブジェクトは、Hierarchyの **Hand Authored** の下へ追加してください。`Generated Map` の下は再生成対象です。
2. シーンをCtrl+Sで保存します。
3. 地図データを更新したら、Unity上部の **Chitose Map → 地図を生成・更新** を選択します。保存済みの地図シーンが開き、`Generated Map` だけを再作成し、シーンを保存します。Hand Authoredなど他のルートは維持します。
4. 既存地図シーンがある場合、更新前のシーンとGeneratedフォルダーをプロジェクト内 `Backups/日時/` に保存します。再生成で変更されるマテリアルやMeshの手動編集もバックアップされますが、以後はスクリプトのパレットを変更する方が再現できます。
5. Playで表示・操作を確認し、停止しても地図がSceneビューに残ることを確認します。

### OSMから作り直す場合（制作者向け）

作業場所をChitoseBusMapにしてPowerShellで実行します。Python3.14で検証済み。元データを残す場合は先にDataとResources/MapGeometry.jsonを別名コピーしてください。

```powershell
python -m pip install --target Tools/.deps -r Tools/requirements.txt
python Tools/fetch_osm.py
python Tools/build_map.py
python Tools/verify_data.py
```

その後Unityで「Chitose Map → 地図を生成・更新」。ネット接続が必要なのは依存ライブラリ導入とOSM再取得のみです。`verify_data.py` の旧プロジェクト照合は、このPCの兄弟フォルダーChitoseBusと作業前バックアップZIPも必要です。別PCではこの照合条件を変更する必要があります。

## 安全性・検証結果

- 作業開始前に、既存ChitoseBusのAssets・Packages・ProjectSettingsを親フォルダーの `ChitoseBus-before-Map-20261224-220038.zip` にバックアップ。
- 自動照合でバックアップ内32ファイルと現在の既存ChitoseBusが同一であることを確認。AmongUsRecreationは作業対象にしていません。
- Python：元OSM IDの存在、メッシュ索引、有限座標、範囲内へのクリップ、必須地名、工場が空港の東であること、穴付き凹面の三角形面積を検証。
- Unity6000.3.28f1：スクリプトコンパイル、シーン生成・保存、19メッシュ、全頂点と索引、フォント参照、地名、投影縦横比、カメラ移動、ズーム上限下限、LOD・レイヤー切り替えを検証。
- 実際のUnity Playモードで4つの地域を描画してPNG保存。実行時のパン・ズームのメソッドも実行。
- 再生成テスト：Hand Authored配下に仮オブジェクトを追加・保存し、再生成後にも親と座標が保持されること、Generated MapとMapViewが1つずつであることを確認。検証用オブジェクトはテスト後に削除・保存済み。
- スクリーンショットを目視確認。検証コードが操作メソッドを実行したため、**実マウスを使ったドラッグ・ホイール・各ボタン・Homeキーの手動操作感は未確認**。下記を手動確認してください。

### 手動確認リスト

1. シーンが再生前に見え、Play/停止を繰り返して地図が増殖しない。
2. ドラッグで全方向に移動し、端で止まる。マウス位置を中心にズームし、上限下限で止まる。
3. 4つの地域ボタンで適切な場所に移動する。地名とOSM表示が読める。
4. 市街地を拡大すると建物と細街路が出る。建物・鉄道・緑地をOFF→ONできる。
5. 長都→千歳→南千歳の位置関係、空港とその東側のRapidus、北東のキウスを確認する。
6. Hand Authored配下に仮オブジェクトを置いて保存→地図を生成・更新しても、その仮オブジェクトが残る。

## 現時点の限界・次の作業

- 市域全域・支笏湖は未対応。今回の約20km四方に限定。
- OSMに未登録の建物・緑地は表示されません。タグ・位置の正確性や最新の工事状況は保証されません。
- 高架・地下・橋の高さ、道路の通行規制・レーン・進入可否を再現する交通グラフはありません。地図の見た目のレイヤー順のみ。路線探索へ進む際は交差点接続と立体交差を別途解析します。
- フレームレート・メモリー使用量の本格的な性能測定、Windows配布ビルド、異なる画面比率でのUI配置、別PCは未検証。
- ランドマークの地名重なりを軽減していますが、任意の倍率・画面比率での完全な回避は未対応。
- 撮影初回にUnity Editor内部のSearchDatabase起動処理で例外が1件出ました。地図コードのスタックではなく、描画・撮影は完了しました。その後、地名の重なりを軽減する修正を加えましたが、最終版の再撮影はUnityのグラフィックス初期化待ちで完了できませんでした（D3D12・D3D11・通常起動で確認）。停止した確認用Unityは終了済みです。**Screenshotsは地名重なり調整前の実際のGameビュー**です。地形・配色・各地点の座標は最終版と共通です。最終の地名配置はユーザー環境で要確認です。撮影用の起動オプションはプロジェクト設定には保存していません。
- 次はチームで対象範囲・配色・拡大時の細かさを確認し、必要に応じて範囲を調整。バス停・バス路線・経営機能は別の開発段階です。

## ライセンス・帰属表示

地図データ © **OpenStreetMap contributors**。元データおよびOSMから生成した地物・メッシュ用データは [Open Database License (ODbL) 1.0](https://opendatacommons.org/licenses/odbl/1-0/) の対象です。配布時も帰属表示・ODbLへの案内・データ提供義務等を維持してください。

- [OpenStreetMapの著作権とライセンス](https://www.openstreetmap.org/copyright)
- [OSMF Attribution Guidelines](https://osmfoundation.org/wiki/Attribution_Guidelines)
- マップの右下に常時OSMクレジットを表示し、ライセンス説明へリンク。
- Noto Sans CJK JPはSIL Open Font License 1.1。出典：[notofonts/noto-cjk](https://github.com/notofonts/noto-cjk)。同梱 `FONT_LICENSE.txt` を維持してください。
- 他社ゲームの画像・ロゴ・音楽は使用していません。

## チーム相談用への共有文（貼り付け用）

千歳市の2DマップVer.0.1を、独立したUnity6.3プロジェクト「ChitoseBusMap」に制作しました。実際のOSM道路・鉄道・建物・緑地・水域を使い、パステル色で表示。千歳・南千歳・長都・新千歳空港・空港東のRapidus・キウスを配置しました。ドラッグ移動、ホイール拡縮、表示レイヤー切替、4地域への移動に対応。バス経営等は未実装です。既存ゲームは変更していません。Unityでシーン生成と自動検証、Playモード撮影まで完了。実マウスでの操作感、性能・配布ビルドは要確認です。Screenshots内に全景・市街地・空港工場・キウスの4枚があります。撮影後に地名の重なり軽減を加えましたが、その再撮影はUnityのグラフィックス初期化で止まり未完了のため、最終の地名配置は手動確認が必要です。次は対象範囲・見た目をチームで確認してください。チャット間の自動同期は前提にせず、このREADMEで実装内容を共有します。
