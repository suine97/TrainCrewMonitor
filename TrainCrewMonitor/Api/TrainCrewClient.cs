using System;
using System.Windows.Forms;
using TrainCrew;
using TrainCrewMonitor.Common;

namespace TrainCrewMonitor.Api
{
    /// <summary>
    /// TrainCrewAPI連携クラス
    /// </summary>
    public sealed class TrainCrewClient : IDisposable
    {
        private readonly TrainCrewClientOptions options;
        private readonly TrainCrewDataTracker tracker;
        private readonly Timer timer;
        private bool initialized;
        private bool disposed;
        private GameScreen lastScreen = GameScreen.NotRunningGame;
        private bool lastIsInGame;
        private string lastDiaName;

        /// <summary>
        /// データ更新イベント (運転画面で車両・駅データが正常に取得できた周期のみ発生)
        /// </summary>
        public event EventHandler<TrainCrewDataEventArgs> DataUpdated;

        /// <summary>
        /// 画面状態変化イベント
        /// </summary>
        public event EventHandler<GameScreenChangedEventArgs> GameScreenChanged;

        /// <summary>
        /// エラー発生イベント
        /// </summary>
        public event EventHandler<TrainCrewErrorEventArgs> ErrorOccurred;

        /// <summary>
        /// ポーリング実行中か
        /// </summary>
        public bool IsRunning
        {
            get { return timer.Enabled; }
        }

        /// <summary>
        /// 最新の取得データ (未取得の場合はnull)
        /// </summary>
        public TrainCrewSnapshot LatestSnapshot { get; private set; }

        /// <summary>
        /// コンストラクタ
        /// </summary>
        /// <param name="options">設定 (nullの場合は既定値)</param>
        public TrainCrewClient(TrainCrewClientOptions options = null)
        {
            this.options = options ?? new TrainCrewClientOptions();
            tracker = new TrainCrewDataTracker(this.options.StableCount);

            // Timer設定
            timer = new Timer
            {
                Interval = this.options.PollingInterval
            };
            timer.Tick += Timer_Tick;
        }

        /// <summary>
        /// ポーリング開始メソッド
        /// </summary>
        public void Start()
        {
            if (disposed) { throw new ObjectDisposedException(nameof(TrainCrewClient)); }

            // TrainCrewAPI初期化
            if (!initialized)
            {
                TrainCrewInput.Init();
                initialized = true;
                Logger.Info("TrainCrewAPI初期化");
            }

            timer.Start();
        }

        /// <summary>
        /// ポーリング停止メソッド
        /// </summary>
        public void Stop()
        {
            timer.Stop();
        }

        /// <summary>
        /// リソース解放メソッド
        /// </summary>
        public void Dispose()
        {
            if (disposed) { return; }
            disposed = true;

            timer.Stop();
            timer.Tick -= Timer_Tick;
            timer.Dispose();

            // TrainCrewAPIリソース解放
            if (initialized)
            {
                TrainCrewInput.Dispose();
                initialized = false;
                Logger.Info("TrainCrewAPIリソース解放");
            }
        }

        /// <summary>
        /// Timer_Tickイベント
        /// </summary>
        /// <param name="sender">イベント発生元</param>
        /// <param name="e">イベント引数</param>
        private void Timer_Tick(object sender, EventArgs e)
        {
            try
            {
                // TrainCrewから車両データ取得
                var state = TrainCrewInput.GetTrainState();
                var gameState = TrainCrewInput.gameState;

                // 画面状態判定 (運転画面:運転・ポーズ中, ゲーム中:ロード中・運転画面)
                var screen = gameState != null ? gameState.gameScreen : GameScreen.NotRunningGame;
                bool isMainGame = screen == GameScreen.MainGame || screen == GameScreen.MainGame_Pause;
                bool isInGame = isMainGame || screen == GameScreen.MainGame_Loading;

                // ゲーム中以外・ゲーム中への遷移時・ダイヤ更新時は車両・駅データの確定状態を破棄
                string diaName = state != null ? state.diaName : null;
                if (!isInGame || !lastIsInGame || diaName != lastDiaName)
                {
                    tracker.Reset();
                }
                lastIsInGame = isInGame;
                lastDiaName = diaName;

                // TrainCrewから駅データ取得 (ゲーム中のみ)
                if (isInGame && (options.StationRequestMode == StationRequestMode.Always || !tracker.IsConfirmed))
                {
                    TrainCrewInput.RequestStaData();
                }
                // TrainCrewから信号・操作スイッチデータ取得
                if (options.DataRequest != DataRequest.None)
                {
                    TrainCrewInput.RequestData(options.DataRequest);
                }

                // 車両・駅データの確定判定 (ロード中に確定させておく)
                bool isConfirmed = isInGame && tracker.Update(state);

                // 運転画面で各種データが正常に取得できているか判定
                bool isValid = isConfirmed
                    && isMainGame
                    && state.nowStaIndex >= 0
                    && state.nowStaIndex < state.stationList.Count;

                var snapshot = new TrainCrewSnapshot(state, gameState, TrainCrewInput.signals, TrainCrewInput.trainSwitch, isValid);
                LatestSnapshot = snapshot;

                // 画面状態変化イベント
                if (screen != lastScreen)
                {
                    var oldScreen = lastScreen;
                    lastScreen = screen;
                    Logger.Info($"画面状態変化 ({oldScreen} -> {screen})");
                    GameScreenChanged?.Invoke(this, new GameScreenChangedEventArgs(oldScreen, screen));
                }

                // データ更新イベント
                if (isValid)
                {
                    DataUpdated?.Invoke(this, new TrainCrewDataEventArgs(snapshot));
                }
            }
            catch (Exception ex)
            {
                // 例外処理
                Logger.Error("TrainCrewデータ取得エラー", ex);
                ErrorOccurred?.Invoke(this, new TrainCrewErrorEventArgs(ex));
            }
        }
    }
}
