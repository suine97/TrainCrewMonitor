using System;
using TrainCrew;

namespace TrainCrewMonitor.Api
{
    /// <summary>
    /// データ更新イベント引数クラス
    /// </summary>
    public sealed class TrainCrewDataEventArgs : EventArgs
    {
        /// <summary>
        /// 取得データ
        /// </summary>
        public TrainCrewSnapshot Snapshot { get; }

        /// <summary>
        /// コンストラクタ
        /// </summary>
        /// <param name="snapshot">取得データ</param>
        public TrainCrewDataEventArgs(TrainCrewSnapshot snapshot)
        {
            Snapshot = snapshot;
        }
    }

    /// <summary>
    /// 画面状態変化イベント引数クラス
    /// </summary>
    public sealed class GameScreenChangedEventArgs : EventArgs
    {
        /// <summary>
        /// 変化前の画面状態
        /// </summary>
        public GameScreen OldScreen { get; }

        /// <summary>
        /// 変化後の画面状態
        /// </summary>
        public GameScreen NewScreen { get; }

        /// <summary>
        /// コンストラクタ
        /// </summary>
        /// <param name="oldScreen">変化前の画面状態</param>
        /// <param name="newScreen">変化後の画面状態</param>
        public GameScreenChangedEventArgs(GameScreen oldScreen, GameScreen newScreen)
        {
            OldScreen = oldScreen;
            NewScreen = newScreen;
        }
    }

    /// <summary>
    /// エラー発生イベント引数クラス
    /// </summary>
    public sealed class TrainCrewErrorEventArgs : EventArgs
    {
        /// <summary>
        /// 発生した例外
        /// </summary>
        public Exception Exception { get; }

        /// <summary>
        /// コンストラクタ
        /// </summary>
        /// <param name="exception">発生した例外</param>
        public TrainCrewErrorEventArgs(Exception exception)
        {
            Exception = exception;
        }
    }
}
