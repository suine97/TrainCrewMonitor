using System.Collections.Generic;
using TrainCrew;

namespace TrainCrewMonitor.Api
{
    /// <summary>
    /// TrainCrew取得データクラス (1周期分)
    /// </summary>
    public sealed class TrainCrewSnapshot
    {
        /// <summary>
        /// 車両データ
        /// </summary>
        public TrainState TrainState { get; }

        /// <summary>
        /// ゲーム状態データ
        /// </summary>
        public GameState GameState { get; }

        /// <summary>
        /// 信号データ
        /// </summary>
        public List<SignalInfo> Signals { get; }

        /// <summary>
        /// 操作スイッチデータ
        /// </summary>
        public TrainSwitch TrainSwitch { get; }

        /// <summary>
        /// 運転画面で車両・駅データが正常に取得できているか
        /// </summary>
        public bool IsValid { get; }

        /// <summary>
        /// 画面状態
        /// </summary>
        public GameScreen GameScreen
        {
            get { return GameState != null ? GameState.gameScreen : GameScreen.NotRunningGame; }
        }

        /// <summary>
        /// 運転画面(運転・ポーズ中)か
        /// </summary>
        public bool IsMainGame
        {
            get { return GameScreen == GameScreen.MainGame || GameScreen == GameScreen.MainGame_Pause; }
        }

        /// <summary>
        /// 現在駅データ (取得できない場合はnull)
        /// </summary>
        public Station NowStation
        {
            get { return IsValid ? GetStation(TrainState.nowStaIndex) : null; }
        }

        /// <summary>
        /// コンストラクタ
        /// </summary>
        /// <param name="trainState">車両データ</param>
        /// <param name="gameState">ゲーム状態データ</param>
        /// <param name="signals">信号データ</param>
        /// <param name="trainSwitch">操作スイッチデータ</param>
        /// <param name="isValid">運転画面で車両・駅データが正常に取得できているか</param>
        internal TrainCrewSnapshot(TrainState trainState, GameState gameState, List<SignalInfo> signals, TrainSwitch trainSwitch, bool isValid)
        {
            TrainState = trainState;
            GameState = gameState;
            Signals = signals;
            TrainSwitch = trainSwitch;
            IsValid = isValid;
        }

        /// <summary>
        /// 駅データ取得メソッド
        /// </summary>
        /// <param name="index">駅インデックス</param>
        /// <returns>駅データ (範囲外の場合はnull)</returns>
        public Station GetStation(int index)
        {
            if (TrainState == null || TrainState.stationList == null) { return null; }
            if (index < 0 || index >= TrainState.stationList.Count) { return null; }
            return TrainState.stationList[index];
        }
    }
}
