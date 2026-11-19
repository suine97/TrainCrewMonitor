namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// 追加操作クラス
    /// </summary>
    public sealed class AdditionalOperationData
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
        /// 開始位置(m)
        /// </summary>
        public float StartPos { get; set; }

        /// <summary>
        /// 終了位置(m)
        /// </summary>
        public float EndPos { get; set; }

        /// <summary>
        /// 操作内容
        /// </summary>
        public TASCOperation AdditionalOperation { get; set; }
    }
}
