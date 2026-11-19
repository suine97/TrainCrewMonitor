using TrainCrew;
using TrainCrewMonitor.Common;

namespace TrainCrewMonitor.Api
{
    /// <summary>
    /// 車両・駅データ確定判定クラス
    /// </summary>
    internal sealed class TrainCrewDataTracker
    {
        private readonly int stableCount;
        private int baseCarCount;
        private int baseStaCount;
        private int candidateCarCount;
        private int candidateStaCount;
        private int candidateRepeat;
        private int skipCount;

        /// <summary>
        /// 車両・駅データが確定済みか
        /// </summary>
        public bool IsConfirmed { get; private set; }

        /// <summary>
        /// コンストラクタ
        /// </summary>
        /// <param name="stableCount">確定とみなす連続一致回数</param>
        public TrainCrewDataTracker(int stableCount)
        {
            this.stableCount = stableCount < 1 ? 1 : stableCount;
            Reset();
        }

        /// <summary>
        /// 確定状態リセットメソッド
        /// </summary>
        public void Reset()
        {
            IsConfirmed = false;
            baseCarCount = 0;
            baseStaCount = 0;
            candidateCarCount = 0;
            candidateStaCount = 0;
            candidateRepeat = 0;
            skipCount = 0;
        }

        /// <summary>
        /// 確定判定更新メソッド
        /// </summary>
        /// <param name="state">車両データ</param>
        /// <returns>今回の車両・駅データを使用できる場合はtrue</returns>
        public bool Update(TrainState state)
        {
            // データ未取得なら使用不可
            if (state == null || state.CarStates == null || state.stationList == null)
            {
                candidateRepeat = 0;
                return false;
            }

            int carCount = state.CarStates.Count;
            int staCount = state.stationList.Count;

            // 確定済みかつデータ数が基準値と一致なら使用可
            if (IsConfirmed && carCount == baseCarCount && staCount == baseStaCount)
            {
                // 読み飛ばしからの復帰をエラーログ出力
                if (skipCount > 0)
                {
                    Logger.Error($"車両・駅データ読み飛ばし終了 (連続{skipCount}回)", null);
                    skipCount = 0;
                }
                candidateRepeat = 0;
                return true;
            }

            // 確定済みでデータ数が基準値と不一致なら読み飛ばし開始をエラーログ出力
            if (IsConfirmed)
            {
                skipCount++;
                if (skipCount == 1)
                {
                    Logger.Error($"車両・駅データ読み飛ばし開始 (ダイヤ:{state.diaName}, 車両数:{carCount}/基準{baseCarCount}, 駅数:{staCount}/基準{baseStaCount})", null);
                }
            }

            // データが空なら使用不可
            if (carCount == 0 || staCount == 0)
            {
                candidateRepeat = 0;
                return false;
            }

            // 同じデータ数の連続回数をカウント
            if (carCount == candidateCarCount && staCount == candidateStaCount)
            {
                candidateRepeat++;
            }
            else
            {
                candidateCarCount = carCount;
                candidateStaCount = staCount;
                candidateRepeat = 1;
            }

            // 規定回数未満なら読み飛ばし
            if (candidateRepeat < stableCount) { return false; }

            // 基準値を確定 (確定済みの場合は再確定)
            Logger.Info((IsConfirmed ? "車両・駅データ再確定" : "車両・駅データ確定")
                + $" (車両数:{carCount}, 駅数:{staCount})");
            baseCarCount = carCount;
            baseStaCount = staCount;
            candidateRepeat = 0;
            skipCount = 0;
            IsConfirmed = true;
            return true;
        }
    }
}
