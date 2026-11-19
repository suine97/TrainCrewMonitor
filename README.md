# TrainCrewMonitor

TrainCrewMonitorは、溝月レイル/Acty様製作の列車運転ゲーム「TRAIN CREW」で動作する、ATO/TASC機能付きモニタリングソフトです。
<img width="776" height="463" alt="image" src="https://github.com/user-attachments/assets/d130f5ba-90aa-44b3-9ea4-cdbe9c1ae399" />

# 動作環境
* Windows
* .NET 8 デスクトップ ランタイム
* TRAIN CREW 本体

# 使い方
1、TRAIN CREWの操作設定→外部デバイス入出力を「有効」に設定してください。

2、Zipファイルを解凍後、TrainCrewMonitor.exeをダブルクリックして起動してください。

# ビルド方法
1、`TrainCrewMonitor.sln` を Visual Studio で開きます。

2、ビルドを実行します。実行ファイルと設定ファイル(`Xml` フォルダー、`StartButtonKeys.ini`)は `exe` フォルダーに出力されます。

| パス | 内容 |
|---|---|
| `TrainCrewMonitor/MainForm.cs` | メイン画面。各機能の生成と設定操作を行います。 |
| `TrainCrewMonitor/Api/` | TrainCrew外部APIとの連携(初期化・定期取得・解放・データの正常判定)を行います。 |
| `TrainCrewMonitor/Common/` | ログ出力、ソフトウェア名の取得を行います。 |
| `TrainCrewMonitor/Features/TascControl.cs` | TASC/ATO演算の実行とTrainCrewへの出力を行います。 |
| `TrainCrewMonitor/Features/MonitorDisplay.cs` | 画面表示を行います。 |
| `TrainCrewMonitor/Features/StartButtonHook.cs` | ATO出発ボタンのキー入力を取得します。 |
| `TrainCrewMonitor/Features/Tasc/` | TASC/ATO演算、車両性能定義、Xmlデータ定義です。 |
| `TrainCrewMonitor/Features/Tasc/BrakingCurve*.cs` | ブレーキ曲線(bin)の読み込みと、曲線によるブレーキ段数判定です。 |
| `TrainCrewMonitor/Data/` | 設定ファイル(勾配・速度制限等のXml、出発ボタンのキー設定)です。段数別減速度・抑速段減速度のXml(`BrakeDeceleration.xml`、`BrakeDeceleration_Air.xml`、`SuppressPattern.xml`)は実行ファイルに埋め込みます(リポジトリには含めないため、ビルド前に `Data/Xml` へ配置してください。無い場合は従来の演算式で動作します)。 |
| `DLL/TrainCrewInput.dll` | TrainCrew外部APIのライブラリです。 |

# 作成情報

* 作成者:suine97

# License
"TrainCrewMonitor" is under [MIT license](https://en.wikipedia.org/wiki/MIT_License).
