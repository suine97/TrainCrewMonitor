using System.Collections.Generic;

namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// 停止位置オフセットクラス
    /// </summary>
    public sealed class StopPositionOffsetData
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
        /// オフセット[m]
        /// </summary>
        public List<float> Offset { get; set; }
    }
}
