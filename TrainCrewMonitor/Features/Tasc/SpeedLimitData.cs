namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// 速度制限クラス
    /// </summary>
    public sealed class SpeedLimitData
    {
        /// <summary>
        /// 上下
        /// </summary>
        public TrainDirection Direction { get; set; }

        /// <summary>
        /// 開始位置(m)
        /// </summary>
        public float StartPos { get; set; }

        /// <summary>
        /// 終了位置(m)
        /// </summary>
        public float EndPos { get; set; }

        /// <summary>
        /// 制限速度(km/h)
        /// </summary>
        public float Limit { get; set; }

        /// <summary>
        /// 前の停止位置名
        /// </summary>
        public string BackStopPosName { get; set; }

        /// <summary>
        /// 次の停止位置名
        /// </summary>
        public string NextStopPosName { get; set; }
    }
}
