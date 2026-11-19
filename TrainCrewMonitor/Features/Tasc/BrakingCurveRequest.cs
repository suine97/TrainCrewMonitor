using System;

namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// ブレーキ曲線の読み込み条件クラス
    /// </summary>
    public sealed class BrakingCurveRequest
    {
        /// <summary>
        /// 駅名
        /// </summary>
        public string StationName { get; init; }

        /// <summary>
        /// 方向 (0=下り, 1=上り)
        /// </summary>
        public int DirectionKey { get; init; }

        /// <summary>
        /// 先頭車の車両形式
        /// </summary>
        public TrainModel Model { get; init; }

        /// <summary>
        /// 編成 (BrakingCurveFormation.GetKey の値、判定できなければnull)
        /// </summary>
        public string FormationKey { get; init; }

        /// <summary>
        /// 編成の両数
        /// </summary>
        public int CarCount { get; init; }

        /// <summary>
        /// 同じ条件かどうかの判定メソッド
        /// </summary>
        /// <param name="other">比較対象</param>
        /// <returns>同じ条件ならtrue</returns>
        public bool IsSame(BrakingCurveRequest other)
        {
            return other != null
                && DirectionKey == other.DirectionKey
                && Model == other.Model
                && CarCount == other.CarCount
                && string.Equals(StationName, other.StationName, StringComparison.Ordinal)
                && string.Equals(FormationKey, other.FormationKey, StringComparison.Ordinal);
        }

        /// <summary>
        /// 読み込み状況の表示用文字列
        /// </summary>
        public override string ToString()
        {
            return $"{StationName} 方向{DirectionKey} 編成{FormationKey ?? $"不明(形式{(int)Model} {CarCount}両)"}";
        }
    }
}
