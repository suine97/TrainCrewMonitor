namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// 勾配情報クラス
    /// </summary>
    public sealed class GradientData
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
        /// 残り距離(m)
        /// </summary>
        public float Distance { get; set; }

        /// <summary>
        /// 勾配値(‰)
        /// </summary>
        public float Gradient { get; set; }
    }
}
