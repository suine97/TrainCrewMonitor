namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// 最高速度情報クラス
    /// </summary>
    public sealed class MaxSpeedData
    {
        /// <summary>
        /// 上下
        /// </summary>
        public TrainDirection Direction { get; set; }

        /// <summary>
        /// 駅名
        /// </summary>
        public string StationName { get; set; }

        /// <summary>
        /// 種別名
        /// </summary>
        public string Class { get; set; }

        /// <summary>
        /// 開始位置(m)
        /// </summary>
        public float StartPos { get; set; }

        /// <summary>
        /// 終了位置(m)
        /// </summary>
        public float EndPos { get; set; }

        /// <summary>
        /// 最高速度(km/h)
        /// </summary>
        public float MaxSpeed { get; set; }
    }
}
