using System;
using System.Windows.Forms;
using TrainCrew;
using TrainCrewMonitor.Api;
using TrainCrewMonitor.Features.Tasc;

namespace TrainCrewMonitor.Features
{
    /// <summary>
    /// TASC/ATO制御機能クラス (TASC/ATO演算・TrainCrewへの出力)
    /// </summary>
    public sealed class TascControl : IDisposable
    {
        private readonly TASCCalculator calculator = new TASCCalculator();
        private readonly StartButtonHook startButtonHook;
        private readonly CheckBox tascEnableCheckBox;
        private readonly CheckBox atoEnableCheckBox;
        private readonly CheckBox speedControlCheckBox;
        private readonly CheckBox startButtonCheckBox;
        private readonly Timer interval500Timer;
        private bool isInterval = false;
        private bool inMainGame = false;
        private bool gradientStartOutput = false;
        private int suppressNotchOutput = 0;

        /// <summary>
        /// TASC演算クラス
        /// </summary>
        public TASCCalculator Calculator
        {
            get { return calculator; }
        }

        /// <summary>
        /// コンストラクタ
        /// </summary>
        /// <param name="client">TrainCrewAPI連携クラス</param>
        /// <param name="startButtonHook">ATO出発ボタン入力クラス</param>
        /// <param name="tascEnableCheckBox">TASC有効CheckBox</param>
        /// <param name="atoEnableCheckBox">ATO有効CheckBox</param>
        /// <param name="speedControlCheckBox">TASC速度制御CheckBox</param>
        /// <param name="startButtonCheckBox">ATO出発ボタンCheckBox</param>
        public TascControl(TrainCrewClient client, StartButtonHook startButtonHook, CheckBox tascEnableCheckBox, CheckBox atoEnableCheckBox, CheckBox speedControlCheckBox, CheckBox startButtonCheckBox)
        {
            this.startButtonHook = startButtonHook;
            this.tascEnableCheckBox = tascEnableCheckBox;
            this.atoEnableCheckBox = atoEnableCheckBox;
            this.speedControlCheckBox = speedControlCheckBox;
            this.startButtonCheckBox = startButtonCheckBox;

            // Timer設定 (EB装置リセット用)
            interval500Timer = new Timer
            {
                Interval = 500
            };
            interval500Timer.Tick += Interval500Timer_Tick;
            interval500Timer.Start();

            // イベント設定
            client.DataUpdated += Client_DataUpdated;
            client.GameScreenChanged += Client_GameScreenChanged;
        }

        /// <summary>
        /// リソース解放メソッド (TrainCrewAPIのリソース解放より前に呼び出すこと)
        /// </summary>
        public void Dispose()
        {
            // Timer停止
            interval500Timer.Stop();
            interval500Timer.Tick -= Interval500Timer_Tick;
            interval500Timer.Dispose();

            // 運転画面ならTASC/ATO出力を初期化してから終了
            if (inMainGame)
            {
                inMainGame = false;
                ResetTASCOutput();
            }
        }

        /// <summary>
        /// Client_DataUpdatedイベント (運転画面で車両・駅データが正常に取得できた周期のみ発生)
        /// </summary>
        /// <param name="sender">イベント発生元</param>
        /// <param name="e">イベント引数</param>
        private void Client_DataUpdated(object sender, TrainCrewDataEventArgs e)
        {
            var state = e.Snapshot.TrainState;

            // 動作確認用ログ出力
            if (!inMainGame) { TestLog.WriteEvent("運転開始"); }

            inMainGame = true;

            // 信号機情報取得
            var signals = e.Snapshot.Signals;
            var signalName = (signals != null && signals.Count > 0) ? signals[0].name : "None";
            // ATO/TASC設定取得
            calculator.IsTASCEnable = tascEnableCheckBox.Checked;
            calculator.IsATOEnable = atoEnableCheckBox.Checked;
            calculator.IsTASCSpeedControlEnable = speedControlCheckBox.Checked;
            calculator.IsATOStartButtonControl = startButtonCheckBox.Checked;
            calculator.IsATOStartButtonActive = startButtonHook.IsPressed;
            // ATO/TASC演算
            calculator.Update(state, signalName);

            // TASC/ATO出力
            OutputTASC();

            // 動作確認用ログ出力
            TestLog.WriteState(state, calculator);
        }

        /// <summary>
        /// Client_GameScreenChangedイベント
        /// </summary>
        /// <param name="sender">イベント発生元</param>
        /// <param name="e">イベント引数</param>
        private void Client_GameScreenChanged(object sender, GameScreenChangedEventArgs e)
        {
            bool isMainGame = (e.NewScreen == GameScreen.MainGame || e.NewScreen == GameScreen.MainGame_Pause);

            // TASC/ATO初期化 (運転画面から遷移した時のみ)
            if (!isMainGame && inMainGame)
            {
                inMainGame = false;
                ResetTASCOutput();
            }
        }

        /// <summary>
        /// Interval500Timer_Tickイベント (Interval:500ms)
        /// </summary>
        /// <param name="sender">イベント発生元</param>
        /// <param name="e">イベント引数</param>
        private void Interval500Timer_Tick(object sender, EventArgs e)
        {
            isInterval = !isInterval;
        }

        /// <summary>
        /// TASC/ATO出力メソッド
        /// </summary>
        private void OutputTASC()
        {
            // TASC/ATO出力値取得
            TASCOutput output = calculator.GetOutput();

            // SAP圧出力
            if (output.SAPPressure.HasValue) { TrainCrewInput.SetBrakeSAP(output.SAPPressure.Value); }
            // ATOノッチ出力
            if (output.Notch.HasValue) { TrainCrewInput.SetATO_Notch(output.Notch.Value); }
            // レバーサ出力 (電磁直通ブレーキ車の停車時のみ)
            if (output.Reverser.HasValue) { TrainCrewInput.SetReverser(output.Reverser.Value); }

            // 勾配起動スイッチ出力
            OutputGradientStart();

            // 抑速段出力
            OutputSuppressNotch();

            // EB装置を周期的にリセット処理
            if (calculator.IsTASCEnable)
            {
                TrainCrewInput.SetButton(InputAction.EBReset, isInterval);
            }
        }

        /// <summary>
        /// 勾配起動スイッチ出力メソッド (状態が変化した時のみ出力)
        /// </summary>
        private void OutputGradientStart()
        {
            if (calculator.IsGradientStart == gradientStartOutput) { return; }

            gradientStartOutput = calculator.IsGradientStart;
            TrainCrewInput.SetButton(InputAction.GradientStart, gradientStartOutput);
        }

        /// <summary>
        /// 抑速段出力メソッド
        /// (ATOノッチ出力で力行ノッチが0に戻るため抑速中は毎周期出力し、解除時は1回のみ0を出力する)
        /// </summary>
        private void OutputSuppressNotch()
        {
            if (calculator.SuppressNotch == 0 && suppressNotchOutput == 0) { return; }

            suppressNotchOutput = calculator.SuppressNotch;
            TrainCrewInput.SetATO_PowerNotch(suppressNotchOutput);
        }

        /// <summary>
        /// TASC/ATO出力初期化メソッド
        /// </summary>
        private void ResetTASCOutput()
        {
            bool isSMEEBrake = calculator.IsSMEEBrake;
            bool isReverserNeutral = calculator.IsReverserNeutral;

            // 動作確認用ログ出力
            TestLog.WriteEvent("リセット");

            // TASC/ATO状態初期化
            calculator.Reset();

            // 勾配起動スイッチ初期化
            OutputGradientStart();

            // 抑速段初期化
            OutputSuppressNotch();

            // ATOノッチ初期化
            TrainCrewInput.SetATO_Notch(0);
            // SAP圧初期化 (電磁直通ブレーキ車のみ)
            if (isSMEEBrake) { TrainCrewInput.SetBrakeSAP(0.0f); }
            // レバーサ初期化 (TASCが中立にしていた場合のみ前進へ戻す)
            if (isReverserNeutral) { TrainCrewInput.SetReverser(1); }
        }
    }
}
